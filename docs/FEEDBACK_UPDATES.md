# Iterative feedback and final PoE update ledger

## Lecturer feedback received

Part 1: **"No Feedback"**. I made no corrective change for Part 1 (IIE, 2026).

Part 2: **"well-engineered submission. Every required data structure is used for a clear purpose on the real request path. A Stack provides a true undo with per-device snapshots. A bounded FIFO feeds a background consumer."** This feedback was positive and asked for no correction (IIE, 2026).

## Response to the feedback

| Feedback point | Response in this revision | Verification |
| --- | --- | --- |
| Part 1: No Feedback | Retain the working ingestion module; no change was requested | Existing ingestion and pipeline regressions |
| Data structures on real request paths | Preserve the existing API-to-pipeline and command-service wiring; document the link to Part 3 history | Full suite and HTTP smoke |
| Stack undo with per-device snapshots | Preserve snapshot restoration; expose saved snapshots in expandable command-history details | FeedbackRegressionTests: different prior states, LIFO and unaffected-device isolation |
| Bounded FIFO and background consumer | Preserve the queue and hosted consumer; show waiting count, capacity and running/paused state | FeedbackRegressionTests: automatic hosted processing; existing FIFO and backpressure tests |

Because the feedback was positive, I kept these designs and added interface evidence and regression tests around them. Stack and Queue semantics and ASP.NET hosted services are referenced where discussed (Microsoft, 2026k; Microsoft, 2026n; Microsoft, 2026g).

## Inherited Part 1/Part 2 improvements retained

| Change theme from Parts 1 and 2 | Existing implementation retained | Final regression evidence |
| --- | --- | --- |
| Queues were not on the ingestion path | TelemetryPipeline routes normal packets through FIFO and critical packets through immediate processing/alerts | Existing FIFO/priority cases; new pipeline-history cases; HTTP smoke |
| Concurrent dashboard reads and consumer writes | Registry operations use locks and return copies | Concurrent-compatible service design retained; complete suite passes |
| Reconnect removed the flag without restoring status | Registry reconnect restores status | Registry regression and cross-pillar HTTP outage/reconnect |
| Suggestions disappeared on repeated demo runs | Train-demo alert/search/command flow retained | Existing first-click/second-click/prefill-related recommendation cases |
| Offline navigation and filter persistence | Fallback navigation, shared connection banner and existing stores | Browser navigation through all three pages; existing code retained |
| Upload UI and timeline feedback | Attachment refresh and existing chronological displays retained | Client build/lint and preserved source; upload UI inspected, not an exhaustive attachment round-trip test |

## Final PoE implementation and verification ledger

