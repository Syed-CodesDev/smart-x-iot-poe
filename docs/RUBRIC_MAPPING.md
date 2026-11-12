# Final PoE rubric-to-evidence mapping

| Criterion | Delivered implementation/document | Evidence and practical demonstration |
| --- | --- | --- |
| Tree structures and historical telemetry queries | Custom AVL index per MAC; timestamp/sequence ordering; inclusive bounds; pagination; bounded deletion | AvlTree.cs; TelemetryHistoryService.cs; rotation/random/100k/retention cases; Query historical range UI; benchmarks.json |
| Graphs, traversals, heaps and MST | Weighted undirected adjacency lists; BFS parents/reachability; hand-written MinHeap driving Prim forest and Dijkstra packet route; DFS single points of failure; node/link failures | MinHeap.cs; MeshGraph.cs; MeshService.cs; known MST/partition/relay tests; Kruskal, Floyd-Warshall and brute-force cross-checks; API smoke; topology screenshots |
| README and structure explanations | Explicit dependency restore, compilation, API/client startup, Docker, API contracts, operational examples, path map, complexity and code excerpts | Root README.md; IMPLEMENTATION_REPORT.md sections 3-9 |
| Completion: challenges and learnings | Concrete history integration, duplicate-time transport, physical cuts, optimisation objectives, rendering bounds, locks/retention, reproducible validation | PROJECT_COMPLETION_REPORT.md; named tests and source links |
| Technology recommendations | MQTT/Home Assistant, PostgreSQL persistence, Azure IoT Operations, GitHub Actions and OpenTelemetry | TECHNOLOGY_RECOMMENDATIONS.md |
| Technology rationale | Benefits, .NET compatibility, trade-offs, rollout order and measurable acceptance checks | Each recommendation's rationale/acceptance measures; root references |
| Iterative feedback incorporation | Preserved Part 2 change file and final engineering ledger | FEEDBACK_UPDATES.md; Exact lecturer feedback, response, source paths and regression evidence recorded |
| Main menu integration and architecture health | Three live pages, shared MAC/device state and offline handling, abortable polling, responsive topology | Browser-check JSON; API pillars check; cross-page outage/reconnect and command undo |
| GitHub usage | Repository history across Parts 1-3 and a GitHub Actions workflow | git-history.txt (extract from Part 2); repository URL in README.md |
| PDF report | Combined implementation, completion, technology, feedback, mapping, evidence and reference list | docs/SmartX_Final_PoE_Report.pdf |
| Demo video/presentation | Demonstration script, evidence order and recording checks | DEMO_SCRIPT.md; YouTube link on the submission form and in README.md |
| Docker/Compose if used | Existing API/client/simulator setup retained; npm ci and private upload path updated | Dockerfile, docker-compose.yml, nginx.conf |

