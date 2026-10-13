using System.Text.Json.Serialization;

namespace PROG7312_PART1_ST10443021.Models;

/// <summary>Current operational status of a device, derived from its most recent reading.</summary>
public enum DeviceStatus
{
    Normal,
    Warning,
    Anomaly,
    Disconnected
}

/// <summary>
/// The live, cached state of a single registered device/node. Stored in a
/// <see cref="Dictionary{TKey,TValue}"/> keyed by <see cref="MacAddress"/> so
/// that an incoming telemetry packet can find its device in O(1) instead of
/// scanning a list (Microsoft, 2026i). This is the "instantaneous lookup"
/// requirement for Part 2's live device cache.
///
/// Instances stored inside the registry are never handed out directly: the
/// registry returns <see cref="Clone"/> copies, so the JSON serialiser can
/// never enumerate a dictionary while another thread is mutating it.
/// </summary>
public sealed class DeviceState
{
    public required string MacAddress { get; init; }
    public required string DeploymentLocation { get; set; }
    public required SensorCategory Category { get; set; }
    public string LastMetricName { get; set; } = "—";
    public string LastValueDisplay { get; set; } = "—";
    public double? LastNumericValue { get; set; }
    public string LastUnit { get; set; } = "";
    public DeviceStatus Status { get; set; } = DeviceStatus.Normal;
    public DateTimeOffset LastSeenUtc { get; set; } = DateTimeOffset.UtcNow;
    public long ReadingCount { get; set; }

    /// <summary>Manual overrides currently in force, e.g. { "TogglePump": "ON" }.</summary>
    public Dictionary<string, string> ActiveOverrides { get; set; } = new();

    public DeviceState Clone() => new()
    {
        MacAddress = MacAddress,
        DeploymentLocation = DeploymentLocation,
        Category = Category,
        LastMetricName = LastMetricName,
        LastValueDisplay = LastValueDisplay,
        LastNumericValue = LastNumericValue,
        LastUnit = LastUnit,
        Status = Status,
        LastSeenUtc = LastSeenUtc,
        ReadingCount = ReadingCount,
        ActiveOverrides = new Dictionary<string, string>(ActiveOverrides)
    };
}

/// <summary>
/// A single chronological reading (or override event), used to build the
/// sorted timeline. <see cref="NumericValue"/> is null for non-numeric events
/// so the chart can skip them.
/// </summary>
public sealed record TelemetryLogEntry(
    string DeviceMacAddress,
    string MetricName,
    string ValueDisplay,
    double? NumericValue,
    string Unit,
    DeviceStatus Status,
    DateTimeOffset TimestampUtc);

/// <summary>A numeric reading window for one device+metric, used by trend detection.</summary>
public sealed record NumericWindow(
    string MacAddress,
    string DeploymentLocation,
    string MetricName,
    string Unit,
    IReadOnlyList<(DateTimeOffset At, double Value)> Points);

/// <summary>
/// Composite key for <see cref="Services.DeviceRegistryService"/>'s timeline.
///
/// A plain SortedDictionary&lt;DateTimeOffset, TelemetryLogEntry&gt; is not safe
/// here: two readings can legitimately share the exact same timestamp (e.g.
/// two sensors processed in the same batch), and SortedDictionary keys must be
/// unique or the second insert throws (Microsoft, 2026j). Appending a
/// monotonically increasing sequence number as a tie-breaker keeps every key
/// unique while preserving chronological ordering, since CompareTo sorts by
/// Timestamp first and only falls back to Sequence when timestamps are equal.
/// </summary>
public readonly struct TimelineKey(DateTimeOffset timestamp, long sequence) : IComparable<TimelineKey>
{
    public DateTimeOffset Timestamp { get; } = timestamp;
    public long Sequence { get; } = sequence;

    public int CompareTo(TimelineKey other)
    {
        int byTime = Timestamp.CompareTo(other.Timestamp);
        return byTime != 0 ? byTime : Sequence.CompareTo(other.Sequence);
    }
}
