using PROG7312_PART1_ST10443021.Collections;
using PROG7312_PART1_ST10443021.Models;
using PROG7312_PART1_ST10443021.Services;
using Xunit;

namespace PROG7312_PART1_ST10443021.Tests;

/// <summary>
/// Final-PoE verification of the custom heap, Prim, Dijkstra and the
/// single-point-of-failure analysis. Each algorithm is checked against an
/// independent, simpler reference (Kruskal, Floyd-Warshall and vertex removal)
/// on seeded random graphs, so a shared bug cannot hide (Sedgewick and Wayne, 2011).
/// </summary>
public sealed class MeshAlgorithmTests
{
    // ---- helpers ---------------------------------------------------------

    /// <summary>Random connected graph: a random spanning chain plus extra random links.</summary>
    private static (MeshNode[] Nodes, MeshEdge[] Edges) RandomGraph(int seed, int n, int extra)
    {
        var rng = new Random(seed);
        var nodes = Enumerable.Range(0, n).Select(i => new MeshNode($"N{i}", $"Node {i}", "Test", i == 0)).ToArray();
        var edges = new Dictionary<string, MeshEdge>();
        void Add(int a, int b)
        {
            if (a == b) return;
            string key = a < b ? $"{a}|{b}" : $"{b}|{a}";
            edges[key] = new MeshEdge($"N{a}", $"N{b}", Math.Round(1 + rng.NextDouble() * 9, 2));
        }
        for (int i = 1; i < n; i++) Add(i, rng.Next(i));
        for (int i = 0; i < extra; i++) Add(rng.Next(n), rng.Next(n));
        return (nodes, edges.Values.ToArray());
    }

    /// <summary>Kruskal with union-find: independent reference for the MST total.</summary>
    private static double KruskalTotal(IReadOnlyList<MeshNode> nodes, IEnumerable<MeshEdge> edges, out int components)
    {
        var parent = nodes.ToDictionary(n => n.Id, n => n.Id);
        string Find(string x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
        double total = 0;
        components = nodes.Count;
        foreach (var e in edges.OrderBy(e => e.Cost))
        {
            string a = Find(e.From), b = Find(e.To);
            if (a == b) continue;
            parent[a] = b;
            total += e.Cost;
            components--;
        }
        return total;
    }

    /// <summary>Floyd-Warshall: independent reference for shortest-path costs.</summary>
    private static double[,] AllPairs(IReadOnlyList<MeshNode> nodes, IEnumerable<MeshEdge> edges)
    {
        var index = nodes.Select((n, i) => (n.Id, i)).ToDictionary(p => p.Id, p => p.i);
        int n = nodes.Count;
        var d = new double[n, n];
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) d[i, j] = i == j ? 0 : double.PositiveInfinity;
        foreach (var e in edges)
        {
            int a = index[e.From], b = index[e.To];
            d[a, b] = Math.Min(d[a, b], e.Cost);
            d[b, a] = Math.Min(d[b, a], e.Cost);
        }
        for (int k = 0; k < n; k++)
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                    if (d[i, k] + d[k, j] < d[i, j]) d[i, j] = d[i, k] + d[k, j];
        return d;
    }

    private static int CountComponents(IEnumerable<string> vertices, IEnumerable<MeshEdge> edges)
    {
        var ids = vertices.ToHashSet();
        var adj = ids.ToDictionary(v => v, _ => new List<string>());
        foreach (var e in edges)
            if (ids.Contains(e.From) && ids.Contains(e.To)) { adj[e.From].Add(e.To); adj[e.To].Add(e.From); }
        var seen = new HashSet<string>();
        int components = 0;
        foreach (var v in ids)
        {
            if (!seen.Add(v)) continue;
            components++;
            var stack = new Stack<string>(new[] { v });
            while (stack.Count > 0)
                foreach (var next in adj[stack.Pop()]) if (seen.Add(next)) stack.Push(next);
        }
        return components;
    }

    // ---- custom heap -----------------------------------------------------

    [Fact]
    public void MinHeap_DequeuesInSortedOrder_AndKeepsHeapInvariant()
    {
        var rng = new Random(7312);
        var heap = new MinHeap<int, int>();
        var values = Enumerable.Range(0, 5000).Select(_ => rng.Next(1000)).ToList();
        foreach (int v in values) { heap.Enqueue(v, v); Assert.True(heap.IsValidHeap()); }
        Assert.Equal(values.Count, heap.Count);

        var output = new List<int>();
        while (heap.TryDequeue(out int element, out int priority)) { Assert.Equal(element, priority); output.Add(element); }
        Assert.Equal(values.OrderBy(v => v).ToList(), output);
        Assert.Equal(0, heap.Count);
    }

