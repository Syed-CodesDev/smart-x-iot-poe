using System.Diagnostics;
using System.Text.Json.Serialization;
using PROG7312_PART1_ST10443021.Collections;
using PROG7312_PART1_ST10443021.Models;
using PROG7312_PART1_ST10443021.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSingleton<FileUploadService>();
builder.Services.AddSingleton<TelemetryBatchProcessor>();

// Minimal API JSON binding defaults to reading enums as numbers (0,1,2,3).
// The frontend and the device simulator send enums as strings (e.g.
// "BatteryManagement", "Critical"), so a string-enum converter is required or
// every such request 400s.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// ASP.NET Core Minimal APIs are used for every endpoint below, in line with
// Microsoft's recommended approach for fast, low-ceremony HTTP APIs
// (Microsoft, 2026o).
//
// In-memory state. A real deployment would swap these for a database, but the
// brief's focus is the data-structure mechanics. Every singleton below is
// thread-safe (private locks, see each class) because Kestrel serves requests
// on many threads while a background service also writes (Microsoft, 2026m).
//
// ---- PROG7312 Part 1 state (Sensor Ingestion & Telemetry) ----
builder.Services.AddSingleton<List<SensorProfile>>();
builder.Services.AddSingleton<TelemetryRingBuffer<TelemetryPacket<float>>>(_ => new TelemetryRingBuffer<TelemetryPacket<float>>(200));
builder.Services.AddSingleton<TelemetryRingBuffer<TelemetryPacket<int>>>(_ => new TelemetryRingBuffer<TelemetryPacket<int>>(200));
builder.Services.AddSingleton<TelemetryRingBuffer<TelemetryPacket<bool>>>(_ => new TelemetryRingBuffer<TelemetryPacket<bool>>(200));

// ---- PROG7312 Part 2 state (Real-Time Command Stream & History) ----
// Queue<T>  -> standard FIFO processing of incoming telemetry packets.
builder.Services.AddSingleton<TelemetryMessageQueue<TelemetryIngestRequest>>(_ => new TelemetryMessageQueue<TelemetryIngestRequest>(10_000));
// PriorityQueue<TElement,TPriority> -> critical alerts that bypass the FIFO queue.
builder.Services.AddSingleton<CriticalAlertQueue>();
// Stack<T> -> Undo history for manual override commands.
builder.Services.AddSingleton<CommandHistoryStack>();
// Dictionary + SortedDictionary + HashSet -> live device cache, timeline, disconnected nodes.
builder.Services.AddSingleton<DeviceRegistryService>();
// Predictive Action and Recommendation Engine.
builder.Services.AddSingleton<ActionRecommendationEngine>();
// The ingestion path, the command/undo logic and the background consumer.
builder.Services.AddSingleton<ConsumerControl>();
builder.Services.AddSingleton<TelemetryHistoryService>();
builder.Services.AddSingleton<MeshService>();
builder.Services.AddSingleton<TelemetryPipeline>();
builder.Services.AddSingleton<CommandService>();
builder.Services.AddHostedService<TelemetryConsumerService>();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();
app.UseCors();
app.UseStaticFiles();

// ---------------------------------------------------------------------------
// Pillar 1: Micro-Grid Ingestion & Telemetry (active — PROG7312 Part 1)
// Pillar 2: Real-Time Command Stream & History (active — PROG7312 Part 2)
// Pillar 3: Network Topology & Mesh Routing (active — final PoE)
// ---------------------------------------------------------------------------
// Lightweight liveness probe. The dashboard pings this every few seconds from every page so it can
// show an "API offline" banner (and recover) without touching any heavier endpoint.
app.MapGet("/api/health", () => Results.Ok(new { Status = "ok", TimeUtc = DateTimeOffset.UtcNow }))
.WithName("GetHealth");

app.MapGet("/api/pillars", () => Results.Ok(new[]
{
    new { Id = 1, Title = "Micro-Grid Ingestion & Telemetry", Active = true,  Route = "/ingestion" },
    new { Id = 2, Title = "Real-Time Command Stream & History", Active = true, Route = "/command-stream" },
    new { Id = 3, Title = "Network Topology & Mesh Routing", Active = true, Route = "/topology" },
}))
.WithName("GetPillars");

