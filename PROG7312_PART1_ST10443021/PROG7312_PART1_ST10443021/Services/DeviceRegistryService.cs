using PROG7312_PART1_ST10443021.Models;

namespace PROG7312_PART1_ST10443021.Services;

/// <summary>
/// Central live-state service for every device on the mesh. It deliberately
/// combines four collections in one place because a single incoming packet has
/// to update them together, atomically:
///
/// 1. <see cref="Dictionary{TKey,TValue}"/> keyed by MAC address gives the O(1)
///    "does this device exist, what was its last reading" lookup needed every
///    time a packet arrives (Microsoft, 2026i).
/// 2. <see cref="SortedDictionary{TKey,TValue}"/> keyed by <see cref="TimelineKey"/>
///    keeps every reading in chronological order on insert (O(log n)), so the
///    dashboard's timeline charts enumerate it instead of sorting on every
///    request (Microsoft, 2026j). It is capped at <see cref="MaxTimelineEntries"/>
///    so memory stays flat under continuous load.
/// 3. <see cref="HashSet{T}"/> of disconnected MACs: HashSet.Add returns false
///    for a MAC already present, which is used directly to stop duplicate
///    disconnect alerts for the same sensor (Microsoft, 2026l).
/// 4. A per-device+metric rolling window of recent numeric values (a second
///    Dictionary) that the recommendation engine uses for trend detection.
///
/// Thread safety (marking-report fix): the original collections were not
/// thread-safe, yet the dashboard polls many endpoints at once while the
/// background consumer writes. Every public member now takes one private lock
/// (Microsoft, 2026m), and callers only ever receive copies, so a response is
/// never serialised while another thread mutates the underlying collection.
/// </summary>
public sealed class DeviceRegistryService
{
    private const int MaxTimelineEntries = 5000;
    private const int MaxWindowPoints = 40;

    private readonly object _sync = new();
    private readonly Dictionary<string, DeviceState> _devicesByMac = new(StringComparer.OrdinalIgnoreCase);
    private readonly SortedDictionary<TimelineKey, TelemetryLogEntry> _timeline = new();
    private readonly HashSet<string> _disconnectedMacs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<(DateTimeOffset At, double Value)>> _windows = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (string Mac, string Location, string Metric, string Unit)> _windowMeta = new(StringComparer.OrdinalIgnoreCase);
    private long _timelineSequence;

    public int DeviceCount
    {
        get { lock (_sync) { return _devicesByMac.Count; } }
    }

    public int TimelineCount
    {
        get { lock (_sync) { return _timeline.Count; } }
    }

    // ------------------------------------------------------------------
    // Writes
    // ------------------------------------------------------------------

    /// <summary>
    /// Registers a device if it is new, or updates its cached state if it is
    /// known (an O(1) dictionary lookup either way), then appends the reading to
    /// the sorted timeline. Returns a copy of the up-to-date state.
    /// </summary>
    public DeviceState RecordReading(
        string macAddress, string deploymentLocation, SensorCategory category,
        string metricName, string unit, string valueDisplay, double? numericValue, DeviceStatus status)
    {
        lock (_sync)
        {
            var device = GetOrCreate(macAddress, deploymentLocation, category);
            var now = DateTimeOffset.UtcNow;

            device.DeploymentLocation = deploymentLocation;
            device.Category = category;
            device.LastMetricName = metricName;
            device.LastUnit = unit;
            device.LastValueDisplay = valueDisplay;
            device.LastNumericValue = numericValue;
            device.Status = status;
            device.LastSeenUtc = now;
            device.ReadingCount++;

            AppendTimeline(new TelemetryLogEntry(device.MacAddress, metricName, valueDisplay, numericValue, unit, status, now));

            if (numericValue.HasValue)
                AppendWindow(device, metricName, unit, now, numericValue.Value);

            // A fresh reading proves the node is alive again.
            _disconnectedMacs.Remove(macAddress);

            return device.Clone();
        }
    }

    /// <summary>Makes sure a device exists (used when a sensor is registered on the Ingestion page).</summary>
    public DeviceState EnsureDevice(string macAddress, string deploymentLocation, SensorCategory category)
    {
        lock (_sync)
        {
            var device = GetOrCreate(macAddress, deploymentLocation, category);
            return device.Clone();
        }
    }

    /// <summary>
    /// Flags a device as disconnected. HashSet.Add returns false if the MAC is
    /// already present, so the caller can tell a genuinely new disconnect from a
    /// duplicate re-report of the same outage (Microsoft, 2026l).
    /// </summary>
    public bool ReportDisconnect(string macAddress)
    {
        lock (_sync)
        {
            bool isNew = _disconnectedMacs.Add(macAddress);
            if (_devicesByMac.TryGetValue(macAddress, out var device))
                device.Status = DeviceStatus.Disconnected;
            return isNew;
        }
    }

