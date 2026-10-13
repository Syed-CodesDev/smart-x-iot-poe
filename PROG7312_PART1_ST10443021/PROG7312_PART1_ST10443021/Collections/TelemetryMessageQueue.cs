using System.Diagnostics.CodeAnalysis;

namespace PROG7312_PART1_ST10443021.Collections;

/// <summary>
/// Wraps a <see cref="Queue{T}"/> to give the gateway standard First-In-First-Out
/// processing of incoming telemetry packets, as thousands of ESP32 nodes
/// publish readings continuously (Microsoft, 2026k).
///
/// Queue&lt;T&gt; itself is not thread-safe, but here one set of threads (HTTP
/// requests carrying device packets) produces while another (the background
/// consumer, see TelemetryConsumerService) consumes. Every operation therefore
/// takes the same private lock (Microsoft, 2026m). The lock is held only for
/// the O(1) enqueue/dequeue itself, never while a packet is being processed,
/// so producers are never blocked by slow consumers.
///
/// The queue is bounded. A gateway that accepts packets faster than it can
/// process them would otherwise grow without limit, so once
/// <see cref="MaxDepth"/> is reached <see cref="TryEnqueue"/> returns false and
/// the API answers with a back-pressure error that a device can retry on.
/// </summary>
/// <typeparam name="T">The shape of the raw message being queued (an incoming telemetry ingest request).</typeparam>
public sealed class TelemetryMessageQueue<T>(int maxDepth = 10_000)
{
    private readonly object _sync = new();
    private readonly Queue<T> _queue = new();

    public int MaxDepth { get; } = maxDepth;

    public int Count
    {
        get { lock (_sync) { return _queue.Count; } }
    }

    /// <summary>Adds a packet at the back of the queue. O(1) amortised. Returns false when the queue is full.</summary>
    public bool TryEnqueue(T message)
    {
        lock (_sync)
        {
            if (_queue.Count >= MaxDepth) return false;
            _queue.Enqueue(message);
            return true;
        }
    }

    /// <summary>Removes and returns the oldest waiting packet. O(1). Returns false when empty.</summary>
    public bool TryDequeue([MaybeNullWhen(false)] out T message)
    {
        lock (_sync)
        {
            if (_queue.Count > 0)
            {
                message = _queue.Dequeue();
                return true;
            }
            message = default;
            return false;
        }
    }

    /// <summary>Non-destructive snapshot of the oldest <paramref name="take"/> packets still waiting, oldest first.</summary>
    public IReadOnlyList<T> Snapshot(int take = 25)
    {
        lock (_sync)
        {
            return _queue.Take(Math.Max(take, 0)).ToList();
        }
    }
}
