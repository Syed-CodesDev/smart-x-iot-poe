# Implementation report

## 1. Purpose and assessment scope

Smart-X monitors a simulated South African deployment containing soil-moisture probes, utility valve states and micro-grid power sensors. For the final PoE I extended my existing typed ingestion and command application with a network-operations module. It answers three operational questions: which sensors can reach a gateway, how a packet can reach that gateway after a failure, and which readings a selected sensor produced during a particular interval. I built it on the .NET 10 Minimal API and React client I already had, so the three modules work together as one application.


## 2. IoT research and interpretation of the brief's diagrams

Al-Fuqaha et al. (2015) describe Internet of Things systems in terms of identification, sensing, communication, computation and service layers, and identify reliability, scalability, interoperability and management as persistent challenges. In Smart-X I addressed each of these in a way I could measure: typed telemetry validation supports interoperability between mixed sensors; bounded queues and bounded history retention address scalability; failure-aware routing addresses reliability; and the shared device registry addresses management. In this final module I concentrated on reliability and energy-aware routing.

The first diagram in the brief contrasts a star, where each sensor depends on one direct gateway connection, with a mesh containing neighbour-to-neighbour alternatives. In my model an ESP32-class sensor is a vertex and a possible two-way wireless hop is an edge. I seeded a ring with two-hop chords so every sensor has alternate relay choices, and the central gateway has three candidate links, which makes the topology different from a star. The MAC identifiers use a locally administered prefix and stay the same between runs.

The second diagram explains self-healing by showing the surrounding nodes reconnecting after a relay fails. I implemented the matching graph operation: the registry flags the failed identifier, the next active adjacency snapshot excludes that vertex and its incident links, and Prim, BFS and Dijkstra recompute from the surviving candidates. This only heals the mesh when the wireless candidates already offer an alternate path. If there is none, the interface reports the node as isolated. If the central gateway itself fails, no sensor can take its place, so the dashboard shows the failure.

Espressif describes ESP-WIFI-MESH as a self-organising, self-healing WLAN in which devices relay traffic through neighbours. Its actual parent-child associations form a tree with a root connected to the external network. Real parent selection considers layers, child counts and signal thresholds. I represent candidate connectivity with a general graph and derive a backbone with Prim to demonstrate the idea; ESP-WIFI-MESH firmware selects its parents differently. ESP-WIFI-MESH is documented by Espressif Systems (n.d.a). ESP-NOW (Espressif Systems, n.d.b), Zigbee and Thread are the further low-power protocols named in the brief; Al-Fuqaha et al. (2015) survey how such link technologies and application protocols such as MQTT fit into the wider IoT stack. My simulation works over HTTP and does not include a radio stack.

In my model the wireless edge cost is the relative energy per packet. A real deployment would set link cost from transmit power, retransmissions, packet delivery ratio, payload size and battery constraints. Distance in the SVG is only layout, and my edge costs are simulation inputs, not physical energy measurements.

## 3. Integrated architecture and packet flow

The React client calls the same API for all three pillars. Dependency injection supplies singleton registries, queues, the history service and the topology service. The hosted consumer drains normal telemetry. JSON enums retain their string converter so existing forms and the external simulator remain compatible. In Part 3 I added an optional TimestampUtc property to the ingest record, so existing Part 2 constructors and JSON callers still work without it.

A telemetry request first supplies a MAC, metric and exactly one finite typed value. Its event timestamp is captured before queueing. Normal readings enter the bounded FIFO; accepted readings also enter the Part 1 recent buffer. The consumer classifies a dequeued packet, writes one archive entry and updates the live registry. A critical reading follows the immediate path and writes history without waiting for FIFO processing. Rejected requests and queue-overflow rejections do not write the recent buffer or archive. Historical seed backfill directly populates the archive so past samples do not generate false live critical alerts.

