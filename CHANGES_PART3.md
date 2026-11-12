# Final PoE changes

- Activate the third menu option and implement the responsive topology dashboard.
- Add a custom per-sensor AVL archive, UTC/sequence keys, pruned ranges, duplicate-safe cursor pagination and bounded balanced deletion.
- Add weighted graph adjacency lists, BFS reachability and parents, heap Prim minimum spanning forests, Dijkstra packet routes and explicit partitions.
- Integrate registration, processed telemetry and disconnect/reconnect state across all three modules.
- Add default and 2,000-sensor seeds, history backfill and node/link failure controls.
- Validate typed payloads before ingestion and prevent queue-rejected packets from affecting recent buffers.
- Move new runtime attachment bytes/keys outside the static web root; preserve the original archive separately.
- Add 20 Part 3 cases to the 14 existing cases, API smoke checks, repeatable scaling benchmarks and browser evidence.

## Revision after review

- Replace the framework priority queue in Prim and Dijkstra with a hand-written binary min-heap (`Collections/MinHeap.cs`).
- Add an iterative DFS single-point-of-failure analysis, API field `criticalRelays`, dashboard list and dashed marker.
- Fix: failing the gateway no longer registers it as a sensor in the Part 2 device list.
- Fix: typing a MAC no longer sends half-typed identifiers to the API.
- Reformat the Part 3 core source with explanatory comments and Harvard citations; logic unchanged.
- Add 21 test cases (heap, Prim vs Kruskal, Dijkstra vs Floyd-Warshall, critical relays vs brute force, gateway fix) for 55 in total.
- Extend the HTTP smoke script to 12 checks and the benchmark to compare the custom heap with the framework queue.
- Remove the stray extracted NuGet `packages/` folder and the Visual Studio `.esproj.Backup.tmp` file from the package.
- Add a detailed README, reports/PDF, Harvard references, rubric mapping, feedback ledger, and demo script.
- Add a GitHub Actions verification workflow and reproducible npm ci container build; retain the existing API/React/simulator Docker layout.

Detailed requirement-to-file/test evidence and feedback provenance are in docs/FEEDBACK_UPDATES.md. The feedback revision records Part 1 as "No Feedback" and quotes the positive Part 2 assessment (IIE, 2026).

## Final revision - 12 November 2026

- Tag the gateway in the dashboard's Single points of failure list and explain it in the implementation report and demo script.
- Correct the README statement that the heap uses .NET's PriorityQueue; it uses the hand-written MinHeap.
- Merge the Part 1/2 and Part 3 reference lists into one IIE Harvard list, remove duplicate Microsoft entries, align in-text citations and source comments, and add the original algorithm papers, an IoT survey and three documentation sources.
- Rewrite the reports in my own voice, write the learning reflection in the first person and rename the reference page.

## Feedback revision - 12 November 2026

- Record the exact positive Part 2 feedback and Part 1 "No Feedback".
- Retain the assessed Stack/snapshots, bounded FIFO and hosted-consumer architecture.
- Show queue capacity/consumer status and expandable per-device Undo snapshots.
- Add five feedback regression tests; update the report, references, rubric mapping and validation evidence.
