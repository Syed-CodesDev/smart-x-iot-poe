using System.Collections;

namespace PROG7312_PART1_ST10443021.Collections;

/// <summary>
/// Custom fixed-capacity circular (ring) buffer collection.
///
/// Rationale: telemetry from the Micro-Grid mesh arrives at high frequency
/// (up to every 100ms per phase). A plain List&lt;T&gt; that keeps growing would
/// churn memory and eventually needs trimming logic bolted on; a List&lt;T&gt; that
/// is trimmed with RemoveAt(0) is O(n) per removal. This ring buffer instead
/// pre-allocates a fixed backing array once and overwrites the oldest slot in
/// O(1), which is the standard structure for bounded, high-throughput streaming
/// state such as "last N telemetry readings for live-dashboard use"
/// (Baeldung, 2024).
///
/// It sits alongside List&lt;T&gt; in the pipeline: the ring buffer holds the hot,
/// recent window used by the dashboard/radar; TelemetryBatchProcessor commits
/// cleaned batch averages into a List&lt;T&gt; for longer-term history.
/// </summary>
public sealed class TelemetryRingBuffer<T> : IEnumerable<T>
{
    private readonly T[] _buffer;
    private int _head;      // index the NEXT item will be written to
    private int _count;     // number of live items currently stored

    public int Capacity { get; }
    public int Count => _count;

    public TelemetryRingBuffer(int capacity)
    {
        if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be positive.");
        Capacity = capacity;
        _buffer = new T[capacity];
        _head = 0;
        _count = 0;
    }

    /// <summary>Adds an item, overwriting the oldest entry once the buffer is full. O(1).</summary>
    public void Add(T item)
    {
        _buffer[_head] = item;
        _head = (_head + 1) % Capacity;
        if (_count < Capacity) _count++;
    }

    /// <summary>Returns the most recently added items, newest first.</summary>
    public IEnumerable<T> GetSnapshot(int? take = null)
    {
        int items = take.HasValue ? Math.Min(take.Value, _count) : _count;
        for (int i = 0; i < items; i++)
        {
            int index = (_head - 1 - i + Capacity) % Capacity;
            yield return _buffer[index];
        }
    }

    public IEnumerator<T> GetEnumerator() => GetSnapshot().GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