// =============================================================================
// PART 1 ENDPOINTS — Sensor Ingestion & Telemetry (unchanged from Part 1 PoE)
// =============================================================================

app.MapPost("/api/sensors", (SensorRegistrationRequest req, List<SensorProfile> sensors, DeviceRegistryService registry) =>
{
    if (string.IsNullOrWhiteSpace(req.DeviceMacAddress) || string.IsNullOrWhiteSpace(req.DeploymentLocation))
        return Results.BadRequest("DeviceMacAddress and DeploymentLocation are required.");

    SensorProfile profile;
    lock (sensors)
    {
        if (sensors.Any(s => s.DeviceMacAddress.Equals(req.DeviceMacAddress, StringComparison.OrdinalIgnoreCase)))
            return Results.Conflict($"A sensor with MAC {req.DeviceMacAddress} is already registered.");

        profile = new SensorProfile
        {
            DeviceMacAddress = req.DeviceMacAddress,
            DeploymentLocation = req.DeploymentLocation,
            Category = req.Category
        };
        sensors.Add(profile);
    }

    // Part 2 fix: a sensor registered on the Ingestion pillar now also appears in the
    // live device Dictionary, so it can be searched and commanded on the Command Stream page.
    registry.EnsureDevice(req.DeviceMacAddress, req.DeploymentLocation, req.Category);
    return Results.Created($"/api/sensors/{profile.SensorId}", profile);
})
.WithName("RegisterSensor");

app.MapGet("/api/sensors", (List<SensorProfile> sensors) =>
{
    lock (sensors) { return Results.Ok(sensors.ToList()); }
})
    .WithName("ListSensors");

app.MapPost("/api/sensors/{id:guid}/upload", async (Guid id, IFormFile file, List<SensorProfile> sensors, FileUploadService uploadService) =>
{
    SensorProfile? sensor;
    lock (sensors) { sensor = sensors.FirstOrDefault(s => s.SensorId == id); }
    if (sensor is null) return Results.NotFound($"Sensor {id} not found.");

    try
    {
        var attached = await uploadService.SaveEncryptedAsync(file);
        lock (sensors) { sensor.Attachments.Add(attached); }
        return Results.Ok(attached);
    }
    catch (InvalidOperationException ex)
    {
        return Results.BadRequest(ex.Message);
    }
})
.DisableAntiforgery()
.WithName("UploadSensorAttachment");

// Telemetry ingestion — the single front door for every device packet.
// A single JSON DTO carries a `ValueType` discriminator so the (non-generic)
// Minimal API route can dispatch to the correctly typed TelemetryPacket<float|int|bool>
// ring buffer (no boxing, Microsoft, 2026a). Part 2: the packet then continues
// through TelemetryPipeline, which routes routine readings to the FIFO Queue<T> and
// critical readings straight to the registry plus the PriorityQueue alert queue.
app.MapPost("/api/telemetry", (TelemetryIngestRequest req, TelemetryPipeline pipeline) =>
{
    var result = pipeline.Ingest(req);
    if (result.Accepted) return Results.Ok(result);
    return result.Route == "Rejected" && result.Message.Contains("full")
        ? Results.Json(result, statusCode: StatusCodes.Status503ServiceUnavailable)
        : Results.BadRequest(result);
})
.WithName("IngestTelemetry");

// Batch endpoint for gateways that buffer several readings before uploading.
app.MapPost("/api/telemetry/bulk", (TelemetryIngestRequest[] batch, TelemetryPipeline pipeline) =>
{
    int accepted = 0, bypassed = 0, rejected = 0;
    foreach (var req in batch)
    {
        var r = pipeline.Ingest(req);
        if (!r.Accepted) rejected++;
        else if (r.Route == "CriticalBypass") bypassed++;
        else accepted++;
    }
    return Results.Ok(new { Received = batch.Length, Queued = accepted, CriticalBypass = bypassed, Rejected = rejected });
})
.WithName("IngestTelemetryBulk");

