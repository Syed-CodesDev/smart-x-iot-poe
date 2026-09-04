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
// The frontend sends the category as a string (e.g. "BatteryManagement"),
// so a string-enum converter is required or every registration 400s.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// ASP.NET Core Minimal APIs are used for the ingestion/registration/telemetry
// endpoints below, in line with Microsoft's current recommended approach for
// building fast, low-ceremony HTTP APIs (Microsoft, 2026f).
//
// In-memory, thread-safe-enough-for-PoE state. A real deployment would swap
// these for a database, but the brief's focus is the data-structure mechanics.
builder.Services.AddSingleton<List<SensorProfile>>();
builder.Services.AddSingleton<TelemetryRingBuffer<TelemetryPacket<float>>>(_ => new TelemetryRingBuffer<TelemetryPacket<float>>(200));
builder.Services.AddSingleton<TelemetryRingBuffer<TelemetryPacket<int>>>(_ => new TelemetryRingBuffer<TelemetryPacket<int>>(200));
builder.Services.AddSingleton<TelemetryRingBuffer<TelemetryPacket<bool>>>(_ => new TelemetryRingBuffer<TelemetryPacket<bool>>(200));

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
// Pillar 1: Micro-Grid Ingestion & Telemetry (active)
// Pillar 2: Real-Time Command Stream (disabled – Part 2)
// Pillar 3: Network Topology & Mesh Routing (disabled – final PoE)
// ---------------------------------------------------------------------------
app.MapGet("/api/pillars", () => Results.Ok(new[]
{
    new { Id = 1, Title = "Micro-Grid Ingestion & Telemetry", Active = true,  Route = "/ingestion" },
    new { Id = 2, Title = "Real-Time Command Stream & History", Active = false, Route = "/command-stream" },
    new { Id = 3, Title = "Network Topology & Mesh Routing", Active = false, Route = "/topology" },
}))
.WithName("GetPillars");

// ---------------------------------------------------------------------------
// Sensor registration & media/log attachments
// ---------------------------------------------------------------------------
app.MapPost("/api/sensors", (SensorRegistrationRequest req, List<SensorProfile> sensors) =>
{
    if (string.IsNullOrWhiteSpace(req.DeviceMacAddress) || string.IsNullOrWhiteSpace(req.DeploymentLocation))
        return Results.BadRequest("DeviceMacAddress and DeploymentLocation are required.");

    var profile = new SensorProfile
    {
        DeviceMacAddress = req.DeviceMacAddress,
        DeploymentLocation = req.DeploymentLocation,
        Category = req.Category
    };
    sensors.Add(profile);
    return Results.Created($"/api/sensors/{profile.SensorId}", profile);
})
.WithName("RegisterSensor");

app.MapGet("/api/sensors", (List<SensorProfile> sensors) => Results.Ok(sensors))
    .WithName("ListSensors");

app.MapPost("/api/sensors/{id:guid}/upload", async (Guid id, IFormFile file, List<SensorProfile> sensors, FileUploadService uploadService) =>
{
    var sensor = sensors.FirstOrDefault(s => s.SensorId == id);
    if (sensor is null) return Results.NotFound($"Sensor {id} not found.");

    try
    {
        var attached = await uploadService.SaveEncryptedAsync(file);
        sensor.Attachments.Add(attached);
        return Results.Ok(attached);
    }
    catch (InvalidOperationException ex)
    {
        return Results.BadRequest(ex.Message);
    }
})
.DisableAntiforgery()
.WithName("UploadSensorAttachment");

// ---------------------------------------------------------------------------
// Telemetry ingestion — generic TelemetryPacket<T>, no boxing/unboxing.
// A single JSON DTO carries a `ValueType` discriminator so the Minimal API
// route (which cannot itself be generic) can dispatch to the correctly typed
// TelemetryPacket<float|int|bool> and push it into the matching ring buffer.
// ---------------------------------------------------------------------------
app.MapPost("/api/telemetry", (
    TelemetryIngestRequest req,
    TelemetryRingBuffer<TelemetryPacket<float>> floatBuffer,
    TelemetryRingBuffer<TelemetryPacket<int>> intBuffer,
    TelemetryRingBuffer<TelemetryPacket<bool>> boolBuffer) =>
{
    switch (req.ValueType)
    {
        case TelemetryValueType.Float:
            var floatPacket = new TelemetryPacket<float>
            {
                DeviceMacAddress = req.DeviceMacAddress,
                DeploymentLocation = req.DeploymentLocation,
                Category = req.Category,
                MetricName = req.MetricName,
                Value = req.FloatValue ?? 0f,
                Unit = req.Unit
            };
            floatBuffer.Add(floatPacket);
            return Results.Ok(floatPacket);

        case TelemetryValueType.Int:
            var intPacket = new TelemetryPacket<int>
            {
                DeviceMacAddress = req.DeviceMacAddress,
                DeploymentLocation = req.DeploymentLocation,
                Category = req.Category,
                MetricName = req.MetricName,
                Value = req.IntValue ?? 0,
                Unit = req.Unit
            };
            intBuffer.Add(intPacket);
            return Results.Ok(intPacket);

        case TelemetryValueType.Bool:
            var boolPacket = new TelemetryPacket<bool>
            {
                DeviceMacAddress = req.DeviceMacAddress,
                DeploymentLocation = req.DeploymentLocation,
                Category = req.Category,
                MetricName = req.MetricName,
                Value = req.BoolValue ?? false,
                Unit = req.Unit
            };
            boolBuffer.Add(boolPacket);
            return Results.Ok(boolPacket);

        default:
            return Results.BadRequest("Unknown ValueType.");
    }
})
.WithName("IngestTelemetry");

app.MapGet("/api/telemetry/recent", (
    TelemetryRingBuffer<TelemetryPacket<float>> floatBuffer,
    TelemetryRingBuffer<TelemetryPacket<int>> intBuffer,
    TelemetryRingBuffer<TelemetryPacket<bool>> boolBuffer,
    int take = 20) =>
{
    return Results.Ok(new
    {
        FloatReadings = floatBuffer.GetSnapshot(take).Select(p => p.ToString()),
        IntReadings = intBuffer.GetSnapshot(take).Select(p => p.ToString()),
        BoolReadings = boolBuffer.GetSnapshot(take).Select(p => p.ToString()),
    });
})
.WithName("GetRecentTelemetry");

// ---------------------------------------------------------------------------
// Jagged-array raw batch processing (100ms voltage spikes across 3 AC phases)
// ---------------------------------------------------------------------------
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

// ---------------------------------------------------------------------------
// Recursive deployment tree validation
// ---------------------------------------------------------------------------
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

// ---------------------------------------------------------------------------
// Operator overloading demo: combine/compare phase loads directly.
// ---------------------------------------------------------------------------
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

// ---------------------------------------------------------------------------
// Power Flow Vector Anomaly Radar feed — the dynamic engagement feature.
// Combines the deployment hierarchy with live-looking status per node so the
// frontend can render pulsing, colour-coded vectors instead of a plain bar.
// ---------------------------------------------------------------------------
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

// ---------------------------------------------------------------------------
// Request/response DTOs
// ---------------------------------------------------------------------------
public enum TelemetryValueType { Float, Int, Bool }

public sealed record SensorRegistrationRequest(string DeviceMacAddress, string DeploymentLocation, SensorCategory Category);

public sealed record TelemetryIngestRequest(
    string DeviceMacAddress,
    string DeploymentLocation,
    SensorCategory Category,
    string MetricName,
    string Unit,
    TelemetryValueType ValueType,
    float? FloatValue,
    int? IntValue,
    bool? BoolValue);