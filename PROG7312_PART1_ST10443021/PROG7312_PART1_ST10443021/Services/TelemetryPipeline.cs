using PROG7312_PART1_ST10443021.Collections;
using PROG7312_PART1_ST10443021.Models;

namespace PROG7312_PART1_ST10443021.Services;

/// <summary>What happened to a packet that was submitted to the gateway.</summary>
/// <param name="Accepted">False if the packet was rejected (invalid or queue full).</param>
/// <param name="Route">"FifoQueue" for routine packets, "CriticalBypass" for packets that skipped the FIFO queue.</param>
/// <param name="QueueDepth">FIFO queue depth after the call.</param>
/// <param name="Message">Short explanation.</param>
public sealed record IngestResult(bool Accepted, string Route, int QueueDepth, string Message);

/// <summary>A packet that has been taken off the FIFO queue and applied to the device registry.</summary>
public sealed record ProcessedPacket(TelemetryIngestRequest Request, DeviceStatus Status, DeviceState Device);

/// <summary>Counters shown on the dashboard's pipeline strip.</summary>
public sealed record PipelineStats(
    long Ingested, long Processed, long CriticalBypassed, long Rejected,
    long AlertsRaised, long AlertsSuppressed, int QueueDepth, int PendingAlerts);

/// <summary>Pause/resume switch and batch size for the background consumer.</summary>
public sealed class ConsumerControl
{
    private bool _paused;
    public bool Paused
    {
        get => Volatile.Read(ref _paused);
        set => Volatile.Write(ref _paused, value);
    }

    public int BatchSize { get; } = 50;
}