The graph and registry share identifiers and outage state. Newly registered devices are merged into the graph as isolated nodes until links are supplied. A topology failure uses the registry's disconnect operation, so the Part 2 device list changes as well. A reconnect or fresh processed telemetry reading removes the flag. The topology response captures the graph and health state before executing algorithms, and algorithms use that consistent snapshot even if another request changes the live registry afterwards.

## 4. Custom AVL historical archive

### 4.1 Why a balanced search tree

A list containing every sensor's readings would require a broad scan for each historical request. A plain binary search tree is also a poor fit for monotonically arriving telemetry: timestamp insertion can produce a linear chain. The custom AvlTree<TKey,TValue> stores heights and rotates after every insertion and deletion. The invariant is a difference of at most one between child-subtree heights, giving logarithmic search and update height (Adelson-Velsky and Landis, 1962; NIST, n.d.).

TelemetryHistoryService first uses an expected constant-time dictionary lookup to choose the selected MAC's tree. It then uses a composite key of UTC ticks and a globally increasing sequence. UTC makes offsets comparable; sequence preserves every reading when many devices or batched samples share a timestamp. Different sensors have separate indexes, so a farm moisture query does not traverse the utility fleet's records.

```csharp
var key = new HistoryKey(at.UtcTicks, ++_sequence);
tree.Insert(key, new(_sequence, mac, metric, display,
    value, unit, at.ToUniversalTime()));
```

### 4.2 Range pruning and pagination

The range walker compares the lower and upper bounds at each node. It enters the left subtree only when there can be smaller relevant keys, emits the current value only within both bounds, and enters the right subtree only when larger relevant keys remain possible. It stops after the requested matches plus one look-ahead row. It is a real tree query, not LINQ filtering over an unordered list.

```csharp
int lo = from.CompareTo(n.Key), hi = to.CompareTo(n.Key);
if (lo < 0) Walk(n.Left);
if (rows.Count >= limit) return;
if (lo <= 0 && hi >= 0 &&
    (predicate is null || predicate(n.Value))) rows.Add(n.Value);
if (hi > 0) Walk(n.Right);
```

Without an additional metric filter, a range query costs O(log n + k) for the k matching entries visited. A metric filter is applied as a predicate while walking the range, so it can inspect more entries in the time interval than it returns. This is a limitation of my design, because I did not index by metric.

The API returns 1-1,000 entries per page. A next-page cursor contains the last UTC tick and sequence; the next query excludes that exact row but retains later equal-timestamp samples. The tick field is serialised as a string because .NET ticks exceed JavaScript's exact integer range. An end-to-end test sends 205 equal-timestamp readings and confirms all are returned once across three pages.

### 4.3 Retention, locking and bounds

A global arrival queue caps the archive at 500,000 records. Once exceeded, the oldest arrival is removed from its sensor's AVL index, rebalancing the deletion path. Arrival retention is distinct from event-time retention: a late historical packet may have an old event time but a recent arrival. Empty per-sensor indexes are removed. All archive mutations and queries use one private lock, and readers receive materialised records rather than mutable tree nodes.

I kept the archive in memory because this assessment is about the data structures. Stopping the API clears history and network edits. Persistent time-series storage and crash recovery would be the next step for production use (see the technology recommendations).

## 5. Weighted graph and BFS

MeshGraph stores an undirected adjacency list. Each candidate link is represented in both endpoint neighbour lists, while the HTTP snapshot retains one canonical edge. MeshService normalises edge keys case-insensitively to prevent A-B and B-A duplicates. Links must connect existing, distinct identifiers and have finite positive cost. Registered-but-unlinked devices remain visible as isolated vertices.

BFS begins from the selected gateway or traversal root, marks each discovered vertex once and queues its active neighbours. It returns connected identifiers, parent hops towards that root, known down identifiers and active but unreachable identifiers. O(V+E) traversal is suitable for discovering a component without repeatedly visiting cycles. The diagram's 'where to hop' requirement is answered both by the BFS parent table and by a complete weighted source-to-gateway route (Sedgewick and Wayne, 2011).

