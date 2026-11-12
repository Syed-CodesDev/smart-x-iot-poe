# Project completion report

## 1. Completion of the complete Smart-X application

In Part 1 I built a typed ingestion foundation: generic telemetry packets for float/int/bool readings, recent ring buffers, sensor registration, encrypted deployment attachments, raw multi-phase batch handling, recursive deployment checks and operator-overloaded inverter-load calculations. Its dashboard is themed around a micro-grid and hydroponic farm.

In Part 2 I added the processing layer: bounded FIFO ingestion, a background consumer, immediate critical handling with prioritised alerts, dictionary-backed device state, sorted live timelines, duplicate-safe disconnect tracking, stack-based command undo and action recommendations. All of these sit on the same packet path rather than in separate demonstration endpoints.

In the final PoE I built the third layer. A selected sensor can now be traced through wireless candidate links to the gateway, failures affect which paths are usable, and a dedicated AVL archive answers timestamp-range queries. All three pages are reachable from the same application shell and share MAC identities, API connectivity status and registry state. I judged the project complete by what it does when run and by the tests that check it.

## 2. Challenge: efficient history without breaking the existing timeline

My Part 2 sorted timeline works for a small dashboard feed but is capped at 5,000 entries and filters by enumeration. Reusing it for the final historical feature would not show pruned range search over a large sensor history, and replacing it would risk breaking command events and the recommendation windows.

I added a dedicated archive alongside the original timeline and write telemetry into it through the common processing path. That kept the existing consumers working and gave me the balanced tree the task asks for. The archive indexes each sensor independently and orders entries by timestamp and sequence. My tests compare AVL ordering with a sorted reference and assert the number of visited nodes for a narrow interval, which shows the feature really uses the tree.

This taught me that one collection does not have to serve every workload: a ring buffer suits a hot window, a sorted dashboard feed suits recent events, and a per-sensor balanced index suits targeted historical queries. I documented the retention policy and purpose of each so they do not look like duplicates.

## 3. Challenge: preserving time and identity across queue boundaries

A queued sample can be processed long after it arrives, and gateways may upload many readings with identical timestamps. Using processing time would rewrite the event's meaning, and using the timestamp alone as a key would overwrite duplicates. I therefore made the ingest DTO accept an optional event timestamp and capture one when it is omitted. A sequence component keeps the ordering unique without changing the original UTC time.

A second problem came from JavaScript: a .NET tick count is larger than the exact integer range of a JavaScript number, so a numeric tick cursor can be silently rounded and records skipped or repeated. The API now returns the next tick as a string and accepts it as a long query parameter. My 205-equal-timestamp HTTP test checks pagination across the actual JSON boundary, not only the C# tree method.

This showed me why the boundary between languages needs its own tests: a correct algorithm can still give wrong results if a transport type loses precision. Optional DTO fields keep earlier clients working, and validation at the boundary stops missing values from silently becoming zero or false.

## 4. Challenge: modelling mesh failure without inventing connectivity

A line on the screen does not prove a usable wireless connection, so my graph distinguishes configured candidate edges from active edges and takes health from the existing registry. Failed nodes stay visible for diagnosis but are left out of the adjacency lists used by BFS, Prim and Dijkstra. Restoring a node makes its links eligible again.

I test this with a graph that has a primary relay, a backup relay and a higher-cost direct link. The least-cost route changes after the primary relay fails and returns when it recovers. A separate partition test checks that an isolated sensor stays unreachable, and another test fails the gateway and confirms that no sensor is reported as delivering to it. These tests turn the brief's self-healing analogy into something I can check.

What I learned is that self-healing only works if connectivity survives: recomputing a route cannot repair a physical cut. A real system would also need neighbour discovery, link measurements, acknowledgements and device firmware, which my HTTP simulation does not include.

## 5. Challenge: selecting the correct optimisation objective

The assignment links minimum spanning trees to power-efficient routing. It would be easy to report every MST path as a shortest packet path, but these are different problems, so my system computes both: Prim minimises the total backbone edge cost and Dijkstra minimises the summed hop cost of the selected packet.