    [Fact]
    public void MinHeap_EmptyPeekAndDequeueReturnFalse_AndPeekDoesNotRemove()
    {
        var heap = new MinHeap<string, (double, long)>();
        Assert.False(heap.TryPeek(out _, out _));
        Assert.False(heap.TryDequeue(out _, out _));
        heap.Enqueue("b", (2, 0)); heap.Enqueue("a", (1, 1)); heap.Enqueue("c", (1, 2));
        Assert.True(heap.TryPeek(out var top, out _)); Assert.Equal("a", top); Assert.Equal(3, heap.Count);
        Assert.True(heap.TryDequeue(out var first, out _)); Assert.Equal("a", first);
        Assert.True(heap.TryDequeue(out var second, out _)); Assert.Equal("c", second);   // tie broken by order counter
        Assert.True(heap.TryDequeue(out var third, out _)); Assert.Equal("b", third);
    }

    [Fact]
    public void MinHeap_InterleavedOperations_MatchSortedReference()
    {
        var rng = new Random(11); var heap = new MinHeap<int, int>(); var reference = new SortedList<int, int>(); int uid = 0;
        for (int i = 0; i < 4000; i++)
        {
            if (rng.Next(3) > 0 || reference.Count == 0)
            {
                int p = rng.Next(500); heap.Enqueue(uid, p); reference.Add(uid * 1000 + p, p); uid++;   // unique reference key
            }
            else
            {
                Assert.True(heap.TryDequeue(out _, out int p));
                int min = reference.Values.Min(); Assert.Equal(min, p);
                reference.RemoveAt(reference.IndexOfValue(min));
            }
            if (i % 200 == 0) Assert.True(heap.IsValidHeap());
        }
    }

    // ---- Prim against Kruskal, Dijkstra against Floyd-Warshall ----------

    [Theory]
    [InlineData(1, 12, 10)] [InlineData(2, 40, 60)] [InlineData(3, 80, 200)] [InlineData(4, 150, 40)]
    public void Prim_TotalCostMatchesKruskal_OnRandomConnectedGraphs(int seed, int n, int extra)
    {
        var (nodes, edges) = RandomGraph(seed, n, extra);
        var forest = new MeshGraph(nodes, edges).MinimumSpanningForest();
        double reference = KruskalTotal(nodes, edges, out int components);
        Assert.Equal(reference, forest.TotalCost, 6);
        Assert.Equal(1, forest.Components); Assert.Equal(components, forest.Components);
        Assert.Equal(n - 1, forest.Edges.Count);
    }

    [Theory]
    [InlineData(5, 10)] [InlineData(6, 30)] [InlineData(7, 60)]
    public void Prim_ForestMatchesKruskal_WhenLinksAreRemovedAndNodesFail(int seed, int n)
    {
        var (nodes, edges) = RandomGraph(seed, n, n);
        var kept = edges.Where((_, i) => i % 4 != 0).ToArray();           // cut some links to create partitions
        var down = new[] { "N3", "N4" };                                   // and fail two sensors
        var graph = new MeshGraph(nodes, kept, down);
        var active = nodes.Where(x => !down.Contains(x.Id)).ToArray();
        var activeEdges = kept.Where(e => !down.Contains(e.From) && !down.Contains(e.To)).ToArray();
        var forest = graph.MinimumSpanningForest();
        Assert.Equal(KruskalTotal(active, activeEdges, out int components), forest.TotalCost, 6);
        Assert.Equal(components, forest.Components);
        Assert.Equal(active.Length - components, forest.Edges.Count);
    }

    [Theory]
    [InlineData(21, 15, 20)] [InlineData(22, 45, 90)] [InlineData(23, 70, 30)]
    public void Dijkstra_CostMatchesFloydWarshall_ForEverySource(int seed, int n, int extra)
    {
        var (nodes, edges) = RandomGraph(seed, n, extra);
        var graph = new MeshGraph(nodes, edges); var reference = AllPairs(nodes, edges);
        for (int s = 0; s < n; s += 3)
        {
            var route = graph.ShortestRoute($"N{s}", "N0");
            Assert.True(route.Reachable);
            Assert.Equal(reference[s, 0], route.Cost!.Value, 6);
            Assert.Equal($"N{s}", route.Path[0]); Assert.Equal("N0", route.Path[^1]);
            double walked = 0;                                             // the returned path must really cost that much
            for (int i = 1; i < route.Path.Count; i++)
                walked += edges.Where(e => (e.From == route.Path[i - 1] && e.To == route.Path[i]) || (e.To == route.Path[i - 1] && e.From == route.Path[i])).Min(e => e.Cost);
            Assert.Equal(route.Cost!.Value, walked, 6);
        }
    }

    // ---- single points of failure (DFS lowpoint) -------------------------