An unreachable online sensor differs from an offline sensor: it may still be powered but separated from this root by failed relays or missing links. The dashboard uses separate counts and labels. Selecting another root explores another component without changing the wireless topology.

### 5.1 Depth-first single points of failure

BFS answers which devices are reachable now. A second question is which online relay a future failure would hurt most. `MeshGraph.CriticalRelays()` runs one depth-first search that records each vertex's discovery time and its low-point, the earliest discovery time reachable through the vertex's subtree and at most one back edge. A non-root vertex u is an articulation point when a DFS child v has low[v] >= disc[u]; a DFS root is one when it has two or more DFS children. The result is a list of online nodes whose loss splits their component, computed in O(V + E) (Hopcroft and Tarjan, 1973; Sedgewick and Wayne, 2011).

The search is iterative with an explicit stack, so a 50,000-vertex chain, far beyond the 2,000-sensor seed, cannot overflow the call stack. The dashboard lists the relays, marks them with a dashed outline and lets the operator select one. A ring-plus-chord seed has none; linking a new sensor through a single neighbour makes that neighbour critical, which tells the operator where to add a second link. The gateway is a vertex like any other, so it is listed, and tagged "gateway" in the dashboard, when a sensor depends on it as its only link. This is expected: linking that sensor to a second neighbour removes the entry. This turns the diagram's self-healing idea into a planning aid: healing needs a surviving alternative, and this analysis shows where one is missing.

## 6. Custom heap and Prim minimum spanning forest

### 6.1 The hand-written binary min-heap

The brief lists Heaps explicitly, so I wrote the priority structure behind both graph algorithms myself in `Collections/MinHeap.cs` instead of using a framework class. It is a complete binary tree stored in an array: the parent of index i is (i - 1) / 2 and its children are 2i + 1 and 2i + 2. Enqueue appends at the end and sifts the entry up; dequeue moves the last leaf to the root and sifts it down towards the smaller child, so both cost O(log n) and peeking is O(1) (Sedgewick and Wayne, 2011; Cormen et al., 2022). I added an `IsValidHeap()` audit so the tests can check the heap invariant after every operation.

I benchmarked it against the framework `PriorityQueue` on the same random workload (Microsoft, 2026h). At 10,000 and 100,000 entries my heap was marginally faster (5.8 ms against 6.1 ms and 59.6 ms against 62.5 ms) and at 500,000 entries slightly slower (380.7 ms against 359.2 ms), with identical dequeue results in all three runs. The two perform about the same, so writing the heap by hand cost me nothing noticeable in speed. The timings include JIT and host effects.

### 6.2 Prim's algorithm

Prim starts with an active vertex, pushes outward candidate edges into the min-heap and selects the least-cost edge reaching an unvisited vertex. Each selected edge extends the tree; obsolete heap entries whose destination is already visited are discarded. Equal edge costs use a sequence tie-breaker for stable processing. After a component is exhausted, the algorithm starts another active vertex. The result is a minimum spanning forest, since a partitioned network has no single spanning tree (Prim, 1957; Sedgewick and Wayne, 2011).

```csharp
while (heap.TryDequeue(out var edge, out _))
{
    if (seen.Contains(edge.To)) continue;
    chosen.Add(edge);
    Visit(edge.To);
}
```

Lazy Prim can retain O(E) frontier entries and costs O(V + E log E), with the vertex term accounting for isolated nodes. A connected graph with V active nodes produces V-1 backbone edges; a forest with C components produces V-C. Tests check known costs, edge counts, outage exclusion and empty/partitioned cases. I also compare Prim's total cost with an independent Kruskal implementation (union-find; Kruskal, 1956) on seeded random connected graphs, and on graphs with links removed and sensors failed, so a mistake shared with the production code cannot go unnoticed (Sedgewick and Wayne, 2011).