app.MapGet("/api/telemetry/recent", (
    TelemetryRingBuffer<TelemetryPacket<float>> floatBuffer,
    TelemetryRingBuffer<TelemetryPacket<int>> intBuffer,
    TelemetryRingBuffer<TelemetryPacket<bool>> boolBuffer,
    int take = 20) =>
{
    return Results.Ok(new
    {
        FloatReadings = floatBuffer.GetSnapshot(take).Select(p => p.ToString()).ToList(),
        IntReadings = intBuffer.GetSnapshot(take).Select(p => p.ToString()).ToList(),
        BoolReadings = boolBuffer.GetSnapshot(take).Select(p => p.ToString()).ToList(),
    });
})
.WithName("GetRecentTelemetry");

// Jagged-array raw batch processing (100ms voltage spikes across 3 AC phases)
app.MapPost("/api/telemetry/batch/seed", (TelemetryBatchProcessor processor) =>
{
    var mockBatch = TelemetryBatchProcessor.SeedMockBatch(Random.Shared);
    var reduced = processor.ProcessRawBatch(mockBatch);
    return Results.Ok(new
    {
        RawSampleCountsPerPhase = mockBatch.Select(p => p.Length),
        ReducedAverages = reduced,
        TotalHistoricalBatches = processor.HistoricalBatches.Count
    });
})
.WithName("SeedTelemetryBatch");

app.MapGet("/api/telemetry/batch/history", (TelemetryBatchProcessor processor) =>
    Results.Ok(processor.HistoricalBatches))
    .WithName("GetBatchHistory");

// Recursive deployment tree validation
app.MapPost("/api/deployment/validate", (DeploymentNode root) =>
{
    var issues = DeploymentTreeValidator.Validate(root);
    return Results.Ok(new
    {
        IsValid = issues.Count == 0,
        Issues = issues
    });
})
.WithName("ValidateDeploymentTree");

app.MapGet("/api/deployment/seed", () => Results.Ok(SeedDeploymentTree()))
    .WithName("SeedDeploymentTree");

// Operator overloading demo: combine/compare phase loads directly.
app.MapGet("/api/power/aggregate", () =>
{
    var phaseA = new InverterLoad("Phase A", 231.4f, 1450, 41.2f);
    var phaseB = new InverterLoad("Phase B", 229.8f, 1610, 43.6f);
    var solarGeneration = new InverterLoad("Solar", 232.0f, 3900, 38.0f);

    var totalLoad = phaseA + phaseB;                 // operator +
    var netPower = solarGeneration - totalLoad;       // operator -
    var maxSafeInverterRating = new InverterLoad("Rating", 230f, 3000, 0f);
    bool overloaded = totalLoad > maxSafeInverterRating; // operator >

    return Results.Ok(new
    {
        PhaseA = phaseA.ToString(),
        PhaseB = phaseB.ToString(),
        TotalLoad = totalLoad.ToString(),
        SolarGeneration = solarGeneration.ToString(),
        NetPower = netPower.ToString(),
        ExceedsSafeInverterRating = overloaded
    });
})
.WithName("GetPowerAggregate");

// Power Flow Vector Anomaly Radar feed — the dynamic engagement feature.
app.MapGet("/api/radar", () =>
{
    var rng = Random.Shared;
    var nodes = new[] { "Inverter Array 01", "MPPT Tracker 04", "Battery Bank A", "Sub-Zone B DB", "Main DB", "Substation A" };

    var readings = nodes.Select(n =>
    {
        bool isAnomaly = rng.NextDouble() < 0.15;
        double magnitude = isAnomaly ? rng.NextDouble() * 0.25 + 0.8 : rng.NextDouble() * 0.55 + 0.25;
        return new
        {
            Node = n,
            Magnitude = Math.Round(magnitude, 2),
            Status = isAnomaly ? "anomaly" : (magnitude > 0.65 ? "warning" : "normal")
        };
    }).ToArray();

    return Results.Ok(readings);
})
.WithName("GetRadarFeed");

// =============================================================================
// PART 2 ENDPOINTS — Real-Time Command Stream & History
// =============================================================================

// -----------------------------------------------------------------------
// Queue<T> — FIFO queue state. Packets arrive via POST /api/telemetry and are
// drained by TelemetryConsumerService. pause/resume/process-next exist so the
// FIFO behaviour can be demonstrated: pause, send packets, watch the backlog
// grow, then process them one at a time in arrival order.
// -----------------------------------------------------------------------
app.MapPost("/api/telemetry/queue/process-next", (TelemetryPipeline pipeline, TelemetryMessageQueue<TelemetryIngestRequest> queue) =>
{
    var processed = pipeline.ProcessNext();
    return processed is null
        ? Results.Ok(new { Processed = false, Message = "Queue is empty." })
        : Results.Ok(new { Processed = true, RemainingInQueue = queue.Count, Packet = processed.Request.MetricName, processed.Status, processed.Device });
})
.WithName("ProcessNextTelemetry");

