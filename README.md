# Smart-X IoT Mesh Ecosystem

**PROG7312 Final Portfolio of Evidence | ST10443021 | Syed Muhammad Hamza Kazmi**

Smart-X combines a .NET 10 gateway with a React dashboard for a simulated South African hydroponics, utilities and micro-grid deployment. The final application integrates three working modules: typed telemetry ingestion, real-time command processing, and network topology with historical range queries. The application is a simulation: no ESP32 hardware, paid API or cloud account is required.

Part 3 adds a custom AVL history index, an adjacency-list mesh graph, BFS discovery, a hand-written binary min-heap that drives Prim minimum spanning forests and Dijkstra packet routes, and a depth-first single-point-of-failure analysis that names the relays whose loss would split the mesh. The dashboard can seed 2,000 sensors and 200,000 timestamped readings, fail a relay, display an alternate path, restore it and query a selected sensor's historical interval. Every Part 1 registered sensor appears in the topology; Part 2 disconnect/reconnect state is shared with the graph.

## Start here

1. Extract the archive. Open this directory, which contains this README and `global.json`.
2. Install the .NET 10 SDK and Node.js 22.12+ (Node 24 is also supported). Use a current browser. The .NET runtime alone cannot compile source.
3. Follow the two-terminal setup below. A third simulator terminal is optional.
4. Open http://localhost:5500/topology and click **Seed mesh + history**.
5. Select MAC `02:00:00:00:00:02`, query a UTC interval, then fail relay `02:00:00:00:00:01` to observe rerouting.

## Restore, compile and test

All commands below start at the extracted project root unless a different directory is shown. Paths use forward slashes and work in PowerShell as well as Bash.

```bash
dotnet restore PROG7312_PART1_ST10443021/PROG7312_PART1_ST10443021.slnx
dotnet build PROG7312_PART1_ST10443021/PROG7312_PART1_ST10443021.slnx -c Release --no-restore -m:1
dotnet test PROG7312_PART1_ST10443021/PROG7312_PART1_ST10443021.Tests -c Release -m:1
```

The solution contains the API and xUnit projects. The React client is compiled with npm separately; it does not require Visual Studio's JavaScript workload.

**Terminal 1 - backend**

```bash
dotnet run --project PROG7312_PART1_ST10443021/PROG7312_PART1_ST10443021 --no-launch-profile --urls http://localhost:5080
```

Health: http://localhost:5080/api/health. Interactive API documentation: http://localhost:5080/swagger. Keep this terminal running. All simulation state except uploaded attachment bytes resets when the API stops.

**Terminal 2 - React client**

```bash
cd PROG7312_PART1_ST10443021/frontend-smartx
npm ci
npm run dev
```

Open http://localhost:5500. The three menu links are `/ingestion`, `/command-stream` and `/topology`. No sign-in is required for this local assessment simulation.

**Client production build and checks**

```bash
npm run lint
npm run build
npm run preview
```

The static build is `frontend-smartx/dist`. Preview defaults to port 5500; stop the development server before starting preview on the same port. Refreshing a client route requires an index.html fallback; the included nginx configuration provides it.

**Terminal 3 - optional live device simulator (start at project root)**

```bash
node PROG7312_PART1_ST10443021/simulator/device-simulator.mjs
```

This existing Part 2 fleet posts HTTP telemetry every few seconds. It is separate from the Part 3 seed fleet: real packets and processed simulation packets share the AVL archive, but historical backfill does not generate live alerts or increment live reading counters.

## Docker alternative

Install Docker Desktop with Linux containers, then run:

```bash
cd PROG7312_PART1_ST10443021
docker compose up --build
# Optional live simulator:
docker compose --profile simulator up --build
# Stop containers:
docker compose down
```

API: port 5080. Dashboard: port 5500. The simulator's API_URL uses the Compose service name; the browser's VITE_API_URL uses localhost. Uploaded bytes are held outside the web root in `/app/Data/uploads` through the named `smartx-uploads` volume. Docker source/configuration was reviewed on 13 November 2026. This environment has no Docker CLI or daemon, so container start-up remains unverified. The native backend tests, HTTP smoke checks and frontend lint/build passed. Run the Compose commands above in Docker Desktop before submission and retain the resulting log and screenshot.