## 7. Individual routes and self-healing

The minimum spanning forest minimises the total cost of the selected backbone, not the path cost for each sensor. For G-A=2, A-B=2 and G-B=3, Prim chooses the two edges of cost 2 (total 4), while the cheapest B-to-G packet route is the direct edge costing 3. I wrote a regression test for this distinction.

Dijkstra uses positive edge costs and the same custom heap to find the least-cost active route. It relaxes neighbour distances, records predecessor identifiers and skips stale heap entries (Dijkstra, 1959; Sedgewick and Wayne, 2011). Tests compare its cost for every sampled source with a Floyd-Warshall all-pairs reference (Floyd, 1962) and re-walk the returned path to confirm it really costs that much (Cormen et al., 2022). The API returns the ordered hop list and its cost. A separate route follows the selected minimum spanning backbone, so the two objectives can be compared. Failing a relay excludes it before either algorithm runs; restoring it reinstates eligible candidates. Routing is therefore recomputed from current state, with no invalid cached path left behind.

## 8. Frontend integration and usability

I activated the previously locked third navigation option in both the server menu and the client fallback. TopologyPage uses the existing API wrapper and abortable polling hook. A three-second topology refresh stops when the page unmounts or the browser tab is hidden; the shared health probe continues to report connection state. Historical queries are explicit operations with cancellation when their submitted query changes. Disabled action buttons and visible success/error feedback support long-running seed actions (Meta Platforms, 2026b).

The SVG shows candidate links, backbone edges, selected packet route, failed nodes, isolated nodes and single points of failure. A MAC datalist supports exact identifiers; the tracker applies a selection only when the typed text matches a known identifier, so half-typed text never triggers an API error, and keyboard selection works on plotted nodes. The graph drawing is capped at 180 vertices, while backend algorithms and exact-MAC selection still use the full network. I capped the drawing because 2,000 labelled nodes are unreadable; the algorithms still run on the whole network. A responsive grid stacks on narrow screens, and historical tables scroll within their cards.

## 9. Validation and measured scaling

My suite contains 60 test cases (55 inherited plus five feedback regression cases) across Part 2 tests and the AVL, heap, graph and pipeline-history checks. It includes all four AVL rotation cases, sorted insertion of 100,000 keys, random insertion/deletion against a sorted reference, 500,002 history arrivals with retention, duplicate timestamp paging, UTC-equivalent bounds, known MST costs, alternate relay routes, gateway failure, isolated vertices, live MAC integration and rejection paths, heap ordering against a sorted reference, Prim against Kruskal, Dijkstra against Floyd-Warshall and critical relays against brute-force vertex removal.

The reproducible benchmark returned ten records while visiting 17 nodes at 1,000 entries, 21 at 10,000 and 24 at 100,000. Heights were 10, 14 and 17 respectively. These counters demonstrate pruning and balanced growth without relying on fragile timing assertions. Graph benchmarks cover 100, 1,000 and 2,000 sensors, with 2,001 vertices and 4,003 candidate links in the clean largest fixture. Exact elapsed times and host/runtime information appear in `docs/evidence/benchmarks.json`; start-up and JIT effects mean the timings do not rise strictly with size and should not be read as production figures.

The HTTP smoke checks exercise the complete gateway rather than only calling methods, and I also run the client lint and production build. `VALIDATION.md` lists which checks I have run and which ones (Docker Compose and the GitHub Actions workflow) I still need to confirm.

## 10. Evidence navigation

The source implementations are in Collections/AvlTree.cs, Collections/MinHeap.cs and Services/TelemetryHistoryService.cs, MeshGraph.cs, MeshService.cs and MeshEndpoints.cs. The README contains exact paths, compilation steps, API examples, configuration, operational instructions and troubleshooting. My project completion report, technology recommendations, feedback updates and rubric mapping accompany this report. The complete reference list is at the end of the combined PDF and in the root REFERENCES.md.