app.MapGet("/api/telemetry/queue/status", (TelemetryMessageQueue<TelemetryIngestRequest> queue, ConsumerControl control) =>
    Results.Ok(new { QueuedCount = queue.Count, MaxDepth = queue.MaxDepth, ConsumerPaused = control.Paused, Snapshot = queue.Snapshot(25) }))
    .WithName("GetTelemetryQueueStatus");

app.MapPost("/api/telemetry/queue/pause", (ConsumerControl control) => { control.Paused = true; return Results.Ok(new { ConsumerPaused = true }); })
    .WithName("PauseConsumer");

app.MapPost("/api/telemetry/queue/resume", (ConsumerControl control) => { control.Paused = false; return Results.Ok(new { ConsumerPaused = false }); })
    .WithName("ResumeConsumer");

// -----------------------------------------------------------------------
// PriorityQueue<TElement,TPriority> — alerts. Automatic alerts are raised by the
// pipeline; this endpoint lets an operator raise one manually.
// -----------------------------------------------------------------------
app.MapPost("/api/alerts/critical", (CriticalAlertRequest req, CriticalAlertQueue priorityQueue) =>
{
    if (string.IsNullOrWhiteSpace(req.DeviceMacAddress))
        return Results.BadRequest("DeviceMacAddress is required.");

    var alert = new TelemetryAlert(Guid.NewGuid(), req.DeviceMacAddress, req.Severity, req.Message ?? "", DateTimeOffset.UtcNow, AlertSource.Manual);
    priorityQueue.Enqueue(alert);
    return Results.Created($"/api/alerts/critical/{alert.AlertId}", alert);
})
.WithName("RaiseCriticalAlert");

app.MapPost("/api/alerts/critical/process-next", (CriticalAlertQueue priorityQueue) =>
    priorityQueue.TryProcessNext(out var processed)
        ? Results.Ok(new { Processed = true, Alert = processed, RemainingInQueue = priorityQueue.Count })
        : Results.Ok(new { Processed = false, Alert = (TelemetryAlert?)null, RemainingInQueue = 0 }))
    .WithName("ProcessNextCriticalAlert");

app.MapGet("/api/alerts/critical/preview", (CriticalAlertQueue priorityQueue) =>
    Results.Ok(new { Count = priorityQueue.Count, OrderedByPriority = priorityQueue.PreviewInPriorityOrder(), RecentlyProcessed = priorityQueue.RecentlyProcessed(8) }))
    .WithName("PreviewCriticalAlerts");

// -----------------------------------------------------------------------
// Stack<T> — manual override command history with a real Undo.
// -----------------------------------------------------------------------
app.MapPost("/api/commands/override", (CommandOverrideRequest req, CommandService commands) =>
{
    var result = commands.Issue(req);
    return result.Success
        ? Results.Created($"/api/commands/{result.Command!.CommandId}", result.Command)
        : Results.NotFound(result.Message);
})
.WithName("IssueOverrideCommand");

app.MapPost("/api/commands/undo", (CommandService commands) => Results.Ok(commands.Undo()))
    .WithName("UndoLastCommand");

app.MapGet("/api/commands/history", (CommandHistoryStack history) =>
    Results.Ok(new { Count = history.Count, MostRecentFirst = history.Snapshot() }))
    .WithName("GetCommandHistory");

// -----------------------------------------------------------------------
// Dictionary + SortedDictionary + HashSet — device cache, timeline, disconnects.
// -----------------------------------------------------------------------
app.MapGet("/api/devices", (DeviceRegistryService registry) => Results.Ok(registry.All()))
    .WithName("ListDevices");

app.MapGet("/api/devices/search", (DeviceRegistryService registry, SensorCategory? category, DeviceStatus? status, string? query) =>
    Results.Ok(registry.Search(category, status, query)))
    .WithName("SearchDevices");