    [Fact]
    public void CriticalRelays_KnownShapes()
    {
        MeshNode[] N(params string[] ids) => ids.Select(i => new MeshNode(i, i, "T", i == "G")).ToArray();
        // Chain G-A-B: A is the only relay for B.
        Assert.Equal(new[] { "A" }, new MeshGraph(N("G", "A", "B"), new[] { new MeshEdge("G", "A", 1), new("A", "B", 1) }).CriticalRelays());
        // Star: the hub is the single point of failure.
        Assert.Equal(new[] { "G" }, new MeshGraph(N("G", "A", "B", "C"), new[] { new MeshEdge("G", "A", 1), new("G", "B", 1), new("G", "C", 1) }).CriticalRelays());
        // Ring: every node has an alternate path, so nothing is critical.
        Assert.Empty(new MeshGraph(N("G", "A", "B", "C"), new[] { new MeshEdge("G", "A", 1), new("A", "B", 1), new("B", "C", 1), new("C", "G", 1) }).CriticalRelays());
        // Two rings joined at one vertex: that vertex is critical (non-root case).
        var bowTie = new[] { new MeshEdge("G", "A", 1), new("A", "B", 1), new("B", "G", 1), new("B", "C", 1), new("C", "D", 1), new("D", "B", 1) };
        Assert.Equal(new[] { "B" }, new MeshGraph(N("G", "A", "B", "C", "D"), bowTie).CriticalRelays());
        Assert.Empty(new MeshGraph(Array.Empty<MeshNode>(), Array.Empty<MeshEdge>()).CriticalRelays());
    }

    [Theory]
    [InlineData(31, 14, 4)] [InlineData(32, 30, 12)] [InlineData(33, 60, 25)] [InlineData(34, 25, 0)]
    public void CriticalRelays_MatchBruteForceVertexRemoval(int seed, int n, int extra)
    {
        var (nodes, edges) = RandomGraph(seed, n, extra);
        var expected = new List<string>();
        int baseline = CountComponents(nodes.Select(x => x.Id), edges);
        foreach (var node in nodes)
        {
            var remaining = nodes.Select(x => x.Id).Where(id => id != node.Id);
            if (CountComponents(remaining, edges) > baseline) expected.Add(node.Id);   // removal splits its component
        }
        Assert.Equal(expected.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(), new MeshGraph(nodes, edges).CriticalRelays());
    }

    [Fact]
    public void CriticalRelays_LongChainDoesNotOverflowTheStack()
    {
        var nodes = Enumerable.Range(0, 50_000).Select(i => new MeshNode($"N{i}", "n", "T", i == 0)).ToArray();
        var edges = Enumerable.Range(1, 49_999).Select(i => new MeshEdge($"N{i - 1}", $"N{i}", 1)).ToArray();
        Assert.Equal(49_998, new MeshGraph(nodes, edges).CriticalRelays().Count);   // every interior vertex is critical
    }

    // ---- service integration --------------------------------------------

    [Fact]
    public void Service_SnapshotListsCriticalRelay_ForSensorLinkedThroughOneNeighbour()
    {
        var registry = new DeviceRegistryService(); var service = new MeshService(registry, new());
        service.Seed(new(10, 5));
        Assert.Empty(service.Snapshot().CriticalRelays);                           // ring plus chords: no single point of failure
        registry.EnsureDevice("LEAF", "Farm", SensorCategory.Environmental);
        service.SetLink(new("LEAF", "02:00:00:00:00:03", 2));
        Assert.Equal(new[] { "02:00:00:00:00:03" }, service.Snapshot("LEAF").CriticalRelays);
        service.SetOnline("02:00:00:00:00:03", false);
        var cut = service.Snapshot("LEAF");
        Assert.False(cut.Route!.Reachable); Assert.Contains("LEAF", cut.Traversal.Unreachable);
    }

    [Fact]
    public void Service_GatewayFailure_DoesNotCreateAPhantomSensorInTheDeviceList()
    {
        var registry = new DeviceRegistryService(); var service = new MeshService(registry, new());
        service.Seed(new(6, 2));
        int before = registry.DeviceCount;
        service.SetOnline(MeshService.GatewayId, false);
        Assert.Equal(before, registry.DeviceCount); Assert.Null(registry.TryGet(MeshService.GatewayId));
        var down = service.Snapshot();
        Assert.Contains(MeshService.GatewayId, down.Traversal.Down); Assert.Empty(down.Traversal.Connected);
        service.SetOnline(MeshService.GatewayId, true);
        Assert.DoesNotContain(MeshService.GatewayId, service.Snapshot().Traversal.Down);
        Assert.Equal(7, service.Snapshot().Traversal.Connected.Count);
    }
}
