namespace PROG7312_PART1_ST10443021.Collections;

/// <summary>
/// Self-balancing AVL tree with inclusive, pruned range queries. After every
/// insert and delete the heights of a node's two subtrees differ by at most
/// one, so the tree height stays O(log n) even when keys arrive in sorted
/// order, which is exactly how timestamped telemetry arrives. A plain binary
/// search tree would degrade into a linked list in that case (Adelson-Velsky and Landis, 1962;
/// NIST, n.d.; Sedgewick and Wayne, 2011).
///
/// Search, insert and delete cost O(log n). A range query costs O(log n + k)
/// for k entries inside the range. The caller owns synchronisation.
/// </summary>
public sealed class AvlTree<TKey, TValue> where TKey : IComparable<TKey>
{
    private sealed class Node(TKey key, TValue value)
    {
        public TKey Key = key;
        public TValue Value = value;
        public Node? Left, Right;
        public int Height = 1;
    }

    private Node? _root;

    public int Count { get; private set; }
    public int Height => HeightOf(_root);

    private static int HeightOf(Node? node) => node?.Height ?? 0;
    private static void UpdateHeight(Node node) => node.Height = 1 + Math.Max(HeightOf(node.Left), HeightOf(node.Right));

    /// <summary>Right rotation: the left child becomes the subtree root.</summary>
    private static Node RotateRight(Node y)
    {
        var x = y.Left!;
        y.Left = x.Right;
        x.Right = y;
        UpdateHeight(y);
        UpdateHeight(x);
        return x;
    }

    /// <summary>Left rotation: the right child becomes the subtree root.</summary>
    private static Node RotateLeft(Node x)
    {
        var y = x.Right!;
        x.Right = y.Left;
        y.Left = x;
        UpdateHeight(x);
        UpdateHeight(y);
        return y;
    }

    /// <summary>
    /// Restores the AVL invariant at one node. Balance factor above 1 means
    /// left-heavy (LL or LR case) and below -1 means right-heavy (RR or RL).
    /// </summary>
    private static Node Rebalance(Node node)
    {
        UpdateHeight(node);
        int balance = HeightOf(node.Left) - HeightOf(node.Right);

        if (balance > 1)
        {
            if (HeightOf(node.Left!.Left) < HeightOf(node.Left.Right)) node.Left = RotateLeft(node.Left);   // LR case
            return RotateRight(node);
        }
        if (balance < -1)
        {
            if (HeightOf(node.Right!.Right) < HeightOf(node.Right.Left)) node.Right = RotateRight(node.Right);   // RL case
            return RotateLeft(node);
        }
        return node;
    }

    /// <summary>Inserts a key, or replaces the value if the key already exists.</summary>
    public void Insert(TKey key, TValue value) => _root = Put(_root, key, value);

    private Node Put(Node? node, TKey key, TValue value)
    {
        if (node is null)
        {
            Count++;
            return new Node(key, value);
        }

        int c = key.CompareTo(node.Key);
        if (c < 0) node.Left = Put(node.Left, key, value);
        else if (c > 0) node.Right = Put(node.Right, key, value);
        else node.Value = value;
        return Rebalance(node);
    }

    /// <summary>Removes a key if present; rebalances every node on the search path.</summary>
    public void Remove(TKey key) => _root = Delete(_root, key);

    private Node? Delete(Node? node, TKey key)
    {
        if (node is null) return null;

        int c = key.CompareTo(node.Key);
        if (c < 0) node.Left = Delete(node.Left, key);
        else if (c > 0) node.Right = Delete(node.Right, key);
        else
        {
            if (node.Left is null) { Count--; return node.Right; }
            if (node.Right is null) { Count--; return node.Left; }

            // Two children: copy the in-order successor up, then delete it from the right subtree.
            var successor = node.Right;
            while (successor.Left is not null) successor = successor.Left;
            node.Key = successor.Key;
            node.Value = successor.Value;
            node.Right = Delete(node.Right, successor.Key);
        }
        return Rebalance(node);
    }

    /// <summary>
    /// Returns entries with from &lt;= key &lt;= to in ascending order and stops
    /// after <paramref name="limit"/> matches. The left subtree is entered only
    /// when smaller in-range keys can exist and the right subtree only when
    /// larger ones can, so excluded subtrees are never enumerated. Visited is
    /// the number of nodes touched, which the dashboard reports as evidence.
    /// </summary>
    public (IReadOnlyList<TValue> Items, int Visited) Range(TKey from, TKey to, int limit, Func<TValue, bool>? predicate = null)
    {
        var rows = new List<TValue>();
        int visited = 0;

        void Walk(Node? node)
        {
            if (node is null || rows.Count >= limit) return;
            visited++;

            int lo = from.CompareTo(node.Key);
            int hi = to.CompareTo(node.Key);

            if (lo < 0) Walk(node.Left);
            if (rows.Count >= limit) return;
            if (lo <= 0 && hi >= 0 && (predicate is null || predicate(node.Value))) rows.Add(node.Value);
            if (hi > 0) Walk(node.Right);
        }

        if (limit > 0 && from.CompareTo(to) <= 0) Walk(_root);
        return (rows, visited);
    }

    /// <summary>Independent invariant audit (balance and stored heights) for regression and load checks.</summary>
    public bool IsBalanced()
    {
        (bool Valid, int Height) Check(Node? node)
        {
            if (node is null) return (true, 0);
            var left = Check(node.Left);
            var right = Check(node.Right);
            int height = 1 + Math.Max(left.Height, right.Height);
            bool valid = left.Valid && right.Valid && Math.Abs(left.Height - right.Height) <= 1 && node.Height == height;
            return (valid, height);
        }
        return Check(_root).Valid;
    }
}