app.MapGet("/api/devices/timeline", (DeviceRegistryService registry, string? mac, string? metric, int take = 50, bool ascending = false, bool numericOnly = false) =>
    Results.Ok(registry.Timeline(mac, metric, take, newestFirst: !ascending, numericOnly: numericOnly)))
    .WithName("GetDeviceTimeline");

app.MapGet("/api/devices/{mac}", (string mac, DeviceRegistryService registry) =>
{
    var device = registry.TryGet(mac);
    return device is null ? Results.NotFound($"Device {mac} not found.") : Results.Ok(device);
})
.WithName("GetDeviceByMac");

// Seeds one normal reading per simulated device THROUGH the real ingestion pipeline,
// then drains the FIFO queue so the devices are visible straight away.
app.MapPost("/api/devices/seed", (TelemetryPipeline pipeline, DeviceRegistryService registry) =>
{
    foreach (var node in DeviceFleet.Devices)
        pipeline.Ingest(DeviceFleet.NormalReading(node, Random.Shared));
    pipeline.Drain(DeviceFleet.Devices.Count * 2);
    return Results.Ok(registry.All());
})
.WithName("SeedDeviceRegistry");

app.MapGet("/api/nodes/disconnected", (DeviceRegistryService registry) =>
    Results.Ok(registry.DisconnectedMacs()))
    .WithName("ListDisconnectedNodes");

app.MapPost("/api/nodes/disconnected/{mac}", (string mac, DeviceRegistryService registry) =>
{
    bool isNew = registry.ReportDisconnect(mac);
    return Results.Ok(new { Mac = mac, WasNewDisconnect = isNew, Message = isNew ? "New disconnect recorded." : "Already flagged — duplicate alert suppressed by the HashSet." });
})
.WithName("ReportNodeDisconnect");

app.MapPost("/api/nodes/reconnect/{mac}", (string mac, DeviceRegistryService registry) =>
{
    bool removed = registry.ReportReconnect(mac);
    return Results.Ok(new { Mac = mac, Reconnected = removed });
})
.WithName("ReportNodeReconnect");

// -----------------------------------------------------------------------
// Load and fault simulation. These generate packets server-side and push them
// through the SAME pipeline a device uses, to prove the structures under load and
// to give a one-click "simulate a high-priority alert" for demos.
// (For packets that arrive over real HTTP from an external client, use
// simulator/device-simulator.mjs.)
// -----------------------------------------------------------------------
app.MapPost("/api/simulate/load", (TelemetryPipeline pipeline, DeviceRegistryService registry, int count = 1000) =>
{
    count = Math.Clamp(count, 1, 20_000);
    var rng = Random.Shared;
    var sw = Stopwatch.StartNew();
    int bypass = 0, queued = 0, rejected = 0;
    for (int i = 0; i < count; i++)
    {
        var node = DeviceFleet.Devices[rng.Next(DeviceFleet.Devices.Count)];
        var req = rng.NextDouble() < 0.02 ? DeviceFleet.FaultReading(node, rng) : DeviceFleet.NormalReading(node, rng);
        var r = pipeline.Ingest(req);
        if (!r.Accepted) rejected++;
        else if (r.Route == "CriticalBypass") bypass++;
        else queued++;
    }
    sw.Stop();
    return Results.Ok(new { Sent = count, Queued = queued, CriticalBypass = bypass, Rejected = rejected, ElapsedMs = sw.ElapsedMilliseconds, TimelineEntries = registry.TimelineCount });
})
.WithName("SimulateLoad");

app.MapPost("/api/simulate/fault", (FaultRequest? req, TelemetryPipeline pipeline) =>
{
    var node = !string.IsNullOrWhiteSpace(req?.DeviceMacAddress)
        ? DeviceFleet.Find(req!.DeviceMacAddress!)
        : DeviceFleet.Devices[Random.Shared.Next(DeviceFleet.Devices.Count)];
    if (node is null) return Results.NotFound("That MAC is not part of the simulated fleet.");

    var result = pipeline.Ingest(DeviceFleet.FaultReading(node, Random.Shared));
    return Results.Ok(new { Device = node.Location, node.Mac, Result = result });
})
.WithName("SimulateFault");