    /// <summary>
    /// Clears a disconnect flag AND restores the device's status (marking-report
    /// fix: the original removed the MAC from the set but left the status as
    /// Disconnected). The next real reading will set the precise status.
    /// </summary>
    public bool ReportReconnect(string macAddress)
    {
        lock (_sync)
        {
            bool removed = _disconnectedMacs.Remove(macAddress);
            if (_devicesByMac.TryGetValue(macAddress, out var device) && device.Status == DeviceStatus.Disconnected)
            {
                device.Status = DeviceStatus.Normal;
                device.LastSeenUtc = DateTimeOffset.UtcNow;
            }
            return removed;
        }
    }

    /// <summary>
    /// Heartbeat sweep: any device silent for longer than <paramref name="timeout"/>
    /// is flagged as disconnected. The HashSet guarantees each outage is reported
    /// exactly once however many sweeps run. Returns the newly disconnected MACs.
    /// </summary>
    public IReadOnlyList<string> SweepStale(TimeSpan timeout)
    {
        lock (_sync)
        {
            var now = DateTimeOffset.UtcNow;
            var newlyDisconnected = new List<string>();
            foreach (var device in _devicesByMac.Values)
            {
                if (device.ReadingCount == 0) continue;               // registered but never reported: not an outage
                if (now - device.LastSeenUtc <= timeout) continue;
                if (_disconnectedMacs.Add(device.MacAddress))         // false means already flagged: duplicate suppressed
                {
                    device.Status = DeviceStatus.Disconnected;
                    newlyDisconnected.Add(device.MacAddress);
                }
            }
            return newlyDisconnected;
        }
    }

    /// <summary>
    /// Applies a manual override to one device (or every device when
    /// <paramref name="macAddress"/> is "*") and returns snapshots of the state
    /// BEFORE the change so the Stack-based Undo can restore it exactly.
    /// The device's sensor status is deliberately left untouched: an override
    /// must never silently clear an Anomaly (marking-report fix).
    /// </summary>
    public (bool Found, IReadOnlyList<DeviceOverrideSnapshot> Before, string Previous, string Applied) ApplyOverride(
        CommandType type, string macAddress, string? parameter)
    {
        lock (_sync)
        {
            List<DeviceState> targets;
            if (macAddress == "*")
                targets = _devicesByMac.Values.ToList();
            else if (_devicesByMac.TryGetValue(macAddress, out var single))
                targets = new List<DeviceState> { single };
            else
                return (false, Array.Empty<DeviceOverrideSnapshot>(), "", $"Device {macAddress} not found.");

            var before = new List<DeviceOverrideSnapshot>();
            foreach (var device in targets)
            {
                before.Add(new DeviceOverrideSnapshot(device.MacAddress, new Dictionary<string, string>(device.ActiveOverrides)));

                switch (type)
                {
                    case CommandType.TogglePump:
                        device.ActiveOverrides["TogglePump"] = Flip(device, "TogglePump", "ON", "OFF");
                        break;
                    case CommandType.ToggleRelay:
                        device.ActiveOverrides["ToggleRelay"] = Flip(device, "ToggleRelay", "ON", "OFF");
                        break;
                    case CommandType.SetValveState:
                        device.ActiveOverrides["SetValveState"] = !string.IsNullOrWhiteSpace(parameter)
                            ? parameter.Trim()
                            : Flip(device, "SetValveState", "Open", "Closed");
                        break;
                    case CommandType.EmergencyShutdownAll:
                        device.ActiveOverrides["TogglePump"] = "OFF";
                        device.ActiveOverrides["ToggleRelay"] = "OFF";
                        device.ActiveOverrides["SetValveState"] = "Closed";
                        device.ActiveOverrides["EmergencyShutdown"] = "ACTIVE";
                        break;
                }

                AppendTimeline(new TelemetryLogEntry(
                    device.MacAddress, $"Command:{type}", FormatOverrides(device), null, "", device.Status, DateTimeOffset.UtcNow));
            }

            string previous = targets.Count == 1
                ? Describe(before[0].Overrides)
                : $"{targets.Count} devices (previous overrides saved)";
            string applied = targets.Count == 1
                ? FormatOverrides(targets[0])
                : $"{type} applied to {targets.Count} devices";
            return (true, before, previous, applied);
        }
    }

    /// <summary>Restores overrides from snapshots captured by <see cref="ApplyOverride"/> (Undo).</summary>
    public void RestoreOverrides(IEnumerable<DeviceOverrideSnapshot> snapshots)
    {
        lock (_sync)
        {
            foreach (var snap in snapshots)
            {
                if (_devicesByMac.TryGetValue(snap.MacAddress, out var device))
                {
                    device.ActiveOverrides = new Dictionary<string, string>(snap.Overrides);
                    AppendTimeline(new TelemetryLogEntry(
                        device.MacAddress, "Command:Undo", FormatOverrides(device), null, "", device.Status, DateTimeOffset.UtcNow));
                }
            }
        }
    }

    // ------------------------------------------------------------------
    // Reads (all return copies)
    // ------------------------------------------------------------------

    /// <summary>O(1) lookup used before issuing an override.</summary>
    public DeviceState? TryGet(string macAddress)
    {
        lock (_sync)
        {
            return _devicesByMac.TryGetValue(macAddress, out var device) ? device.Clone() : null;
        }
    }

