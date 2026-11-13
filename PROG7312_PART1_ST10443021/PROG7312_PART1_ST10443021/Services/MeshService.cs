using System.Diagnostics;
using System.Globalization;
using PROG7312_PART1_ST10443021.Models;

namespace PROG7312_PART1_ST10443021.Services;

public sealed record MeshSeedRequest(int Nodes = 100, int ReadingsPerNode = 250);
public sealed record MeshLinkRequest(string From, string To, double Cost);
public sealed record MeshStatusRequest(bool Online);
public sealed record MeshDashboard(IReadOnlyList<MeshNode> Nodes, IReadOnlyList<MeshEdge> Edges,
    string Gateway, TraversalResult Traversal, ForestResult Forest, string? Selected,
    RouteResult? Route, RouteResult? BackboneRoute, int HistoryEntries, long Version, double ElapsedMs,
    IReadOnlyList<string> CriticalRelays);

/// <summary>
/// Owns the mesh topology and serialises every edit behind one private lock.
/// Each snapshot captures the registry's outage flags first and then runs the
/// graph algorithms on that immutable copy, so a request that changes the live
/// registry halfway through cannot give a half-updated answer. The same MAC
/// identities flow through all three pillars: a sensor registered on the
/// Ingestion page appears here as an isolated vertex until an operator
/// supplies its physical links. No MST is cached, so failures take effect on
/// the next snapshot.
///
/// ESP-WIFI-MESH motivates the self-healing behaviour, but this is an
/// algorithm simulation, not firmware (Espressif Systems, n.d.a). Zigbee and
/// Thread use different stacks (Silicon Labs, n.d.; OpenThread, n.d.).
/// </summary>
public sealed class MeshService(DeviceRegistryService registry, TelemetryHistoryService history)
{
    public const string GatewayId = "02:00:00:00:00:00";

    private readonly object _sync = new();
    private readonly Dictionary<string, MeshNode> _nodes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, MeshEdge> _edges = new(StringComparer.OrdinalIgnoreCase);
    private long _version;

    // Canonical key so that A-B and B-A can never be stored as two separate links.
    private static string EdgeKey(string a, string b) =>
        string.Compare(a, b, StringComparison.OrdinalIgnoreCase) < 0 ? a + "|" + b : b + "|" + a;

    private static bool IsGateway(string id) => id.Equals(GatewayId, StringComparison.OrdinalIgnoreCase);

    /// <summary>Merges the gateway and every Part 1/Part 2 registered device into the vertex set. Caller holds the lock.</summary>
    private void Synchronise()
    {
        if (_nodes.TryAdd(GatewayId, new MeshNode(GatewayId, "Pretoria central gateway", "Gateway", true))) _version++;
        foreach (var device in registry.All())
            if (_nodes.TryAdd(device.MacAddress, new MeshNode(device.MacAddress, device.DeploymentLocation, "Registered")))
                _version++;
    }

    /// <summary>
    /// Additive simulation seed: creates sensors, a ring-plus-chord mesh and
    /// back-filled history. Back-fill bypasses the live queues on purpose so
    /// fixtures do not raise thousands of alerts or pose as current heartbeats.
    /// </summary>
    public object Seed(MeshSeedRequest req)
    {
        if (req.Nodes < 4 || req.Nodes > 2000 || req.ReadingsPerNode < 1 || req.ReadingsPerNode > 2000 ||
            (long)req.Nodes * req.ReadingsPerNode > 400_000)
            throw new ArgumentException("Use 4-2000 sensors, 1-2000 readings each, and at most 400,000 seed readings.");