// -----------------------------------------------------------------------
// Predictive Action and Recommendation Engine.
// -----------------------------------------------------------------------
app.MapPost("/api/recommendations/search", (SearchRecordRequest req, ActionRecommendationEngine recommender) =>
{
    recommender.RecordSearch(req.Query);
    return Results.Ok(new { Recorded = true });
})
.WithName("RecordDashboardSearch");

app.MapGet("/api/recommendations", (ActionRecommendationEngine recommender, DeviceRegistryService registry) =>
    Results.Ok(recommender.GetSuggestions(registry)))
    .WithName("GetRecommendations");

// Teaches the engine the brief's example (moisture alert -> search "pump a" -> run TogglePump)
// and injects a critical moisture drop so the suggestion fires immediately.
app.MapPost("/api/recommendations/train-demo", (ActionRecommendationEngine recommender, TelemetryPipeline pipeline) =>
{
    var moisture = DeviceFleet.Find(DeviceFleet.MoistureMac)!;
    var pump = DeviceFleet.Find(DeviceFleet.PumpMac)!;
    pipeline.Ingest(DeviceFleet.NormalReading(pump, Random.Shared));
    pipeline.Drain(4);
    recommender.TrainDemoPattern(4);
    var result = pipeline.Ingest(DeviceFleet.FaultReading(moisture, Random.Shared));
    return Results.Ok(new { Trained = true, MoistureAlert = result });
})
.WithName("TrainDemoPattern");

// -----------------------------------------------------------------------
// System statistics and the one-call dashboard snapshot.
// -----------------------------------------------------------------------
app.MapGet("/api/system/stats", (TelemetryPipeline pipeline, DeviceRegistryService registry, ConsumerControl control) =>
    Results.Ok(new { Pipeline = pipeline.Stats(), Devices = registry.DeviceCount, TimelineEntries = registry.TimelineCount, ConsumerPaused = control.Paused }))
    .WithName("GetSystemStats");

// One request instead of seven: the dashboard polls this. The optional filters are
// applied server-side, so a search stays applied on every refresh instead of being
// overwritten by the next poll.
app.MapGet("/api/dashboard", (
    DeviceRegistryService registry,
    TelemetryMessageQueue<TelemetryIngestRequest> queue,
    CriticalAlertQueue alerts,
    CommandHistoryStack history,
    ActionRecommendationEngine recommender,
    TelemetryPipeline pipeline,
    ConsumerControl control,
    SensorCategory? category, DeviceStatus? status, string? query) =>
{
    var all = registry.All();
    return Results.Ok(new
    {
        Devices = registry.Search(category, status, query),
        DeviceOptions = all.Select(d => new { d.MacAddress, d.DeploymentLocation, d.LastMetricName, d.LastUnit }).ToList(),
        TotalDevices = all.Count,
        Queue = new { QueuedCount = queue.Count, MaxDepth = queue.MaxDepth, ConsumerPaused = control.Paused, Snapshot = queue.Snapshot(10) },
        Alerts = new { Count = alerts.Count, OrderedByPriority = alerts.PreviewInPriorityOrder(), RecentlyProcessed = alerts.RecentlyProcessed(5) },
        History = new { Count = history.Count, MostRecentFirst = history.Snapshot() },
        Disconnected = registry.DisconnectedMacs(),
        Timeline = registry.Timeline(null, null, 20, newestFirst: true),
        Recommendations = recommender.GetSuggestions(registry),
        Stats = pipeline.Stats()
    });
})
.WithName("GetDashboard");

app.MapMeshEndpoints();
app.Run();

static DeploymentNode SeedDeploymentTree() => new()
{
    Name = "Substation A",
    BreakerCapacityWatts = 12000,
    CurrentLoadWatts = 200,
    Children =
    {
        new DeploymentNode
        {
            Name = "Main DB",
            BreakerCapacityWatts = 8000,
            CurrentLoadWatts = 300,
            Children =
            {
                new DeploymentNode
                {
                    Name = "Inverter Array 01",
                    BreakerCapacityWatts = 4000,
                    CurrentLoadWatts = 500,
                    Children =
                    {
                        new DeploymentNode { Name = "MPPT Tracker 04", BreakerCapacityWatts = 3000, CurrentLoadWatts = 3450 }
                    }
                }
            }
        }
    }
};
