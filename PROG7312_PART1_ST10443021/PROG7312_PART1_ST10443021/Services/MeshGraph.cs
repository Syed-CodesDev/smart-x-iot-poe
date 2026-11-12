using PROG7312_PART1_ST10443021.Collections;

namespace PROG7312_PART1_ST10443021.Services;

public sealed record MeshNode(string Id, string Label, string Subnet, bool IsGateway = false);
public sealed record MeshEdge(string From, string To, double Cost);
public sealed record TraversalResult(IReadOnlyList<string> Connected, IReadOnlyList<string> Down,
    IReadOnlyList<string> Unreachable, IReadOnlyDictionary<string, string> Parents);
public sealed record ForestResult(IReadOnlyList<MeshEdge> Edges, double TotalCost, int Components, int ActiveNodes);
public sealed record RouteResult(bool Reachable, IReadOnlyList<string> Path, double? Cost, string Message);

/// <summary>
/// Undirected, weighted adjacency-list snapshot of the IoT mesh. Vertices are
/// ESP32 sensors plus the gateway and edges are possible wireless hops, so the
/// structure needs O(V + E) space (Sedgewick and Wayne, 2011). Offline
/// vertices and their incident edges are excluded before any algorithm runs,
/// which is how a failure is reflected in routing.
///
/// Edge cost is a relative simulated energy cost per packet, not a measured
/// RSSI or battery figure. Algorithms and complexity:
///   BFS (Traverse)            O(V + E)
///   Prim (MinimumSpanningForest) O(V + E log E) with a binary heap
///   Dijkstra (ShortestRoute)  O((V + E) log E) with a binary heap
///   DFS lowpoint (CriticalRelays) O(V + E)
/// Prim minimises the total backbone cost while Dijkstra minimises the cost of
/// one source-to-gateway path, so the two answers can differ (Sedgewick and
/// Wayne, 2011; Cormen et al., 2022).
/// </summary>
public sealed class MeshGraph
{
    public IReadOnlyList<MeshNode> Nodes { get; }
    public IReadOnlyList<MeshEdge> Edges { get; }
    public HashSet<string> Down { get; }

    // Only active (online) vertices have an entry; this is the "active snapshot".
    private readonly Dictionary<string, List<(string To, double Cost)>> _adj = new(StringComparer.OrdinalIgnoreCase);

    public MeshGraph(IEnumerable<MeshNode> nodes, IEnumerable<MeshEdge> edges, IEnumerable<string>? down = null)
    {
        Nodes = nodes.ToArray();
        Edges = edges.ToArray();
        Down = new HashSet<string>(down ?? [], StringComparer.OrdinalIgnoreCase);

        foreach (var node in Nodes)
            if (!Down.Contains(node.Id)) _adj[node.Id] = [];

        foreach (var edge in Edges)
        {
            if (!double.IsFinite(edge.Cost) || edge.Cost <= 0)
                throw new ArgumentException("Edge cost must be finite and positive.");

            // An edge is active only when both endpoints are online; it is stored
            // in both neighbour lists because the wireless link is bidirectional.
            if (_adj.TryGetValue(edge.From, out var fromList) && _adj.TryGetValue(edge.To, out var toList))
            {
                fromList.Add((edge.To, edge.Cost));
                toList.Add((edge.From, edge.Cost));
            }
        }
    }

    /// <summary>
    /// Breadth-first search from the gateway (or any chosen root). Each vertex
    /// is marked once, so cycles in the mesh cost nothing extra. The parent
    /// table records the next hop towards the root for every reachable node
    /// (Sedgewick and Wayne, 2011).
    /// </summary>
    public TraversalResult Traverse(string root)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var parents = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>();

        if (_adj.ContainsKey(root))
        {
            seen.Add(root);
            queue.Enqueue(root);
        }

        while (queue.TryDequeue(out var id))
        {
            foreach (var (to, _) in _adj[id])
            {
                if (!seen.Add(to)) continue;
                parents[to] = id;
                queue.Enqueue(to);
            }
        }

