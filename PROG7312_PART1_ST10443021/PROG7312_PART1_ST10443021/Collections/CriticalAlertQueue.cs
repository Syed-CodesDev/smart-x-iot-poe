using System.Diagnostics.CodeAnalysis;
using PROG7312_PART1_ST10443021.Models;

namespace PROG7312_PART1_ST10443021.Collections;

/// <summary>
/// Wraps the built-in <see cref="PriorityQueue{TElement,TPriority}"/> (a binary
/// min-heap) so that a severe power spike or a critical moisture-drop alert is
/// always dequeued before routine, lower-severity alerts regardless of arrival
/// order. That is the contract a priority queue provides and a plain FIFO
/// Queue&lt;T&gt; cannot (Microsoft, 2026h).
///
/// Priority is the tuple (severity, sequence). Critical = 0 is dequeued first
/// because PriorityQueue is a min-heap. The monotonically increasing sequence
/// is a tie-breaker: PriorityQueue is not stable, so without it two alerts of
/// the same severity could come out in arbitrary order. With it, equal
/// severities are processed first-come-first-served.
///
/// Duplicate suppression: automatic alerts are keyed by "mac|metric" in a
/// <see cref="HashSet{T}"/> (Microsoft, 2026l). A sensor stuck in a critical
/// state therefore raises ONE queued alert, not one per packet, which keeps the
/// operator's triage list readable and the heap small under load.
///
/// Thread safety: all members take a private lock (Microsoft, 2026m).
/// </summary>
public sealed class CriticalAlertQueue
{
    private const int MaxProcessedHistory = 50;

    private readonly object _sync = new();
    private readonly PriorityQueue<TelemetryAlert, (int Severity, long Sequence)> _heap = new();
    private readonly HashSet<string> _activeAutomaticKeys = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<TelemetryAlert> _processed = new();
    private long _sequence;
    private long _totalRaised;
    private long _totalSuppressed;

    public int Count
    {
        get { lock (_sync) { return _heap.Count; } }
    }

    public long TotalRaised
    {
        get { lock (_sync) { return _totalRaised; } }
    }

    public long TotalSuppressed
    {
        get { lock (_sync) { return _totalSuppressed; } }
    }

    private static string KeyOf(TelemetryAlert alert) => $"{alert.DeviceMacAddress}|{alert.MetricName}";

    /// <summary>Raises a manual alert. Always queued. O(log n).</summary>
    public void Enqueue(TelemetryAlert alert)
    {
        lock (_sync)
        {
            _heap.Enqueue(alert, ((int)alert.Severity, _sequence++));
            _totalRaised++;
        }
    }

    /// <summary>
    /// Raises an automatic alert unless one for the same device+metric is already
    /// waiting. Returns false when the alert was suppressed as a duplicate.
    /// </summary>
    public bool TryEnqueueUnique(TelemetryAlert alert)
    {
        lock (_sync)
        {
            if (!_activeAutomaticKeys.Add(KeyOf(alert)))
            {
                _totalSuppressed++;
                return false;
            }
            _heap.Enqueue(alert, ((int)alert.Severity, _sequence++));
            _totalRaised++;
            return true;
        }
    }

    /// <summary>Dequeues the single most urgent alert currently queued. O(log n).</summary>
    public bool TryProcessNext([MaybeNullWhen(false)] out TelemetryAlert alert)
    {
        lock (_sync)
        {
            if (_heap.TryDequeue(out var next, out _))
            {
                _activeAutomaticKeys.Remove(KeyOf(next));
                _processed.AddFirst(next);
                while (_processed.Count > MaxProcessedHistory)
                    _processed.RemoveLast();
                alert = next;
                return true;
            }
            alert = null;
            return false;
        }
    }

    /// <summary>
    /// Non-destructive, priority-ordered view for the dashboard. PriorityQueue
    /// deliberately offers only an UnorderedItems enumerator, because keeping an
    /// ordered enumerator would defeat the heap's O(log n) operations
    /// (Microsoft, 2026h), so the items are sorted by their priority on demand.
    /// </summary>
    public IReadOnlyList<TelemetryAlert> PreviewInPriorityOrder()
    {
        lock (_sync)
        {
            return _heap.UnorderedItems
                .OrderBy(item => item.Priority)
                .Select(item => item.Element)
                .ToList();
        }
    }

    /// <summary>The most recently processed alerts, newest first.</summary>
    public IReadOnlyList<TelemetryAlert> RecentlyProcessed(int take = 10)
    {
        lock (_sync) { return _processed.Take(Math.Max(take, 0)).ToList(); }
    }
}