    public IReadOnlyList<DeviceState> All()
    {
        lock (_sync)
        {
            return _devicesByMac.Values.OrderBy(d => d.MacAddress, StringComparer.OrdinalIgnoreCase).Select(d => d.Clone()).ToList();
        }
    }

    /// <summary>
    /// Search/filter used by the Real-Time Command Stream page so operators can
    /// find devices by category, alert state or free text (MAC, location, metric).
    /// A LINQ filter over the dictionary's values: O(n) only over the live device
    /// set, never over historical readings.
    /// </summary>
    public IReadOnlyList<DeviceState> Search(SensorCategory? category, DeviceStatus? status, string? query)
    {
        lock (_sync)
        {
            IEnumerable<DeviceState> results = _devicesByMac.Values;

            if (category.HasValue)
                results = results.Where(d => d.Category == category.Value);

            if (status.HasValue)
                results = results.Where(d => d.Status == status.Value);

            if (!string.IsNullOrWhiteSpace(query))
            {
                string q = query.Trim();
                results = results.Where(d =>
                    d.MacAddress.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    d.DeploymentLocation.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    d.LastMetricName.Contains(q, StringComparison.OrdinalIgnoreCase));
            }

            return results.OrderBy(d => d.MacAddress, StringComparer.OrdinalIgnoreCase).Select(d => d.Clone()).ToList();
        }
    }

    /// <summary>
    /// Chronological reading log. Because SortedDictionary already maintains key
    /// order on every insert, ascending order is a plain enumeration with no
    /// sort step. <paramref name="newestFirst"/> flips it for list displays.
    /// Only numeric entries are returned when <paramref name="numericOnly"/> is set (chart feed).
    /// </summary>
    public IReadOnlyList<TelemetryLogEntry> Timeline(
        string? macAddress, string? metricName, int take, bool newestFirst, bool numericOnly = false)
    {
        take = Math.Clamp(take, 1, MaxTimelineEntries);
        lock (_sync)
        {
            IEnumerable<TelemetryLogEntry> entries = _timeline.Values;
            if (!string.IsNullOrWhiteSpace(macAddress))
                entries = entries.Where(e => e.DeviceMacAddress.Equals(macAddress, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(metricName))
                entries = entries.Where(e => e.MetricName.Equals(metricName, StringComparison.OrdinalIgnoreCase));
            if (numericOnly)
                entries = entries.Where(e => e.NumericValue.HasValue);

            var latest = entries.TakeLast(take).ToList();   // still ascending
            if (newestFirst) latest.Reverse();
            return latest;
        }
    }

    public IReadOnlyList<string> DisconnectedMacs()
    {
        lock (_sync) { return _disconnectedMacs.OrderBy(m => m, StringComparer.OrdinalIgnoreCase).ToList(); }
    }

    /// <summary>Copies of every rolling numeric window, for the recommendation engine's trend detection.</summary>
    public IReadOnlyList<NumericWindow> NumericWindows()
    {
        lock (_sync)
        {
            var result = new List<NumericWindow>(_windows.Count);
            foreach (var (key, points) in _windows)
            {
                var meta = _windowMeta[key];
                result.Add(new NumericWindow(meta.Mac, meta.Location, meta.Metric, meta.Unit, points.ToArray()));
            }
            return result;
        }
    }

    // ------------------------------------------------------------------
    // Private helpers (callers already hold _sync)
    // ------------------------------------------------------------------

    private DeviceState GetOrCreate(string macAddress, string deploymentLocation, SensorCategory category)
    {
        if (!_devicesByMac.TryGetValue(macAddress, out var device))
        {
            device = new DeviceState { MacAddress = macAddress, DeploymentLocation = deploymentLocation, Category = category };
            _devicesByMac[macAddress] = device;
        }
        return device;
    }

    private void AppendTimeline(TelemetryLogEntry entry)
    {
        _timeline[new TimelineKey(entry.TimestampUtc, _timelineSequence++)] = entry;
        if (_timeline.Count > MaxTimelineEntries)
            _timeline.Remove(_timeline.Keys.First());   // drop the oldest key, O(log n)
    }

    private void AppendWindow(DeviceState device, string metric, string unit, DateTimeOffset at, double value)
    {
        string key = $"{device.MacAddress}|{metric}";
        if (!_windows.TryGetValue(key, out var points))
        {
            points = new List<(DateTimeOffset At, double Value)>();
            _windows[key] = points;
        }
        _windowMeta[key] = (device.MacAddress, device.DeploymentLocation, metric, unit);
        points.Add((at, value));
        if (points.Count > MaxWindowPoints) points.RemoveAt(0);
    }

    private static string Flip(DeviceState device, string key, string on, string off) =>
        device.ActiveOverrides.TryGetValue(key, out var current) && current == on ? off : on;

    private static string FormatOverrides(DeviceState device) => Describe(device.ActiveOverrides);

    private static string Describe(IReadOnlyDictionary<string, string> overrides) =>
        overrides.Count == 0 ? "no overrides" : string.Join(", ", overrides.Select(kv => $"{kv.Key}={kv.Value}"));
}