## Configuration

| Setting | Default | Purpose |
| --- | --- | --- |
| `ASPNETCORE_URLS` or `--urls` | `http://localhost:5080` in run command | Gateway listen address |
| `VITE_API_URL` | `http://localhost:5080` | Browser-visible API URL; set before building |
| `Smartx__HeartbeatTimeoutSeconds` | 120 | Flag live devices that stop reporting; 0 disables sweeps |
| Simulator `API_URL` | `http://localhost:5080` | Destination for HTTP telemetry |
| Simulator `INTERVAL_MS` | 2000 | Device publication interval |

PowerShell example: `$env:VITE_API_URL="http://192.168.1.20:5080"` before `npm run dev` or `npm run build`. Bash example: `VITE_API_URL=http://192.168.1.20:5080 npm run dev`. For phone/LAN testing, bind the API with `--urls http://0.0.0.0:5080`, run Vite with `npm run dev -- --host 0.0.0.0`, use the PC's LAN IP in the browser API URL and permit those ports in the local firewall.

## Use the complete application

### 1. Sensor ingestion and telemetry

Register a sensor MAC/identifier, location and category. Submit a float, integer or Boolean reading using exactly one matching typed value. The existing recent buffers, raw jagged-array batch processor, recursive deployment validation, operator-overloaded inverter aggregate, radar and encrypted attachment upload remain available. The new sensor is also searchable in the command stream and visible as isolated in topology until its wireless links are configured.

### 2. Real-time command stream and history

Seed the existing live fleet or run the external simulator. Normal telemetry enters the FIFO queue; the hosted consumer processes it. Critical faults bypass that backlog and update the registry immediately while raising a prioritised alert. Pause, process-next and resume controls demonstrate FIFO behaviour. Issue a manual override, inspect the stack history and undo it. Search, recommendations and disconnect/reconnect controls use the same registry as the topology.

### 3. Network topology and mesh routing

- Seed the default 100 sensors with 250 readings each, or use the 2,000-sensor load button. Seed requests are additive, so restart the API for repeatable empty-state totals. Request bounds are 4-2,000 sensors, 1-2,000 readings per sensor, at most 400,000 seed readings per call.
- Blue edges represent the Prim minimum spanning backbone; gold edges represent the selected source's Dijkstra route. Grey lines are candidate wireless links. Red crossed nodes are offline; amber nodes are online but unreachable from the selected root.
- Select or paste a MAC. The route lists each hop to the gateway. Select any node as the BFS traversal root to explore its connected component. The display subnet filter changes only the drawing, not the routing calculation.
- Select a relay and choose **Fail selected node**. Its incident edges become ineligible immediately. If another path exists, the next snapshot uses it. Restore the relay to make its links eligible again. A disconnected gateway or a cut partition shows as unreachable.
- Query the selected sensor with **From (UTC)** and **To (UTC)**, optionally specifying `SoilMoisture`, `ActiveDrawWatts` or `ValveState`. The query displays tree height, visited nodes and elapsed time. Next-page cursors preserve equal timestamps. Editing controls does not change the submitted query until Query is pressed.
- The **Single points of failure** list names online relays whose loss would split part of the mesh (dashed ring on the drawing). Click an entry to select it. A ring-plus-chord seed has none; link a new sensor through one neighbour and that neighbour appears.
- Type or paste a full MAC into the tracker; the selection applies when the text matches a known identifier, so half-typed text never produces an error.
- Link a newly registered sensor to an existing node with a positive energy cost. Update or remove a link to test the topology. All costs are relative simulation inputs, not measured joules or RSSI readings.

A maximum of 180 vertices is drawn to keep SVG interaction usable. All vertices are still selectable by MAC and participate in routing, reachability, MST and history queries. Known routes are prioritised in the drawing but long paths can exceed the view cap. The ordered route text remains complete.

## Data structures and efficiency