| ID | Requirement or observed gap | Final change | Verification / source |
| --- | --- | --- | --- |
| F01 | Third pillar locked | Enable server menu, fallback menu and TopologyPage route | Browser visits all three URLs; api-smoke |
| F02 | No tree-backed extensive history | Per-MAC custom AVL with insertion/deletion rotations | TopologyTests: four rotations, random reference model, 100k inserts |
| F03 | Historical range queries would scan live feed | Inclusive pruned timestamp bounds and query counters | 100k query visits 24 nodes for ten entries |
| F04 | Equal-time samples/cursor precision | Timestamp+sequence keys and string tick cursors | 205 duplicate-time HTTP samples; per-sensor tests |
| F05 | No candidate mesh | Weighted adjacency list; ring/chord/gateway fixture; link editor | Known graph cases; 2k-sensor HTTP and service tests |
| F06 | Down nodes not reflected in routing | Active snapshots exclude registry outage nodes | Node failure/restoration and Part 2 cross-page tests |
| F07 | Need subnet/gateway discovery | BFS root selection, connected/down/unreachable lists and parents | BFS/partition/gateway failure tests; dashboard table |
| F08 | Need efficient spanning backbone | Lazy heap Prim spanning forest with component/cost counts | Known MST cost; V-C edge counts; 2k fixture |
| F09 | MST could be mistaken for cheapest packet path | Separate Dijkstra and backbone route outputs | PrimAndDijkstra_OptimiseDifferentObjectives |
| F10 | Missing typed values silently defaulted | Reject absent, mixed and non-finite typed payloads | PipelineHistoryTests and HTTP 400 assertions |
| F11 | Queue rejection still affected recent buffer | Write recent values only for accepted FIFO/critical requests | FullQueue_RejectionDoesNotWriteRecentBuffer |
| F12 | Unbounded history risks memory exhaustion | 500k arrival retention with balanced deletion | 500,002-arrival retention test |
| F13 | Static-root storage for demo encrypted uploads | Move new upload bytes/keys to Data/uploads; adjust volume | Source and config check; native compile; not run in a container |
| F14 | Incomplete documentation/submission evidence | Full README, implementation/completion/recommendations, PDF, rubric and demo guide | Included documents and actual test/benchmark evidence |
| F15 | Reproducible builds | Node engine bound, npm ci Docker build, backend/test solution, CI workflow | Client lint/build; test suite (now 60 cases); workflow not yet run remotely |
| F16 | Heaps were only used through the framework class | Hand-written array binary min-heap (`MinHeap.cs`) now drives Prim and Dijkstra | MinHeap tests; invariant audit after every enqueue; benchmark parity with framework queue |
| F17 | Prim and Dijkstra verified only on small hand-made graphs | Independent Kruskal and Floyd-Warshall references on seeded random graphs | `Prim_TotalCostMatchesKruskal...`, `Prim_ForestMatchesKruskal...`, `Dijkstra_CostMatchesFloydWarshall...` |
| F18 | Traversal showed reachability but not where one failure would partition the mesh | DFS lowpoint single-point-of-failure analysis, API field, dashboard list and dashed ring | `CriticalRelays_*` tests incl. brute-force comparison and 50,000-vertex chain; HTTP smoke |
| F19 | Failing the gateway created a phantom sensor in the Part 2 device list | Gateway is flagged down without being registered as a device | `Service_GatewayFailure_DoesNotCreateAPhantomSensor...`; HTTP smoke |
| F20 | Typing a MAC sent half-typed identifiers to the API and flashed 404 errors | Draft text kept separately; selection applies only on an exact known match | Current browser check, client lint/build |
| F21 | Dense one-line Part 3 source was hard to read | AVL, history, graph and mesh service reformatted with explanatory comments and Harvard citations; logic unchanged | Inherited 34 cases still pass unchanged after the refactor |

## Feedback revision completed on 12 November 2026

| ID | Update | Evidence |
| --- | --- | --- |
| F22 | Record exact Part 1/Part 2 feedback and remove superseded missing-feedback statements | This ledger, README, report and rubric mapping |
| F23 | Display FIFO bounded capacity and consumer state without changing the request path | TelemetryQueuePanel.jsx; client lint/build |
| F24 | Expand command history to inspect per-device Undo snapshots | CommandConsole.jsx; client lint/build |
| F25 | Add focused regression coverage for the positively assessed behaviour | FeedbackRegressionTests.cs and current tests.trx |
| F26 | The gateway could appear in the Single points of failure list and look like a fault; the dashboard now tags it and explains that a sensor depends on it as its only link (DFS logic unchanged) | TopologyPage.jsx; client lint/build; IMPLEMENTATION_REPORT.md section 5.1 |
| F27 | Corrected the README, which still said the heap used .NET's PriorityQueue after I replaced it with MinHeap.cs | README.md |
| F28 | Merged the separate reference lists into one IIE Harvard list, removed duplicate Microsoft entries, aligned the in-text citations and added the original algorithm papers and an IoT survey | REFERENCES.md; PDF reference list |
| F29 | Rewrote the reports in my own voice, with the learning reflection in the first person | PROJECT_COMPLETION_REPORT.md; IMPLEMENTATION_REPORT.md; TECHNOLOGY_RECOMMENDATIONS.md |

I recorded the lecturer's comments as received. They were positive and asked for no corrections, so I preserved the assessed designs, made them inspectable in the interface and covered them with regression tests (IIE, 2026).