        return new TraversalResult(
            seen.ToArray(),
            Nodes.Where(n => Down.Contains(n.Id)).Select(n => n.Id).ToArray(),
            _adj.Keys.Where(id => !seen.Contains(id)).ToArray(),
            parents);
    }

    /// <summary>
    /// Lazy Prim with the custom <see cref="MinHeap{TElement,TPriority}"/>. The
    /// heap always yields the cheapest link leaving the tree built so far;
    /// links whose far end is already in the tree are skipped. When a component
    /// is exhausted the next unvisited vertex starts a new tree, so a
    /// partitioned mesh yields a minimum spanning forest rather than a false
    /// single tree (Sedgewick and Wayne, 2011).
    /// </summary>
    public ForestResult MinimumSpanningForest()
    {
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var chosen = new List<MeshEdge>();
        var heap = new MinHeap<MeshEdge, (double Cost, long Order)>();
        long order = 0;   // insertion counter keeps equal-cost ties deterministic
        int components = 0;

        void Visit(string id)
        {
            visited.Add(id);
            foreach (var (to, cost) in _adj[id])
                if (!visited.Contains(to))
                    heap.Enqueue(new MeshEdge(id, to, cost), (cost, order++));
        }

        foreach (var start in _adj.Keys)
        {
            if (visited.Contains(start)) continue;
            components++;
            Visit(start);

            while (heap.TryDequeue(out var edge, out _))
            {
                if (visited.Contains(edge.To)) continue;   // stale entry: far end joined the tree already
                chosen.Add(edge);
                Visit(edge.To);
            }
        }

        return new ForestResult(chosen, chosen.Sum(e => e.Cost), components, _adj.Count);
    }

    /// <summary>
    /// Dijkstra's algorithm over every active link using the custom heap. It
    /// requires positive costs, which the constructor enforces. Stale heap
    /// entries (a node popped with a larger distance than its best known one)
    /// are skipped instead of being decreased in place (Sedgewick and Wayne,
    /// 2011).
    /// </summary>
    public RouteResult ShortestRoute(string source, string gateway)
    {
        if (!_adj.ContainsKey(source) || !_adj.ContainsKey(gateway))
            return new RouteResult(false, [], null, "Source or gateway is offline or unknown.");

        var distance = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase) { [source] = 0 };
        var parent = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var heap = new MinHeap<string, (double Cost, long Order)>();
        long order = 0;
        heap.Enqueue(source, (0, order++));

        while (heap.TryDequeue(out var id, out var priority))
        {
            if (priority.Cost > distance[id]) continue;   // stale entry
            if (id.Equals(gateway, StringComparison.OrdinalIgnoreCase))
                return BuildPath(source, id, parent, distance[id]);

            foreach (var (to, cost) in _adj[id])
            {
                double candidate = distance[id] + cost;
                if (distance.TryGetValue(to, out var best) && best <= candidate) continue;
                distance[to] = candidate;
                parent[to] = id;
                heap.Enqueue(to, (candidate, order++));
            }
        }

        return new RouteResult(false, [], null, "No active path to this gateway; the node is isolated.");
    }

    /// <summary>
    /// Route restricted to the Prim backbone. A spanning tree has exactly one
    /// path between two vertices, so this shows what the backbone offers
    /// compared with the cheapest individual route.
    /// </summary>
    public RouteResult BackboneRoute(string source, string gateway, ForestResult forest)
    {
        var tree = new MeshGraph(Nodes, forest.Edges, Down);
        var route = tree.ShortestRoute(source, gateway);
        return route.Reachable ? route with { Message = "Unique route on the minimum spanning backbone." } : route;
    }

    /// <summary>
    /// Single points of failure: online vertices whose loss would split their
    /// component into two or more parts (articulation points). Computed with
    /// one iterative depth-first search that records discovery times and
    /// low-points. A non-root vertex u is critical when some DFS child v has
    /// low[v] &gt;= disc[u]; a DFS root is critical when it has two or more
    /// DFS children (Hopcroft and Tarjan, 1973; Sedgewick and Wayne, 2011).
    /// The search is iterative so a 2,000-sensor chain cannot overflow the call
    /// stack.
    /// </summary>
    public IReadOnlyList<string> CriticalRelays()
    {
        var discovery = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var low = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var critical = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int clock = 0;

        foreach (var start in _adj.Keys)
        {
            if (discovery.ContainsKey(start)) continue;

            int rootChildren = 0;
            discovery[start] = low[start] = clock++;
            // Each frame: the vertex, its DFS parent and the next neighbour index to try.
            var stack = new Stack<(string Id, string? Parent, int Next)>();
            stack.Push((start, null, 0));

            while (stack.Count > 0)
            {
                var (id, parent, next) = stack.Pop();
                var neighbours = _adj[id];

                if (next < neighbours.Count)
                {
                    stack.Push((id, parent, next + 1));   // resume this vertex later
                    string to = neighbours[next].To;

                    if (!discovery.ContainsKey(to))
                    {
                        discovery[to] = low[to] = clock++;
                        if (parent is null) rootChildren++;
                        stack.Push((to, id, 0));           // descend into the unvisited neighbour
                    }
                    else
                    {
                        low[id] = Math.Min(low[id], discovery[to]);   // back edge
                    }
                }
                else if (parent is not null)
                {
                    // Finished id: propagate its low-point to the parent and test the cut condition.
                    low[parent] = Math.Min(low[parent], low[id]);
                    if (low[id] >= discovery[parent] && !parent.Equals(start, StringComparison.OrdinalIgnoreCase))
                        critical.Add(parent);
                }
            }

            if (rootChildren >= 2) critical.Add(start);
        }

        return critical.OrderBy(id => id, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static RouteResult BuildPath(string source, string end, Dictionary<string, string> parents, double cost)
    {
        var path = new List<string> { end };
        while (!end.Equals(source, StringComparison.OrdinalIgnoreCase))
        {
            end = parents[end];
            path.Add(end);
        }
        path.Reverse();
        return new RouteResult(true, path, cost, "Minimum simulated energy cost through the active mesh.");
    }
}