| Structure | Actual role | Complexity / bound |
| --- | --- | --- |
| Generic ring buffers | Part 1 recent float/int/bool windows | O(1) append; 200 per type |
| FIFO Queue | Part 2 routine ingestion and backpressure | O(1) enqueue/dequeue; 10,000 pending |
| PriorityQueue | Part 2 critical alerts that bypass the FIFO queue | Heap enqueue/dequeue O(log n) |
| Custom `MinHeap` | Part 3 Prim and Dijkstra frontiers (hand-written array binary heap) | O(log n) enqueue/dequeue, O(1) peek |
| Stack | Manual command undo | O(1) push/pop |
| Dictionary / HashSet | MAC lookup, per-MAC tree lookup, outage deduplication | Expected O(1) |
| Custom AVL tree | Part 3 timestamp+sequence archive per sensor | O(log n) insert/delete; O(log n+k) range |
| Adjacency list | Weighted undirected candidate links | O(V+E) memory |
| BFS | Active connected component and parent hops | O(V+E) |
| Lazy Prim forest | Minimum total backbone cost; disconnected components explicit | O(V+E log E) including isolated vertices |
| DFS lowpoints | Single points of failure (articulation points) in the active mesh | O(V+E), iterative |
| Heap Dijkstra | Least-cost individual packet route | O((V+E) log E), positive costs |

For range queries, k is the number of inspected entries inside the time interval, not necessarily returned records when a metric filter rejects readings. A narrow timestamp query prunes irrelevant subtrees. The global archive holds at most 500,000 records; eviction removes the oldest arrival from its AVL tree. This is an in-memory demonstration archive with a documented retention policy, not a persistent database. UTC event timestamps are frozen before queueing; archive writes occur when readings are actually processed.

```csharp
// Services/TelemetryHistoryService.cs: one sensor, inclusive bounds.
var result = tree.Range(low, high, take + 1, r =>
    string.IsNullOrWhiteSpace(metric) ||
    r.MetricName.Equals(metric, StringComparison.OrdinalIgnoreCase));
```

```csharp
// Services/MeshGraph.cs: Prim frontier using the custom MinHeap, cheapest candidate first.
heap.Enqueue(new MeshEdge(id, to, cost), (cost, order++));
// Obsolete crossing edges are discarded after extraction.
if (visited.Contains(edge.To)) continue;
chosen.Add(edge);
Visit(edge.To);
```

The excerpts focus on the relevant operations; see the full methods for cursor checks and disconnected-component handling. An MST minimises the sum of selected backbone edges. It does not necessarily minimise an individual source-to-gateway path. Both routes are displayed so the simulation teaches the distinction correctly (Sedgewick and Wayne, 2011). AVL rotations maintain balanced height after insertion and retention eviction (NIST, n.d.). The heap is the hand-written `Collections/MinHeap.cs`; the benchmark compares it with .NET's PriorityQueue (Microsoft, 2026h).

## Code structure

| Path from project root | Responsibility |
| --- | --- |
| `README.md`, `REFERENCES.md`, `global.json` | Setup, citations and .NET SDK selection |
| `PROG7312_PART1_ST10443021/PROG7312_PART1_ST10443021.slnx` | Backend and tests solution |
| `PROG7312_PART1_ST10443021/PROG7312_PART1_ST10443021/Program.cs` | DI registrations and Parts 1/2 endpoints; maps Part 3 endpoints |
| Backend `Collections/AvlTree.cs` | Insert, delete, four rotation cases, pruned range, invariant audit |
| Backend `Services/TelemetryHistoryService.cs` | Per-MAC AVL index, bounded archive, timestamp cursor pages |
| Backend `Collections/MinHeap.cs` | Hand-written array binary min-heap with sift-up/sift-down and an invariant audit |
| Backend `Services/MeshGraph.cs` | Adjacency lists, BFS, heap Prim forest, heap Dijkstra, backbone routes and DFS critical relays |
| Backend `Services/MeshService.cs` | Shared registry integration, seed, topology snapshots, link/status mutations |
| Backend `Services/MeshEndpoints.cs` | Validated topology/history HTTP API |
| Backend `Services/TelemetryPipeline.cs` | Typed validation, FIFO/critical paths, processed history integration |
| Backend `Models/` | Typed packets, sensors, commands, alerts and shared API DTOs |
| `PROG7312_PART1_ST10443021/PROG7312_PART1_ST10443021.Tests/` | Part 2 regressions plus AVL, heap, graph (cross-checked against Kruskal, Floyd-Warshall and brute force) and pipeline/history tests |
| `PROG7312_PART1_ST10443021/frontend-smartx/src/App.jsx` | All three active page routes |
| Client `pages/TopologyPage.jsx`, `pages/topology.css` | Interactive topology and historical query dashboard |
| Client `components/`, `hooks/`, `state/` | Existing UI, abortable polling and shared connection state |
| `PROG7312_PART1_ST10443021/simulator/device-simulator.mjs` | Existing external HTTP device fleet |
| `scripts/api-smoke.mjs`, `scripts/Benchmarks/` | Reproducible API checks and scaling measurements |
| `.github/workflows/verify.yml` | Backend tests, client lint/build and test-result upload |
| `docs/` | Preserved Markdown reports, evidence and final PDF report |
| `docs/evidence/` | Actual test results, API checks, benchmark JSON and source Git history extract |

