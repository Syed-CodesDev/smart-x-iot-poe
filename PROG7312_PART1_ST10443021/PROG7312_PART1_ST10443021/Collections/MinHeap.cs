namespace PROG7312_PART1_ST10443021.Collections;

/// <summary>
/// Array-backed binary min-heap written for the Smart-X mesh. A binary heap is
/// a complete binary tree stored in an array where the parent of index i is
/// (i - 1) / 2 and its children are 2i + 1 and 2i + 2. Every parent has a
/// priority less than or equal to its children, so the smallest priority is
/// always at index 0 (Sedgewick and Wayne, 2011; Cormen et al., 2022).
///
/// Enqueue sifts the new entry up and TryDequeue sifts the replacement root
/// down, so both cost O(log n) while peeking is O(1). Prim's algorithm uses it
/// to pick the cheapest crossing link and Dijkstra's algorithm uses it to pick
/// the closest unsettled node. The structure is not thread-safe; each
/// algorithm owns its own instance.
/// </summary>
/// <typeparam name="TElement">Item stored in the heap.</typeparam>
/// <typeparam name="TPriority">Ordering key; the smallest key leaves first.</typeparam>
public sealed class MinHeap<TElement, TPriority>
{
    private (TElement Element, TPriority Priority)[] _items = new (TElement, TPriority)[16];
    private readonly IComparer<TPriority> _comparer;

    public MinHeap(IComparer<TPriority>? comparer = null)
        => _comparer = comparer ?? Comparer<TPriority>.Default;

    /// <summary>Number of entries currently stored.</summary>
    public int Count { get; private set; }

    /// <summary>Adds an entry in O(log n) by sifting it up towards the root.</summary>
    public void Enqueue(TElement element, TPriority priority)
    {
        if (Count == _items.Length) Array.Resize(ref _items, _items.Length * 2);
        _items[Count] = (element, priority);
        SiftUp(Count);
        Count++;
    }

    /// <summary>Returns the smallest entry without removing it (O(1)).</summary>
    public bool TryPeek(out TElement element, out TPriority priority)
    {
        if (Count == 0)
        {
            element = default!;
            priority = default!;
            return false;
        }
        (element, priority) = _items[0];
        return true;
    }

    /// <summary>Removes and returns the smallest entry in O(log n).</summary>
    public bool TryDequeue(out TElement element, out TPriority priority)
    {
        if (Count == 0)
        {
            element = default!;
            priority = default!;
            return false;
        }

        (element, priority) = _items[0];
        Count--;
        if (Count > 0)
        {
            _items[0] = _items[Count];   // move the last leaf to the root, then restore order
            SiftDown(0);
        }
        _items[Count] = default;         // release the reference for the garbage collector
        return true;
    }

    /// <summary>Independent invariant audit used by the regression tests.</summary>
    public bool IsValidHeap()
    {
        for (int i = 1; i < Count; i++)
            if (_comparer.Compare(_items[(i - 1) / 2].Priority, _items[i].Priority) > 0)
                return false;
        return true;
    }

    private void SiftUp(int index)
    {
        var item = _items[index];
        while (index > 0)
        {
            int parent = (index - 1) / 2;
            if (_comparer.Compare(item.Priority, _items[parent].Priority) >= 0) break;
            _items[index] = _items[parent];
            index = parent;
        }
        _items[index] = item;
    }

    private void SiftDown(int index)
    {
        var item = _items[index];
        while (true)
        {
            int child = 2 * index + 1;
            if (child >= Count) break;
            if (child + 1 < Count && _comparer.Compare(_items[child + 1].Priority, _items[child].Priority) < 0)
                child++;                 // choose the smaller of the two children
            if (_comparer.Compare(_items[child].Priority, item.Priority) >= 0) break;
            _items[index] = _items[child];
            index = child;
        }
        _items[index] = item;
    }
}