        var watch = Stopwatch.StartNew();
        lock (_sync)
        {
            Synchronise();
            var ids = Enumerable.Range(1, req.Nodes)
                .Select(i => $"02:00:00:{(i >> 16) & 255:X2}:{(i >> 8) & 255:X2}:{i & 255:X2}")
                .ToArray();
            var end = DateTimeOffset.UtcNow;

            for (int i = 0; i < ids.Length; i++)
            {
                // Three device families rotate so every sensor type in the brief is represented.
                int family = i % 3;
                string zone = family == 0 ? "Hydroponics" : family == 1 ? "Micro-grid" : "Utilities";
                string metric = family == 0 ? "SoilMoisture" : family == 1 ? "ActiveDrawWatts" : "ValveState";
                string unit = family == 0 ? "%" : family == 1 ? "W" : "bool";
                var category = family == 0 ? SensorCategory.Environmental
                             : family == 1 ? SensorCategory.PowerConsumption
                             : SensorCategory.Actuator;

                var id = ids[i];
                _nodes[id] = new MeshNode(id, $"{zone} ESP32 {i + 1:0000}", zone);
                registry.EnsureDevice(id, _nodes[id].Label, category);
                registry.ReportReconnect(id);

                for (int j = 0; j < req.ReadingsPerNode; j++)
                {
                    double? value = family == 2 ? null
                                  : family == 0 ? 40 + (i + j) % 35
                                  : 900 + (i * 13 + j * 7) % 1500;
                    string display = value?.ToString(CultureInfo.InvariantCulture) ?? (j % 2 == 0 ? "ON" : "OFF");
                    history.Add(id, metric, display, value, unit, end.AddMinutes(j - req.ReadingsPerNode));
                }
            }

            void Link(string a, string b, double cost) => _edges[EdgeKey(a, b)] = new MeshEdge(a, b, cost);

            // A ring plus two-hop chords gives every sensor alternate relays, unlike a star.
            for (int i = 0; i < ids.Length; i++)
            {
                Link(ids[i], ids[(i + 1) % ids.Length], 1 + i % 7 * 0.1);
                Link(ids[i], ids[(i + 2) % ids.Length], 2.4 + i % 5 * 0.1);
            }
            Link(GatewayId, ids[0], 1);
            Link(GatewayId, ids[ids.Length / 2], 2);
            Link(GatewayId, ids[^1], 4);
            _version++;

            return new
            {
                SensorsSeeded = req.Nodes,
                ReadingsAdded = req.Nodes * req.ReadingsPerNode,
                HistoryEntries = history.Count,
                ElapsedMs = watch.Elapsed.TotalMilliseconds,
                Note = "Additive seed; existing sensors, links and history are preserved. Restart the API for a clean demonstration."
            };
        }
    }

    /// <summary>Builds one consistent view: BFS, Prim forest, both routes and the single points of failure.</summary>
    public MeshDashboard Snapshot(string? source = null, string? gateway = null)
    {
        var watch = Stopwatch.StartNew();
        MeshGraph graph;
        long version;
        lock (_sync)
        {
            Synchronise();
            graph = new MeshGraph(_nodes.Values, _edges.Values, registry.DisconnectedMacs());
            version = _version;
        }

        gateway = string.IsNullOrWhiteSpace(gateway) ? GatewayId : gateway;
        if (!graph.Nodes.Any(n => n.Id.Equals(gateway, StringComparison.OrdinalIgnoreCase)))
            throw new KeyNotFoundException("Gateway or traversal root not found.");
        if (!string.IsNullOrWhiteSpace(source) &&
            !graph.Nodes.Any(n => n.Id.Equals(source, StringComparison.OrdinalIgnoreCase)))
            throw new KeyNotFoundException("Source node not found.");

        var forest = graph.MinimumSpanningForest();
        bool hasSource = !string.IsNullOrWhiteSpace(source);
        return new MeshDashboard(
            graph.Nodes, graph.Edges, gateway, graph.Traverse(gateway), forest, hasSource ? source : null,
            hasSource ? graph.ShortestRoute(source!, gateway) : null,
            hasSource ? graph.BackboneRoute(source!, gateway, forest) : null,
            history.Count, version, watch.Elapsed.TotalMilliseconds, graph.CriticalRelays());
    }

    /// <summary>
    /// Fails or restores a node through the Part 2 registry so both pages agree.
    /// The gateway is infrastructure, not a sensor, so it is flagged without
    /// being added to the Part 2 device list.
    /// </summary>
    public void SetOnline(string id, bool online)
    {
        lock (_sync)
        {
            Synchronise();
            if (!_nodes.TryGetValue(id, out var node)) throw new KeyNotFoundException("Node not found.");
            if (!IsGateway(node.Id)) registry.EnsureDevice(node.Id, node.Label, SensorCategory.Environmental);
            if (online) registry.ReportReconnect(node.Id); else registry.ReportDisconnect(node.Id);
            _version++;
        }
    }

    public void SetLink(MeshLinkRequest link)
    {
        lock (_sync)
        {
            Synchronise();
            if (!_nodes.ContainsKey(link.From) || !_nodes.ContainsKey(link.To))
                throw new KeyNotFoundException("Both endpoints must exist.");
            if (link.From.Equals(link.To, StringComparison.OrdinalIgnoreCase) ||
                !double.IsFinite(link.Cost) || link.Cost <= 0 || link.Cost > 1_000_000)
                throw new ArgumentException("Use distinct endpoints and a finite cost in (0, 1000000].");

            _edges[EdgeKey(link.From, link.To)] = new MeshEdge(link.From, link.To, link.Cost);
            _version++;
        }
    }

    public bool RemoveLink(string from, string to)
    {
        lock (_sync)
        {
            bool removed = _edges.Remove(EdgeKey(from, to));
            if (removed) _version++;
            return removed;
        }
    }
}
