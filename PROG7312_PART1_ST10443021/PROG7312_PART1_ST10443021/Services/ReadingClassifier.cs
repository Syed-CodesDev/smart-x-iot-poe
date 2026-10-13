using PROG7312_PART1_ST10443021.Models;

namespace PROG7312_PART1_ST10443021.Services;

/// <summary>
/// Safe-operating bands for one kind of metric. A reading outside a Warn band is
/// a Warning; outside a Crit band it is an Anomaly (critical). Null means that
/// side is not checked. The bands mirror the nominal values already used by
/// InverterLoad in Part 1 (230V bus bar, 3000W safe inverter draw) and the
/// brief's own examples (a moisture drop below 20%).
/// </summary>
public sealed record MetricProfile(
    string Kind,
    double? WarnLow, double? CritLow,
    double? WarnHigh, double? CritHigh,
    string Description);

/// <summary>Resolves a <see cref="MetricProfile"/> from a metric name (and unit as a fallback).</summary>
public static class MetricProfiles
{
    private static readonly MetricProfile Voltage = new("Voltage", 223, 215, 237, 245, "bus-bar voltage");
    private static readonly MetricProfile Power = new("Power", null, null, 3000, 3500, "power draw");
    private static readonly MetricProfile Battery = new("Battery", 25, 15, null, null, "battery state of charge");
    private static readonly MetricProfile Temperature = new("Temperature", null, null, 45, 60, "temperature");
    private static readonly MetricProfile Moisture = new("Moisture", 30, 20, null, null, "soil moisture");

    public static MetricProfile? Resolve(string metricName, string unit)
    {
        string m = (metricName ?? "").ToLowerInvariant();
        if (m.Contains("moisture")) return Moisture;
        if (m.Contains("soc") || m.Contains("battery")) return Battery;
        if (m.Contains("temp")) return Temperature;
        if (m.Contains("voltage") || unit == "V") return Voltage;
        if (m.Contains("watt") || m.Contains("power") || unit == "W") return Power;
        return null;
    }
}

/// <summary>The classification of one raw reading.</summary>
/// <param name="Status">Normal, Warning or Anomaly.</param>
/// <param name="ValueDisplay">Human readable value, e.g. "231.4V" or "TRIPPED".</param>
/// <param name="NumericValue">Numeric value for charts and trend detection; null for booleans.</param>
/// <param name="CriticalReason">Non-null only for Anomaly readings: why the reading is critical. Drives automatic alerts.</param>
public sealed record Classification(DeviceStatus Status, string ValueDisplay, double? NumericValue, string? CriticalReason);

/// <summary>
/// Pure, side-effect-free rules that turn a raw reading into a status. Keeping it
/// static and stateless makes it trivially thread-safe and easy to unit test.
/// </summary>
public static class ReadingClassifier
{
    public static Classification Classify(TelemetryIngestRequest req)
    {
        string metric = req.MetricName ?? "";
        string unit = req.Unit ?? "";

        if (req.ValueType == TelemetryValueType.Bool)
        {
            bool flag = req.BoolValue ?? false;
            bool isFault = metric.Contains("trip", StringComparison.OrdinalIgnoreCase) ||
                           metric.Contains("fault", StringComparison.OrdinalIgnoreCase) ||
                           metric.Contains("breaker", StringComparison.OrdinalIgnoreCase);
            if (isFault)
            {
                return flag
                    ? new Classification(DeviceStatus.Anomaly, "TRIPPED", null, $"{metric} reports a fault (breaker tripped)")
                    : new Classification(DeviceStatus.Normal, "OK", null, null);
            }
            return new Classification(DeviceStatus.Normal, flag ? "ON" : "OFF", null, null);
        }

        double? numeric = null;
        if (req.ValueType == TelemetryValueType.Float && req.FloatValue.HasValue) numeric = req.FloatValue.Value;
        else if (req.ValueType == TelemetryValueType.Int && req.IntValue.HasValue) numeric = req.IntValue.Value;

        if (numeric is null)
            return new Classification(DeviceStatus.Normal, "—", null, null);

        double v = numeric.Value;
        string display = req.ValueType == TelemetryValueType.Int ? $"{(int)v}{unit}" : $"{v:F1}{unit}";
        var profile = MetricProfiles.Resolve(metric, unit);
        if (profile is null)
            return new Classification(DeviceStatus.Normal, display, v, null);

        if (profile.CritLow.HasValue && v < profile.CritLow.Value)
            return new Classification(DeviceStatus.Anomaly, display, v,
                $"Critical {profile.Description} drop: {display} (below {profile.CritLow.Value:0.#}{unit})");
        if (profile.CritHigh.HasValue && v > profile.CritHigh.Value)
            return new Classification(DeviceStatus.Anomaly, display, v,
                $"Critical {profile.Description} spike: {display} (above {profile.CritHigh.Value:0.#}{unit})");
        if ((profile.WarnLow.HasValue && v < profile.WarnLow.Value) ||
            (profile.WarnHigh.HasValue && v > profile.WarnHigh.Value))
            return new Classification(DeviceStatus.Warning, display, v, null);

        return new Classification(DeviceStatus.Normal, display, v, null);
    }
}