I use a small counterexample and a test checks it directly. Showing both costs in the dashboard makes the difference between the two objectives visible. The costs are relative simulated values, not measurements of actual battery drain, congestion or retransmission overhead (Sedgewick and Wayne, 2011).

## 6. Challenge: scaling the interface independently from the algorithms

Drawing thousands of SVG nodes with every label and link would be hard to read and could be slow even though the backend algorithms stay efficient. My client therefore limits the drawing to 180 vertices, includes the selected route's vertices where possible, and keeps a full MAC selector and an ordered route list. Exact-MAC routing, forest construction and history queries still run on the whole backend dataset.

This lets me demonstrate the 2,000-sensor workload, but the trade-off is that the drawing cannot show all 2,000 nodes at once and a very long route can exceed the cap. A canvas or WebGL viewer with clustering would fix that without changing the graph API.

The client uses the polling pattern from Part 2 with AbortController cleanup, no overlapping poll calls and an offline banner. History is requested explicitly and out-of-date responses are discarded, so switching sensor or interval never leaves a delayed old result showing as the new selection. This tied asynchronous programming to a concrete dashboard problem (Meta Platforms, 2026b).

## 7. Challenge: controlled memory and concurrent access

A balanced tree keeps search height low but does not stop memory growth, so I bound the archive at 500,000 arrivals, evict the oldest arrival through an arrival queue and rebalance on deletion. I also limit seed size and history page size. The retention test goes past the cap and confirms that old records are gone while newer ones remain.

The singleton services receive concurrent HTTP and consumer calls, so archive access uses a private lock and graph edits use a separate one, with the algorithms working on a snapshot. Locks are taken graph-to-registry during synchronisation and registry operations never call back into the graph, which avoids cyclic lock dependencies. A large seed can still delay queries on the archive lock; a production system could partition the state or use a database and worker queue.

The broader lesson for me is that asymptotic complexity, bounded resources and concurrency are separate concerns: an O(log n) insert can still exhaust RAM over time, and a correct in-memory collection can still fail if it is enumerated while being changed. My tests and design address each one.

## 8. Challenge: proving the graph algorithms correct, not merely plausible

My first graph tests used small hand-drawn graphs. They covered the known cases but could not rule out a mistake that only shows on larger or oddly shaped meshes, such as a stale heap entry being accepted after its node had joined the tree. I therefore added an independent reference for each algorithm and ran both on seeded random graphs: Kruskal with union-find for the minimum spanning forest total, Floyd-Warshall for every sampled shortest path, and brute-force vertex removal for the single points of failure. The references are simpler and share no code with the production algorithms, so agreement is strong evidence that the algorithms are correct (Sedgewick and Wayne, 2011; Cormen et al., 2022).

In the same pass I replaced the framework priority queue with my own binary min-heap, since the brief names Heaps as a topic. The sift-up and sift-down loops are short but easy to get subtly wrong, so the heap has an invariant audit that the tests call after every enqueue. Benchmarking it against the framework class showed about the same speed, not a speed-up.

## 9. Challenge: bugs where the pillars meet

Reviewing the interaction between the topology page and the Part 2 device list, I found that failing the gateway registered it as a sensor, because the failure path called the registry's device-creation method for every node. The gateway then appeared in the Command Stream device list as an environmental sensor, which is wrong because it is infrastructure. My fix flags the gateway as down without creating a device, and a regression test and an HTTP check assert that the device count is unchanged. A second bug was on the client: typing a MAC character by character sent half-typed identifiers to the API, which answered 404 and flashed an error on every keystroke. The tracker now keeps the typed text separately and applies a selection only when it matches a known node.

The lesson is that integration between pillars creates bugs that neither pillar's own tests find. Each pillar worked on its own; the defects appeared where shared state and shared identities met.

## 10. Verification, debugging and reproducibility

I verified the project from the bottom up: deterministic algorithms first, then pipeline integration, then real HTTP behaviour. The AVL tests cover rotation shapes and compare random mutations with an independent sorted model. The graph tests assert known MST totals and path sequences, not only non-empty output. The pipeline tests confirm that critical packets are archived immediately and normal packets only after processing.