The original Part 1 project names are retained to preserve namespaces and project references. They do not restrict the application to Part 1 functionality.

## Part 3 API

| Method and path | Purpose |
| --- | --- |
| `GET /api/mesh/?source=MAC&gateway=MAC` | Graph, BFS, forest, selected route and backbone route |
| `POST /api/mesh/seed` | JSON `{ "nodes": 100, "readingsPerNode": 250 }` |
| `POST /api/mesh/nodes/{id}/status` | JSON `{ "online": false }` or true |
| `PUT /api/mesh/links` | JSON `{ "from": "MAC1", "to": "MAC2", "cost": 1.2 }` |
| `DELETE /api/mesh/links?from=MAC1&to=MAC2` | Remove a candidate wireless edge |
| `GET /api/mesh/history?mac=MAC&from=ISO&to=ISO&take=100` | Inclusive UTC history query; optional metric |

When `hasMore` is true, append returned `nextTicks` as `afterTicks` and `nextSequence` as `afterSequence` while keeping the MAC, range and metric unchanged. Ticks are JSON strings because .NET tick counts exceed JavaScript's exact integer range. Bounds with an explicit UTC `Z` or offset avoid ambiguity. Page size must be 1-1,000. Unknown source/root returns 404; invalid input returns 400. A known sensor with no stored history returns an empty page.

## Reproduce validation and measurements

Use a fresh API process before the smoke script: it intentionally seeds data and changes simulated state.

```bash
node scripts/api-smoke.mjs
dotnet run -c Release --project scripts/Benchmarks -- docs/evidence/benchmarks.json
```

The evidence folder records actual checks and host-specific measurements. The benchmark uses deterministic data; timing depends on JIT, hardware and process load. Read `FINAL_VALIDATION.md` for the latest verification scope and limitations; the six existing Markdown reports in docs/ are preserved as earlier records. The GitHub Actions workflow runs these checks on every push (GitHub, n.d.).

## Troubleshooting

| Symptom | Resolution |
| --- | --- |
| `dotnet` not found or target framework unsupported | Install .NET 10 SDK; reopen the terminal; run `dotnet --info` |
| npm engine error | Use Node 22.12+; run npm ci in frontend-smartx |
| `npm ci` reports missing lockfile | Change into the frontend-smartx directory; do not run it at project root |
| API offline banner | Keep backend running on port 5080; check /api/health and VITE_API_URL |
| Port already in use | Stop the old process or change both server address and client API URL |
| Network is empty except gateway | Click Seed mesh + history or register a sensor and add its links |
| Sensor has no history | Select its MAC, widen the UTC interval, process paused FIFO entries, or seed history |
| No route after node failure | Check offline gateway/partition; restore a node or add a viable alternate link |
| Seed totals keep growing | Seeding is additive; restart the API for clean-state counts |
| History older than retained window disappears | The archive evicts oldest arrivals after 500,000 records |

## Assessment documents and submission

