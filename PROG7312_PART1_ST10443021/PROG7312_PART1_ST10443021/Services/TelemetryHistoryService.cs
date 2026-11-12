using System.Diagnostics;
using PROG7312_PART1_ST10443021.Collections;
using PROG7312_PART1_ST10443021.Models;

namespace PROG7312_PART1_ST10443021.Services;

/// <summary>
/// Composite AVL key: UTC ticks give a timezone-independent time order and the
/// global sequence keeps readings that share a timestamp distinct.
/// </summary>
public readonly record struct HistoryKey(long UtcTicks, long Sequence) : IComparable<HistoryKey>
{
    public int CompareTo(HistoryKey other)
    {
        int byTime = UtcTicks.CompareTo(other.UtcTicks);
        return byTime != 0 ? byTime : Sequence.CompareTo(other.Sequence);
    }
}

public sealed record HistoryReading(long Sequence, string DeviceMacAddress, string MetricName,
    string ValueDisplay, double? NumericValue, string Unit, DateTimeOffset TimestampUtc);

public sealed record HistoryPage(IReadOnlyList<HistoryReading> Items, bool HasMore,
    string? NextTicks, long? NextSequence, int VisitedNodes, int TreeHeight, int SensorEntries, double ElapsedMs);

/// <summary>
/// Historical telemetry archive. A dictionary lookup (expected O(1)) selects
/// the sensor's own AVL tree, so a query never scans other sensors' readings.
/// A global arrival queue caps memory at <see cref="Capacity"/> entries and
/// evicts the oldest arrival through balanced AVL deletion
/// (Microsoft, 2026i; NIST, n.d.). The archive lives in memory for the data
/// structure assessment, so it resets when the API restarts; it is not a
/// durable store.
/// </summary>
public sealed class TelemetryHistoryService
{
    public const int Capacity = 500_000;

    private readonly object _sync = new();
    private readonly Dictionary<string, AvlTree<HistoryKey, HistoryReading>> _trees = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<(string Mac, HistoryKey Key)> _arrival = new();
    private long _sequence;

    public int Count { get { lock (_sync) return _arrival.Count; } }

    public void Add(string mac, string metric, string display, double? value, string unit, DateTimeOffset at)
    {
        lock (_sync)
        {
            if (!_trees.TryGetValue(mac, out var tree)) _trees[mac] = tree = new AvlTree<HistoryKey, HistoryReading>();

            var key = new HistoryKey(at.UtcTicks, ++_sequence);
            tree.Insert(key, new HistoryReading(_sequence, mac, metric, display, value, unit, at.ToUniversalTime()));
            _arrival.Enqueue((mac, key));

            if (_arrival.Count > Capacity)
            {
                // Retention is by arrival order, so a late packet with an old event time is not evicted first.
                var oldest = _arrival.Dequeue();
                var oldestTree = _trees[oldest.Mac];
                oldestTree.Remove(oldest.Key);
                if (oldestTree.Count == 0) _trees.Remove(oldest.Mac);
            }
        }
    }

    /// <summary>
    /// Inclusive UTC range query for one sensor with an optional metric filter.
    /// The cursor (afterTicks, afterSequence) resumes strictly after the last
    /// row of the previous page, so equal-timestamp readings are neither lost
    /// nor repeated. One extra row is requested to learn whether more exist.
    /// </summary>
    public HistoryPage Query(string mac, DateTimeOffset from, DateTimeOffset to, int take,
        string? metric = null, long? afterTicks = null, long? afterSequence = null)
    {
        var watch = Stopwatch.StartNew();
        lock (_sync)
        {
            if (!_trees.TryGetValue(mac, out var tree))
                return new HistoryPage([], false, null, null, 0, 0, 0, watch.Elapsed.TotalMilliseconds);

            var low = new HistoryKey(from.UtcTicks, long.MinValue);
            if (afterTicks.HasValue && afterSequence.HasValue)
            {
                var cursor = new HistoryKey(afterTicks.Value, afterSequence.Value);
                if (cursor.CompareTo(low) >= 0) low = cursor;
            }
            var high = new HistoryKey(to.UtcTicks, long.MaxValue);

            var result = tree.Range(low, high, take + 1, r =>
                (!afterSequence.HasValue || r.TimestampUtc.UtcTicks != afterTicks || r.Sequence > afterSequence) &&
                (string.IsNullOrWhiteSpace(metric) || r.MetricName.Equals(metric, StringComparison.OrdinalIgnoreCase)));

            bool more = result.Items.Count > take;
            var rows = result.Items.Take(take).ToList();
            var last = rows.LastOrDefault();
            return new HistoryPage(rows, more,
                more ? last?.TimestampUtc.UtcTicks.ToString() : null, more ? last?.Sequence : null,
                result.Visited, tree.Height, tree.Count, watch.Elapsed.TotalMilliseconds);
        }
    }
}
