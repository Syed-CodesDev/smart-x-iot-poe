# Demonstration script and evidence plan

## Preparation

Use the .NET and React commands in the README. Start from a fresh API process so counts are reproducible. Leave the external simulator stopped during the controlled routing demonstration; it uses a separate fleet and can legitimately change health flags. Keep VS Code, the browser, terminal test output and GitHub final branch available. Confirm the final video's required length/format with your lecturer.

## 1. Introduce the actual system - approximately 40 seconds

Say: "This is Smart-X, my PROG7312 final Portfolio of Evidence. The system models a South African micro-grid and hydroponic environment, including power readings, soil-moisture sensors and utility valves. The .NET 10 gateway provides ingestion and processing, and this React dashboard integrates all three parts. This is seeded simulation data rather than physical radio hardware."

Show all three navigation links and the API online indicator. Briefly explain that final PoE adds network reachability, rerouting and tree-indexed historical queries.

## 2. Part 1 integration - approximately 60 seconds

Open Ingestion. Register a demonstration identifier such as DEMO-FARM with a greenhouse location and Environmental category. Show that the sensor appears in the list. Submit a valid float moisture sample. Explain the generic typed packet and recent buffer. Briefly show existing raw batch/deployment/power functionality rather than spending the whole video on earlier work.

Say: "The final update keeps the original ingestion path. A missing or mixed typed value is rejected instead of silently becoming zero. The sensor also appears in the shared device registry and network topology."

## 3. Part 2 processing and commands - approximately 90 seconds

Open Command Stream. Seed the original live fleet. Pause the routine consumer and submit a normal packet; show it waiting. Process the oldest packet, then resume. Trigger the fault control and show the critical alert. Issue a command for a known device and use Undo; show that the previous override state returns.

Say: "The normal queue is FIFO. Critical conditions bypass its backlog and enter prioritised handling. Commands use a stack to undo the most recent change. These services share the MAC identifiers used by Part 3."

## 4. Mesh seed and diagram connection - approximately 70 seconds

Open Topology and choose the default 100 sensors / 250 readings. Show 25,000 additional archive records, the gateway, candidate links, blue backbone and node counts. Any already registered devices remain present, so total nodes can exceed 101 in this integrated demo.

Say: "The star-versus-mesh diagram in the brief connects directly to this graph. Sensors have neighbour links and can relay a packet instead of all requiring a direct gateway link. The blue minimum spanning backbone selects a low-total-cost set of links. Grey links remain available as alternatives. These weights are simulated relative energy costs."

## 5. Selected route and failure healing - approximately 90 seconds

Select `02:00:00:00:00:02`. Show its ordered least-cost path through relay `02:00:00:00:00:01` to gateway `02:00:00:00:00:00`. Note the packet-route and backbone costs. Select relay 01, fail it, then select sensor 02 again. Show that relay 01 is red/crossed and the packet uses surviving links. Restore relay 01 and show recovery.

Say: "This models the self-healing example in the brief's second diagram. The failed vertex and incident links are excluded before traversal and routing. The algorithm can recover only when a surviving physical candidate path exists. A partition shows as unreachable."

Open the BFS parent/health panel. Show connected/down/unreachable categories. Optionally fail the gateway to demonstrate truthful outage reporting, then immediately restore it.

## 6. AVL historical interval - approximately 80 seconds

Select sensor 01 for moisture or sensor 02 for power. Choose an interval within the last few hours, keep UTC labels visible and submit the query. Show chronological records, tree height, sensor count, visited nodes and elapsed time. Use Next 100 readings when present. Narrow the interval to show fewer relevant records.

Say: "A separate AVL tree indexes each sensor by timestamp and sequence. This preserves equal timestamps and prunes subtrees outside the requested interval. It does not scan every sensor's history. The cursor tick is a string at the JavaScript boundary to prevent precision loss."

## 7. Extend the graph and prove shared state - approximately 50 seconds

Find DEMO-FARM in the topology. It is initially isolated. Add a candidate edge to the gateway with cost 1.5, then select it and show reachability. Report it disconnected in Command Stream and return to Topology; show the same device down. Reconnect it to restore eligibility.

Point at the **Single points of failure** list: with DEMO-FARM linked only to the gateway, the gateway now appears there, tagged "gateway" and with a dashed ring, because losing it would cut DEMO-FARM off. This is correct behaviour, not a fault. Add a second cheap link from DEMO-FARM to another sensor and the entry disappears. Say: "The depth-first analysis shows where self-healing has nothing to heal with, so the operator knows where to add a link."

Say: "Registration, commands, outage tracking and topology use the same device identity. The three modules are connected and share the same data."

## 8. Scale and code evidence - approximately 90 seconds

Use the 2,000-sensor seed button. Explain that seeding is additive and the drawing displays a subset while routing includes all nodes. Show the benchmark JSON with 100,000 tree entries, height 17 and 24 visited nodes for ten returned values. Open AvlTree.Range and Rebalance; open MinHeap.cs and explain sift-up and sift-down; show Prim's heap frontier, the BFS queue and the DFS CriticalRelays method. Show the benchmark's heap comparison. Show your own `dotnet test` result (60 cases with this revision), including the Kruskal and Floyd-Warshall cross-checks.

Say: "The MST minimises total backbone cost. Dijkstra minimises the route for one packet. The test suite includes a case where those answers differ. Archive retention is bounded at 500,000 arrivals, and deletion rebalances the tree."

## 9. Completion and submission evidence - approximately 60 seconds

Show the README setup/code structure, implementation/completion reports, recommendations, feedback ledger, PDF and final GitHub branch. Show the actual workflow result if it has run; do not claim a hosted pass until it exists.

Say: "The main implementation challenges were history integration, equal timestamps and cross-language cursor precision, failure-aware graph snapshots and rendering a large fleet. The next production steps are persistent history, authenticated devices/operators, MQTT integration and operational tracing. The current application is an in-memory local simulation."

Finish with the final repository and video evidence. Review the recording for readable code, successful controls and no visible credentials before publishing it.