/// <summary>
/// The single ingestion path for device telemetry (in the
/// original, POST /api/telemetry wrote straight to the ring buffers and never
/// touched the Part 2 structures). Every packet that hits the API now flows:
///
///   device -> POST /api/telemetry -> Part 1 ring buffer (hot window)
///          -> classify (ReadingClassifier)
///               |-- critical? -> apply to registry IMMEDIATELY and raise a
///               |               PriorityQueue alert (bypasses the FIFO queue)
///               `-- routine   -> Queue&lt;T&gt; FIFO -> TelemetryConsumerService
///                                -> registry (Dictionary + SortedDictionary + HashSet)
///
/// Critical readings therefore never wait behind a backlog of routine packets,
/// which is the brief's "must bypass the standard queue and be processed
/// immediately" requirement. Counters use Interlocked so they stay correct
/// without a lock on the hot path (Microsoft, 2026p).
/// </summary>
public sealed class TelemetryPipeline(
    TelemetryRingBuffer<TelemetryPacket<float>> floatBuffer,
    TelemetryRingBuffer<TelemetryPacket<int>> intBuffer,
    TelemetryRingBuffer<TelemetryPacket<bool>> boolBuffer,
    TelemetryMessageQueue<TelemetryIngestRequest> queue,
    CriticalAlertQueue alerts,
    DeviceRegistryService registry,
    ActionRecommendationEngine engine,
    TelemetryHistoryService? history = null)
{
    private long _ingested;
    private long _processed;
    private long _criticalBypassed;
    private long _rejected;

    /// <summary>Accepts one packet from a device (or from the load generator).</summary>
    public IngestResult Ingest(TelemetryIngestRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.DeviceMacAddress) || string.IsNullOrWhiteSpace(req.MetricName))
        {
            Interlocked.Increment(ref _rejected);
            return new IngestResult(false, "Rejected", queue.Count, "DeviceMacAddress and MetricName are required.");
        }

        bool valid = req.ValueType switch
        {
            TelemetryValueType.Float => req.FloatValue.HasValue && float.IsFinite(req.FloatValue.Value) && req.IntValue is null && req.BoolValue is null,
            TelemetryValueType.Int => req.IntValue.HasValue && req.FloatValue is null && req.BoolValue is null,
            TelemetryValueType.Bool => req.BoolValue.HasValue && req.FloatValue is null && req.IntValue is null,
            _ => false
        };
        if (!valid)
        {
            Interlocked.Increment(ref _rejected);
            return new(false, "Rejected", queue.Count, "Supply exactly one finite value matching ValueType.");
        }
        // Freeze the event timestamp before queueing, so backlog delay cannot rewrite history.
        req = req with { TimestampUtc = req.TimestampUtc ?? DateTimeOffset.UtcNow };

        var classification = ReadingClassifier.Classify(req);

        if (classification.Status == DeviceStatus.Anomaly && classification.CriticalReason is not null)
        {
            WriteRingBuffer(req);
            Interlocked.Increment(ref _ingested);
            // Bypass: update the device now and put the alert on the priority queue.
            ApplyToRegistry(req, classification);
            Interlocked.Increment(ref _processed);
            Interlocked.Increment(ref _criticalBypassed);

            var alert = new TelemetryAlert(
                Guid.NewGuid(), req.DeviceMacAddress, AlertSeverity.Critical,
                classification.CriticalReason, DateTimeOffset.UtcNow, AlertSource.Automatic, req.MetricName);

            if (alerts.TryEnqueueUnique(alert))
                engine.RecordAlert(req.MetricName);

            return new IngestResult(true, "CriticalBypass", queue.Count, classification.CriticalReason);
        }

        if (!queue.TryEnqueue(req))
        {
            Interlocked.Increment(ref _rejected);
            return new IngestResult(false, "Rejected", queue.Count, "Telemetry queue is full; retry shortly.");
        }

        WriteRingBuffer(req);
        Interlocked.Increment(ref _ingested);
        return new IngestResult(true, "FifoQueue", queue.Count, "Queued for FIFO processing.");
    }

    /// <summary>Takes the oldest packet off the FIFO queue and applies it. Returns null when the queue is empty.</summary>
    public ProcessedPacket? ProcessNext()
    {
        if (!queue.TryDequeue(out var req)) return null;

        var classification = ReadingClassifier.Classify(req);
        var device = ApplyToRegistry(req, classification);
        Interlocked.Increment(ref _processed);
        return new ProcessedPacket(req, classification.Status, device);
    }

    /// <summary>Processes up to <paramref name="max"/> queued packets synchronously (used by seeding and load tests).</summary>
    public int Drain(int max)
    {
        int processed = 0;
        while (processed < max && ProcessNext() is not null)
            processed++;
        return processed;
    }

    public PipelineStats Stats() => new(
        Interlocked.Read(ref _ingested),
        Interlocked.Read(ref _processed),
        Interlocked.Read(ref _criticalBypassed),
        Interlocked.Read(ref _rejected),
        alerts.TotalRaised,
        alerts.TotalSuppressed,
        queue.Count,
        alerts.Count);

    private DeviceState ApplyToRegistry(TelemetryIngestRequest req, Classification c)
    {
        history?.Add(req.DeviceMacAddress, req.MetricName, c.ValueDisplay, c.NumericValue,
            req.Unit ?? "", req.TimestampUtc ?? DateTimeOffset.UtcNow);
        return registry.RecordReading(req.DeviceMacAddress, req.DeploymentLocation, req.Category,
            req.MetricName, req.Unit ?? "", c.ValueDisplay, c.NumericValue, c.Status);
    }

    private void WriteRingBuffer(TelemetryIngestRequest req)
    {
        string unit = req.Unit ?? "";
        switch (req.ValueType)
        {
            case TelemetryValueType.Float:
                floatBuffer.Add(new TelemetryPacket<float>
                {
                    DeviceMacAddress = req.DeviceMacAddress, DeploymentLocation = req.DeploymentLocation,
                    Category = req.Category, MetricName = req.MetricName, Value = req.FloatValue ?? 0f, Unit = unit
                });
                break;
            case TelemetryValueType.Int:
                intBuffer.Add(new TelemetryPacket<int>
                {
                    DeviceMacAddress = req.DeviceMacAddress, DeploymentLocation = req.DeploymentLocation,
                    Category = req.Category, MetricName = req.MetricName, Value = req.IntValue ?? 0, Unit = unit
                });
                break;
            case TelemetryValueType.Bool:
                boolBuffer.Add(new TelemetryPacket<bool>
                {
                    DeviceMacAddress = req.DeviceMacAddress, DeploymentLocation = req.DeploymentLocation,
                    Category = req.Category, MetricName = req.MetricName, Value = req.BoolValue ?? false, Unit = unit
                });
                break;
        }
    }
}