Read `docs/RUBRIC_MAPPING.md` for implementation evidence; `docs/IMPLEMENTATION_REPORT.md`, `docs/PROJECT_COMPLETION_REPORT.md` and `docs/TECHNOLOGY_RECOMMENDATIONS.md` provide the reports. `docs/FEEDBACK_UPDATES.md` separates inherited Part 2 fixes from final PoE work and records the exact Part 1/Part 2 feedback provided on 12 November 2026. The recording sequence is in `DEMO_SCRIPT.md` at the project root.

The repository is `https://github.com/EMGPPT/prog7312-2026-poe-st10443021`. `docs/evidence/git-history.txt` records the provenance of the supplied Git screenshots and original Part 2 history. The archive contains no `.git` metadata; run `scripts/finalize-evidence.ps1` in your original clone after committing this revision to export the authoritative complete log.

## Demo video

YouTube demonstration: **Pending recording and upload by the student.** The video is intentionally excluded from this revision. After uploading, add the URL here and to the report, then regenerate the evidence checksums. Recording sequence: `DEMO_SCRIPT.md`.

## Scope and references

This local simulation intentionally has no authentication and permissive development CORS. Do not expose actuator-control endpoints directly to the public Internet. Historical state is not persisted; link weights are not calibrated physical energy. Attachments are encrypted outside static hosting, but demo keys remain alongside their ciphertext and must move to a vault for a real deployment.

Code comments use IIE Harvard in-text citations where externally sourced algorithms or framework patterns are discussed. The complete IIE Harvard reference list for Parts 1 to 3 is in [REFERENCES.md](REFERENCES.md). Mesh terminology and self-healing are grounded in Espressif's documentation; my Prim/Dijkstra model is a simulation, not protocol firmware (Espressif Systems, n.d.a).

## Lecturer feedback revision - 12 November 2026

Part 1 received **"No Feedback"**. Part 2 praised the purposeful data structures on real request paths, true Stack undo with per-device snapshots and a bounded FIFO feeding a background consumer. I kept those behaviours and made them easier to inspect (IIE, 2026).

The command history now expands to show each saved device state that Undo restores. The FIFO panel shows its bounded capacity and running/paused consumer state. Five additional tests check independent prior states, LIFO restoration, unaffected devices, rejected commands and automatic hosted processing. See docs/FEEDBACK_UPDATES.md for the exact feedback and response; collection/hosting references are in REFERENCES.md (Microsoft, 2026k; Microsoft, 2026n; Microsoft, 2026g).

## Final verification on 13 November 2026

The current run passed 60 xUnit tests, 12 grouped HTTP checks, frontend lint and the production build. The test total is 34 tests before this revision, plus 21 algorithm tests, plus 5 feedback tests; only 14 are Part 2 cases. Fresh logs use `*-current.*` filenames. The benchmark JSON now includes all three graph sizes, CPU, OS-visible RAM, OS and runtime. It writes a complete temporary JSON file, parses it, then replaces the destination (Microsoft, 2026t; Microsoft, 2026u). AVL query timings average 1,000 queries within one invocation; heap/graph timings are single measurements.

Local checks used Debian GNU/Linux 13, .NET SDK 10.0.100/runtime 10.0.0 and Node 24.22.1. CI and Docker configure Node 22; the supplied CI screenshot shows all four `@v6` action steps succeeded, and their tags were independently resolved. The supplied Windows PowerShell capture shows 60 tests passed on runtime 10.0.12; a Visual Studio IDE run is not claimed.

The authoritative report is [docs/SmartX_Final_PoE_Report.pdf](docs/SmartX_Final_PoE_Report.pdf), with an editable Word copy beside it. The six earlier `docs/*.md` reports remain byte-for-byte unchanged, so their historical test-count wording and PDF path are superseded by this report and [FINAL_VALIDATION.md](FINAL_VALIDATION.md). The rubric is mapped in section 14 of the PDF.

The IIE responsible-AI guidance requires disclosure of relevant assistance (IIE, 2025b). The report annexure records assistance used for this revision; the student must review it, add any earlier uses and retain the conversation link or labelled chat captures.