My HTTP script starts from a clean state, seeds a mesh, fails a relay, registers and links a new sensor, submits duplicate-time readings through the FIFO, pages through history, checks invalid input and exercises command undo. The benchmark JSON records counters, timings, runtime and workload shape, and the checked-in TRX file lets anyone inspect the individual test cases. The build and lint checks catch errors at the C#/React boundary.

In the feedback revision I restored and built the .NET solution and ran all 60 test cases through xUnit with serial MSBuild execution. The client lint and build and the HTTP checks also passed. `docs/VALIDATION.md` lists each check. Docker Compose and the GitHub Actions workflow are set up in the repository and are listed there as separate checks.

## 11. Key learnings and next steps

Throughout the Smart-X IoT Mesh Ecosystem project, I learned how to combine data structures, backend processing and frontend development into one functioning application. Parts 1 and 2 taught me to use generic types so that a single telemetry packet can carry float soil-moisture values, integer power readings and boolean valve states without losing type safety (Microsoft, 2026a). A bounded FIFO queue separates ingestion from processing and applies back-pressure when it is full (Microsoft, 2026k), a priority queue allows urgent alerts to overtake routine readings (Microsoft, 2026h), and a stack with per-device snapshots makes Undo reliable because each device returns to its exact previous state (Microsoft, 2026g).

In Part 3, I learned why a self-balancing AVL tree suits historical range queries. In the 100,000-reading benchmark the tree has height 17, and a query returning ten readings visits only 24 nodes instead of scanning every stored reading (Adelson-Velsky and Landis, 1962). Modelling the mesh as a graph showed me how breadth-first search identifies connected and unreachable devices (Cormen et al., 2022) and how routing adapts when a simulated node fails, because the failed vertex and its links are excluded before the next calculation. Implementing Prim's algorithm and Dijkstra's algorithm helped me understand the difference between minimising the total network backbone cost and finding the cheapest route for an individual packet (Prim, 1957; Dijkstra, 1959). In the three-node counterexample used in the tests, the spanning tree chooses two edges costing 2 each, whereas the cheapest packet route from B to the gateway is the direct edge costing 3.

Integrating the .NET backend with the React dashboard strengthened my understanding of APIs, asynchronous requests, input validation and consistent state across different screens (Microsoft, 2026o; MDN Web Docs, 2026a). Two defects appeared only at that boundary: .NET tick counts exceed JavaScript's exact integer range, so history cursors now travel as strings, and typing a MAC address character by character sent half-typed identifiers to the API, so the tracker now applies a selection only when it matches a known node. Both are now covered by the HTTP smoke test and the browser check respectively.

Testing the application with large seeded datasets, including a 2,000-sensor mesh and 500,002 archive arrivals, taught me to assess correctness, performance and memory limits using evidence rather than assumption. Independent Kruskal and Floyd-Warshall implementations cross-checked Prim's and Dijkstra's results on random graphs (Kruskal, 1956; Floyd, 1962), and the retention test confirmed that the archive stays bounded.

Overall, this project improved my problem-solving skills and showed me how clear documentation, meaningful testing and lecturer feedback contribute to a more reliable and maintainable system. The lecturer's positive Part 2 feedback on purposeful data structures, true Undo and the bounded FIFO told me which designs to preserve, so I concentrated the final revision on making them inspectable in the interface and covering them with regression tests (IIE, 2026).

The next engineering priorities are durable indexed history, authenticated device and operator identities, measured link-cost updates and observable ingestion. I would introduce them in stages so that the algorithms assessed here remain inspectable. The technology recommendations explain their compatibility, benefits, trade-offs and acceptance measures.

## 12. Incorporating the lecturer feedback

My lecturer's Part 2 feedback singled out the request-path integration, the per-device Stack snapshots and the bounded FIFO with its background consumer as strengths. In the final revision I kept them and made them easier to inspect: saved Undo snapshots can be expanded in the command history, and the queue shows its capacity and consumer state. Part 1 had no feedback, so I changed nothing because of it (IIE, 2026).

I added regression tests showing that emergency Undo restores two devices with different prior states, successive commands undo in LIFO order, unrelated devices stay unchanged, failed commands do not grow the history, and the hosted service processes queued telemetry without a manual Process next request. These tests tie the feedback to evidence I can run (Microsoft, 2026k; Microsoft, 2026n; Microsoft, 2026g).