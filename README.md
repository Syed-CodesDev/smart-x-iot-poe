# Smart-X IoT Mesh Ecosystem

[![Verify Smart-X final PoE](https://github.com/EMGPPT/prog7312-2026-poe-st10443021/actions/workflows/verify.yml/badge.svg)](https://github.com/EMGPPT/prog7312-2026-poe-st10443021/actions/workflows/verify.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![React 19](https://img.shields.io/badge/React-19-61DAFB)
![Node 22.12+](https://img.shields.io/badge/Node-22.12%2B-339933)

**PROG7312 Final Portfolio of Evidence | Student: Syed Muhammad Hamza Kazmi (ST10443021)**

Smart-X is a hybrid Internet of Things (IoT) gateway and operations dashboard for distributed environments such as hydroponic farms, utility metering and micro-grids. A **.NET 10 Minimal API** ingests multi-typed telemetry (floats, integers and booleans), processes commands in real time and models the wireless mesh that carries the data. A **React 19** dashboard presents all three modules through a single navigation menu.

The system is a simulation. No ESP32 hardware, paid API or cloud account is required.

---

## Contents

1. [Overview](#1-overview)
2. [Architecture](#2-architecture)
3. [Prerequisites](#3-prerequisites)
4. [Quick start](#4-quick-start)
5. [Build, test and lint](#5-build-test-and-lint)
6. [Run with Docker](#6-run-with-docker)
7. [Configuration](#7-configuration)
8. [Using the application](#8-using-the-application)
9. [Data structures and algorithms](#9-data-structures-and-algorithms)
10. [REST API reference](#10-rest-api-reference)
11. [Repository structure](#11-repository-structure)
12. [Verification and benchmarks](#12-verification-and-benchmarks)
13. [Continuous integration](#13-continuous-integration)
14. [Troubleshooting](#14-troubleshooting)
15. [Limitations and security notes](#15-limitations-and-security-notes)
16. [Assessment documents and feedback](#16-assessment-documents-and-feedback)
17. [Demo video](#17-demo-video)
18. [References](#18-references)

---

## 1. Overview

Smart-X is delivered in three connected modules, each built on data structures chosen for its workload.

| Module | Route | Scope |
| --- | --- | --- |
| **Sensor Data Ingestion and Telemetry** | `/ingestion` | Typed sensor registration, float/integer/boolean readings, recent-value ring buffers, batch processing, deployment-tree validation, inverter aggregation and encrypted attachment upload |
| **Real-Time Command Stream and History** | `/command-stream` | Bounded FIFO ingestion queue with a hosted background consumer, priority bypass for critical faults, manual overrides with stack-based undo, device search and disconnect/reconnect control |
| **Network Topology and Mesh Routing** | `/topology` | Mesh graph visualisation, BFS discovery, Prim minimum spanning backbone, Dijkstra packet routing, failover, single-point-of-failure analysis and AVL-backed historical range queries |

The final phase integrates the modules rather than leaving them side by side:

- Every sensor registered in Module 1 appears in the topology (as an isolated node until it is linked).
- Disconnect and reconnect actions in Module 2 are shared with the graph, so routes recompute immediately.
- Processed telemetry from the pipeline is written to the per-sensor AVL history index used by the topology page.

### Mesh networking context

In a star topology every device connects directly to one router. In a mesh, each node links to several neighbours and packets hop from node to node until they reach the gateway. If a node fails, the network heals by selecting another path. This is the behaviour of protocols such as ESP-WIFI-MESH, ESP-NOW, Zigbee and Thread (Espressif Systems, n.d.a). Smart-X models this with a weighted graph, a minimum spanning tree for the lowest-cost backbone and shortest-path routing for individual packets. It is a simulation of the algorithms, not protocol firmware.

---

## 2. Architecture

```text
 ESP32 / simulated devices
          |  HTTP telemetry (typed float | int | bool)
          v
 +---------------------------------------------------------------+
 |  ASP.NET Core Minimal API  (.NET 10, port 5080)               |
 |                                                               |
 |  Validation -> FIFO queue -> hosted consumer -> device registry
 |        \-> critical fault bypass (PriorityQueue)              |
 |                                                               |
 |  Per-sensor AVL history  <--  processed readings              |
 |  Mesh graph (adjacency lists) + custom MinHeap                |
 |     BFS | Prim forest | Dijkstra | DFS articulation points    |
 +---------------------------------------------------------------+
          ^  JSON over HTTP (polling, abortable requests)
          |
 +---------------------------------------------------------------+
 |  React 19 + Vite dashboard  (port 5500)                       |
 |  /ingestion    /command-stream    /topology                   |
 +---------------------------------------------------------------+
```

| Layer | Technology |
| --- | --- |
| Backend | .NET 10, ASP.NET Core Minimal API, hosted `BackgroundService`, Swagger UI |
| Frontend | React 19, React Router 7, Vite 8, ESLint 10 |
| Tests | xUnit (60 test cases) |
| Tooling | Docker Compose, nginx, GitHub Actions, Node-based device simulator and API smoke script |

---

## 3. Prerequisites

| Requirement | Version | Notes |
| --- | --- | --- |
| .NET SDK | 10.0.100 or later | `global.json` pins 10.0.100 with `latestFeature` roll-forward. The runtime alone cannot compile the project |
| Node.js | 22.12 or later | Node 24 is also supported |
| Browser | Current Chrome, Edge, Firefox or Safari | |
| Docker Desktop | Optional | Linux containers, for the Compose option |

---

## 4. Quick start

All commands start from the extracted project root (the directory containing this README and `global.json`). Paths use forward slashes and work in both PowerShell and Bash.

**Terminal 1: backend API**

```bash
dotnet run --project PROG7312_PART1_ST10443021/PROG7312_PART1_ST10443021 --no-launch-profile --urls http://localhost:5080
```

- Health check: <http://localhost:5080/api/health>
- Interactive API documentation: <http://localhost:5080/swagger>

**Terminal 2: React dashboard**

```bash
cd PROG7312_PART1_ST10443021/frontend-smartx
npm ci
npm run dev
```

Open <http://localhost:5500>. No sign-in is required for this local assessment build.

**Terminal 3 (optional): live device simulator**

```bash
node PROG7312_PART1_ST10443021/simulator/device-simulator.mjs
```

The simulator posts HTTP telemetry every two seconds from a virtual device fleet. It is independent of the topology seed fleet: live and seeded readings share the AVL archive, but historical backfill does not raise live alerts or increment live reading counters.

**First-run walkthrough**

1. Open <http://localhost:5500/topology> and select **Seed mesh + history**.
2. Select the sensor with MAC `02:00:00:00:00:02`.
3. Run a historical query for a UTC interval.
4. Select relay `02:00:00:00:00:01`, choose **Fail selected node** and observe the rerouted path.
5. Restore the relay to recover the original least-cost route.

---

## 5. Build, test and lint

```bash
# Backend: restore, compile, test
dotnet restore PROG7312_PART1_ST10443021/PROG7312_PART1_ST10443021.slnx
dotnet build   PROG7312_PART1_ST10443021/PROG7312_PART1_ST10443021.slnx -c Release --no-restore -m:1
dotnet test    PROG7312_PART1_ST10443021/PROG7312_PART1_ST10443021.Tests -c Release -m:1
```

```bash
# Frontend: install, lint, production build, preview
cd PROG7312_PART1_ST10443021/frontend-smartx
npm ci
npm run lint
npm run build      # output in frontend-smartx/dist
npm run preview    # serves on port 5500; stop the dev server first
```

The solution contains the API and the xUnit project. The React client is built with npm separately and does not require Visual Studio's JavaScript workload. Refreshing a client-side route in a static deployment requires an `index.html` fallback, which the bundled nginx configuration provides.

---

## 6. Run with Docker

Install Docker Desktop with Linux containers, then:

```bash
cd PROG7312_PART1_ST10443021
docker compose up --build                          # API (5080) + dashboard (5500)
docker compose --profile simulator up --build      # also starts the device simulator
docker compose down                                # stop and remove containers
```

| Service | Port | Notes |
| --- | --- | --- |
| `smartx-api` | 5080 | Attachment bytes are stored outside the web root in `/app/Data/uploads` on the named volume `smartx-uploads` |
| `smartx-web` | 5500 | nginx serves the production build; `VITE_API_URL` is baked in at build time and must be browser-reachable |
| `smartx-simulator` | none | Optional profile; calls the API by its Compose service name |

---

## 7. Configuration

| Setting | Default | Purpose |
| --- | --- | --- |
| `ASPNETCORE_URLS` or `--urls` | `http://localhost:5080` | Gateway listen address |
| `VITE_API_URL` | `http://localhost:5080` | Browser-visible API URL. Set before `npm run dev` or `npm run build` |
| `Smartx__HeartbeatTimeoutSeconds` | `120` | Flags live devices that stop reporting. `0` disables the sweep |
| Simulator `API_URL` | `http://localhost:5080` | Telemetry destination |
| Simulator `INTERVAL_MS` | `2000` | Device publication interval |
| Simulator `FAULT_RATE` | `0.01` (Compose) | Probability of an injected fault |

PowerShell: `$env:VITE_API_URL="http://192.168.1.20:5080"` before `npm run dev`.
Bash: `VITE_API_URL=http://192.168.1.20:5080 npm run dev`.

**Testing from a phone or another machine on the LAN:** start the API with `--urls http://0.0.0.0:5080`, run Vite with `npm run dev -- --host 0.0.0.0`, set `VITE_API_URL` to the host's LAN address and allow both ports through the local firewall.

---

## 8. Using the application

### 8.1 Sensor ingestion and telemetry (`/ingestion`)

Register a sensor with a MAC address or identifier, location and category. Submit a float, integer or boolean reading with exactly one matching typed value. The module also provides:

- Recent-value ring buffers per data type
- A raw jagged-array batch processor
- Recursive deployment-tree validation
- An operator-overloaded inverter load aggregate
- A radar view and encrypted attachment upload

A newly registered sensor is immediately searchable in the command stream and shown as isolated in the topology until its wireless links are configured.

### 8.2 Real-time command stream (`/command-stream`)

- Routine telemetry enters a **bounded FIFO queue** (10,000 pending) and is processed by a hosted background consumer.
- **Critical faults bypass the backlog**, update the registry immediately and raise a prioritised alert.
- **Pause**, **process next** and **resume** controls demonstrate FIFO behaviour and back-pressure.
- Issue a **manual override** and inspect the **command history**. Each entry expands to show the saved device state that **Undo** restores.
- Search, recommendations and disconnect/reconnect controls use the same registry as the topology.

### 8.3 Network topology and mesh routing (`/topology`)

**Seeding.** The default seed creates 100 sensors with 250 readings each. A load button creates 2,000 sensors. Seeds are additive, so restart the API for repeatable totals. Request bounds are 4 to 2,000 sensors, 1 to 2,000 readings per sensor and at most 400,000 readings per call.

**Reading the graph**

| Visual element | Meaning |
| --- | --- |
| Blue edge | Prim minimum spanning backbone |
| Gold edge | Dijkstra route for the selected source |
| Grey line | Candidate wireless link |
| Red crossed node | Offline |
| Amber node | Online but unreachable from the selected root |
| Dashed ring | Single point of failure (articulation point) |

**Tracking a node.** Select a node or paste its full MAC into the tracker. The selection applies only when the text matches a known identifier, so half-typed input never raises an error. The route panel lists every hop to the gateway. Selecting any node as the BFS root lists its connected component. The display subnet filter changes the drawing only, not the routing calculation.

**Failover.** Select a relay and choose **Fail selected node**. Its incident edges become ineligible immediately and the next snapshot uses an alternate path when one exists. A failed gateway or a cut partition is shown as unreachable. **Restore** makes the links eligible again.

**Single points of failure.** The list names online relays whose loss would split part of the mesh. Click an entry to select it. The default ring-plus-chord seed has none. Linking a new sensor through a single neighbour makes that neighbour appear.

**Historical queries.** Select a sensor, enter **From (UTC)** and **To (UTC)**, optionally filter by `SoilMoisture`, `ActiveDrawWatts` or `ValveState`, and press **Query**. The result shows tree height, nodes visited and elapsed time. Cursor paging preserves records that share a timestamp.

**Editing links.** Link a newly registered sensor to an existing node with a positive energy cost, or update and remove existing links. Costs are relative simulation inputs, not measured joules or RSSI.

A maximum of 180 vertices is drawn so SVG interaction remains responsive. Every vertex remains selectable by MAC and participates in routing, reachability, MST and history queries. The ordered route text is always complete, even when a long path extends beyond the drawn view.

---

## 9. Data structures and algorithms

| Structure | Role in Smart-X | Complexity or bound |
| --- | --- | --- |
| Generic ring buffer | Part 1 recent float, integer and boolean windows | O(1) append; 200 per type |
| FIFO queue | Routine ingestion with back-pressure | O(1) enqueue and dequeue; 10,000 pending |
| `PriorityQueue` | Critical alerts that bypass the FIFO | O(log n) |
| Stack | Manual command undo with per-device snapshots | O(1) push and pop |
| Dictionary / HashSet | MAC lookup, per-MAC tree lookup, outage de-duplication | Expected O(1) |
| **Custom AVL tree** | Timestamp and sequence archive, one tree per sensor | O(log n) insert and delete; O(log n + k) range |
| **Adjacency list** | Weighted, undirected candidate wireless links | O(V + E) memory |
| **Breadth-first search** | Active connected component and parent hops | O(V + E) |
| **Custom `MinHeap`** | Prim and Dijkstra frontiers (array-based binary heap) | O(log n) enqueue and dequeue; O(1) peek |
| **Lazy Prim forest** | Minimum-cost backbone; disconnected components explicit | O(V + E log E) |
| **Heap Dijkstra** | Least-cost route for an individual packet | O((V + E) log E), positive costs |
| **Iterative DFS lowpoints** | Articulation points (single points of failure) | O(V + E) |

### 9.1 AVL tree: historical telemetry queries

Each sensor owns a self-balancing AVL tree keyed by UTC timestamp plus a sequence number. The sequence number lets readings with identical timestamps coexist and makes cursor paging deterministic. Insertion and deletion rebalance through the four rotation cases, keeping the height logarithmic. A range query prunes every subtree that lies wholly outside the interval, so a narrow window such as "14:00 to 16:00 for Node A" never scans the full history.

```csharp
// Services/TelemetryHistoryService.cs: one sensor, inclusive bounds.
var result = tree.Range(low, high, take + 1, r =>
    string.IsNullOrWhiteSpace(metric) ||
    r.MetricName.Equals(metric, StringComparison.OrdinalIgnoreCase));
```

Here `k` is the number of entries inspected inside the interval, not necessarily the number returned when a metric filter rejects readings. The global archive holds at most 500,000 records. When the limit is reached, the oldest arrival is removed from its tree. This is an in-memory demonstration archive with a documented retention policy, not a persistent database. Rotations preserve balanced height after both insertion and retention eviction (NIST, n.d.).

### 9.2 Graph, BFS and failure handling

Vertices are ESP32 sensors plus the gateway. Edges are wireless links weighted by relative energy cost. BFS from the selected root returns the active connected component and the parent of each vertex. Offline nodes are excluded, so devices that cannot be reached are identified explicitly rather than silently dropped. Because failed nodes disable their incident edges, every routing snapshot reflects the current state of the mesh.

### 9.3 Minimum spanning tree and shortest path

```csharp
// Services/MeshGraph.cs: Prim frontier using the custom MinHeap, cheapest candidate first.
heap.Enqueue(new MeshEdge(id, to, cost), (cost, order++));
// Obsolete crossing edges are discarded after extraction.
if (visited.Contains(edge.To)) continue;
chosen.Add(edge);
Visit(edge.To);
```

Prim's algorithm yields the backbone with the minimum total link cost, and handles disconnected components by producing a spanning forest. A minimum spanning tree minimises the **sum** of backbone edges. It does not necessarily minimise the cost of one source-to-gateway path. The dashboard therefore shows both the MST backbone and the Dijkstra route for the selected sensor (Sedgewick and Wayne, 2011).

### 9.4 Custom binary min-heap

`Collections/MinHeap.cs` is a hand-written array heap with sift-up and sift-down and an invariant audit used by the tests. It drives both Prim and Dijkstra. The benchmark compares it with .NET's `PriorityQueue` (Microsoft, 2026h).

### 9.5 Single-point-of-failure analysis

An iterative depth-first search computes discovery and low-point values to find articulation points in the active mesh. These are the relays whose loss would split the network. The API returns them as `criticalRelays`, and the dashboard marks them with a dashed ring.

---

## 10. REST API reference

Full interactive documentation is available at `/swagger` when the API is running.

### Topology and history

| Method and path | Purpose |
| --- | --- |
| `GET /api/mesh/?source=MAC&gateway=MAC` | Graph, BFS component, spanning forest, selected route and backbone route |
| `POST /api/mesh/seed` | Body `{ "nodes": 100, "readingsPerNode": 250 }` |
| `POST /api/mesh/nodes/{id}/status` | Body `{ "online": false }` or `true` |
| `PUT /api/mesh/links` | Body `{ "from": "MAC1", "to": "MAC2", "cost": 1.2 }` |
| `DELETE /api/mesh/links?from=MAC1&to=MAC2` | Remove a candidate wireless edge |
| `GET /api/mesh/history?mac=MAC&from=ISO&to=ISO&take=100` | Inclusive UTC range query; optional `metric` |

**Paging.** When `hasMore` is `true`, pass the returned `nextTicks` as `afterTicks` and `nextSequence` as `afterSequence`, keeping the MAC, range and metric unchanged. Ticks are serialised as JSON strings because .NET tick counts exceed JavaScript's exact integer range. Use bounds with an explicit UTC `Z` or offset to avoid ambiguity. Page size must be 1 to 1,000.

**Status codes.** An unknown source or root returns `404`. Invalid input returns `400`. A known sensor with no stored history returns an empty page.

### Ingestion, commands and system

| Area | Endpoints |
| --- | --- |
| Sensors | `POST/GET /api/sensors`, `POST /api/sensors/{id}/upload` |
| Telemetry | `POST /api/telemetry`, `POST /api/telemetry/bulk`, `GET /api/telemetry/recent`, `/api/telemetry/batch/*` |
| Queue | `GET /api/telemetry/queue/status`, `POST /api/telemetry/queue/{process-next,pause,resume}` |
| Alerts | `POST /api/alerts/critical`, `POST /api/alerts/critical/process-next`, `GET /api/alerts/critical/preview` |
| Commands | `POST /api/commands/override`, `POST /api/commands/undo`, `GET /api/commands/history` |
| Devices | `GET /api/devices`, `/api/devices/search`, `/api/devices/timeline`, `/api/devices/{mac}`, `POST /api/devices/seed` |
| Outages | `GET /api/nodes/disconnected`, `POST /api/nodes/disconnected/{mac}`, `POST /api/nodes/reconnect/{mac}` |
| System | `GET /api/health`, `/api/dashboard`, `/api/system/stats`, `/api/pillars` |
| Simulation | `POST /api/simulate/load`, `POST /api/simulate/fault` |

---

## 11. Repository structure

```text
.
|-- README.md                      Setup, usage and architecture (this file)
|-- REFERENCES.md                  IIE Harvard reference list, Parts 1 to 3
|-- global.json                    .NET SDK selection
|-- CHANGES_PART2.md, CHANGES_PART3.md
|-- .github/workflows/verify.yml   CI: backend tests, frontend lint and build
|-- scripts/
|   |-- api-smoke.mjs              12 grouped HTTP integration checks
|   |-- Benchmarks/                Scaling benchmarks (AVL, heap, graph)
|   |-- checksums.mjs, finalize-evidence.ps1
|-- docs/
|   |-- IMPLEMENTATION_REPORT.md, PROJECT_COMPLETION_REPORT.md
|   |-- TECHNOLOGY_RECOMMENDATIONS.md, RUBRIC_MAPPING.md
|   |-- FEEDBACK_UPDATES.md, VALIDATION.md
|   |-- PROG7312 Final Report Smart-X IoT Mesh Ecosystem.pdf
|   |-- evidence/                  Test results, logs, benchmarks, screenshots
|-- PROG7312_PART1_ST10443021/
    |-- PROG7312_PART1_ST10443021.slnx
    |-- docker-compose.yml, Dockerfile
    |-- PROG7312_PART1_ST10443021/          ASP.NET Core API
    |   |-- Program.cs                      Dependency injection and endpoints
    |   |-- Collections/                    AvlTree, MinHeap, ring buffer, queues, stack
    |   |-- Services/                       MeshGraph, MeshService, MeshEndpoints,
    |   |                                   TelemetryHistoryService, TelemetryPipeline, ...
    |   |-- Models/                         Typed packets, sensors, commands, DTOs
    |-- PROG7312_PART1_ST10443021.Tests/    xUnit tests
    |-- frontend-smartx/                    React dashboard (pages, components, hooks, state)
    |-- simulator/device-simulator.mjs      External HTTP device fleet
```

The original Part 1 project names are retained so that namespaces and project references remain stable. They do not limit the application to Part 1 functionality.

---

## 12. Verification and benchmarks

### Latest verification (13 November 2026)

| Check | Result | Evidence |
| --- | --- | --- |
| xUnit suite | 60 passed, 0 failed, 0 skipped | `docs/evidence/tests-current.trx` |
| HTTP integration | 12 grouped checks passed | `docs/evidence/api-smoke-current.json` |
| Frontend lint and production build | Passed | `docs/evidence/frontend-*-current.log` |
| GitHub Actions | Workflow run green | `docs/evidence/github-actions-green.png` |

The 60 test cases cover the AVL tree, the heap, graph algorithms cross-checked against Kruskal's algorithm, Floyd-Warshall and brute force, the pipeline and history integration, and the command-undo regressions.

Environment: Debian GNU/Linux 13, .NET SDK 10.0.100 (runtime 10.0.0) and Node 24.22.1 locally. CI and Docker use Node 22. A Windows PowerShell run on runtime 10.0.12 also reports 60 passing tests.

### Reproduce

Use a fresh API process before the smoke script, because it seeds data and changes simulated state.

```bash
node scripts/api-smoke.mjs
dotnet run -c Release --project scripts/Benchmarks -- docs/evidence/benchmarks.json
```

### Benchmark summary

Measured on an AMD EPYC 9V74 host (9 logical processors, Linux). Timings are host-specific and depend on JIT warm-up, hardware and process load.

| AVL entries | Tree height | Nodes visited (10 results) | Mean query time |
| ---: | ---: | ---: | ---: |
| 1,000 | 10 | 17 | 0.79 µs |
| 10,000 | 14 | 21 | 0.32 µs |
| 100,000 | 17 | 24 | 0.39 µs |

| Mesh size (sensors) | Vertices | Edges | MST edges | Graph compute |
| ---: | ---: | ---: | ---: | ---: |
| 100 | 101 | 203 | 100 | 12.2 ms |
| 1,000 | 1,001 | 2,003 | 1,000 | 5.0 ms |
| 2,000 | 2,001 | 4,003 | 2,000 | 37.9 ms |

Growing the archive 100-fold raises the nodes visited for a ten-result query only from 17 to 24, which demonstrates logarithmic pruning. AVL timings average 1,000 queries per invocation. Heap and graph timings are single measurements. The scaling figures are indicative, not a production service-level claim.

---

## 13. Continuous integration

`.github/workflows/verify.yml` runs on every push, pull request and manual dispatch (GitHub, n.d.). It checks out the repository, installs .NET 10 and Node 22, runs the xUnit suite, runs `npm ci`, `npm run lint` and `npm run build`, and uploads the test results as an artifact.

---

## 14. Troubleshooting

| Symptom | Resolution |
| --- | --- |
| `dotnet` not found or target framework unsupported | Install the .NET 10 SDK, reopen the terminal and run `dotnet --info` |
| npm engine error | Use Node 22.12 or later |
| `npm ci` reports a missing lockfile | Change into `frontend-smartx`; do not run it at the project root |
| API offline banner | Keep the backend running on port 5080 and check `/api/health` and `VITE_API_URL` |
| Port already in use | Stop the old process, or change both the server address and the client API URL |
| Network shows only the gateway | Select **Seed mesh + history**, or register a sensor and add its links |
| Sensor has no history | Select its MAC, widen the UTC interval, process paused FIFO entries or seed history |
| No route after node failure | Check for an offline gateway or partition; restore a node or add an alternate link |
| Seed totals keep growing | Seeding is additive. Restart the API for clean-state counts |
| Older history disappears | The archive evicts the oldest arrivals beyond 500,000 records |

---

## 15. Limitations and security notes

- **Local simulation.** The build has no authentication and permits any origin through development CORS. Do not expose actuator-control endpoints to the public Internet.
- **No persistence.** All simulation state, including history, resets when the API stops. Only uploaded attachment bytes persist.
- **Uncalibrated costs.** Link weights are relative simulation values, not measured energy or signal strength.
- **Demonstration key handling.** Attachments are encrypted and stored outside static hosting, but the demo keys sit alongside their ciphertext. A real deployment must move keys to a secrets vault.
- **Docker.** The Compose configuration was reviewed against the Dockerfiles and nginx configuration. Container start-up was not executed in the build environment used for the recorded checks, so run the commands in [section 6](#6-run-with-docker) on a Docker host to confirm.

---

## 16. Assessment documents and feedback

| Document | Purpose |
| --- | --- |
| `docs/PROG7312 Final Report Smart-X IoT Mesh Ecosystem.pdf` | Authoritative final report |
| `docs/IMPLEMENTATION_REPORT.md` | Data-structure roles, code examples and scaling analysis |
| `docs/PROJECT_COMPLETION_REPORT.md` | Challenges, learnings and project completion |
| `docs/TECHNOLOGY_RECOMMENDATIONS.md` | Recommended technologies with justification |
| `docs/RUBRIC_MAPPING.md` | Requirement-to-file and test mapping |
| `docs/FEEDBACK_UPDATES.md` | Lecturer feedback and the changes made in response |
| `docs/VALIDATION.md` | Validation record for the feedback revision |
| `docs/evidence/` | Logs, test results, benchmark JSON, screenshots and Git history extracts |

### Lecturer feedback

Part 1 received "No Feedback". Part 2 praised the purposeful data structures on real request paths, true stack-based undo with per-device snapshots and a bounded FIFO feeding a background consumer. Those behaviours were retained and made easier to inspect (IIE, 2026):

- The command history now expands to show each saved device state that Undo restores.
- The FIFO panel shows its bounded capacity and the consumer's running or paused state.
- Five additional regression tests cover independent prior states, LIFO restoration, unaffected devices, rejected commands and automatic hosted processing.

The six earlier Markdown reports in `docs/` are preserved as historical records. Where their test counts or file paths differ from this README, the final PDF report and the evidence in `docs/evidence/` take precedence.

### Source control

Repository: <https://github.com/EMGPPT/prog7312-2026-poe-st10443021>

Part 1 and Part 2 history is retained, and the final PoE work is developed on the `part3` branch. `docs/evidence/git-history.txt` and `git-history-part2.txt` record the extracted history. Run `scripts/finalize-evidence.ps1` in a clone to export the complete log.

---

## 17. Demo video

YouTube demonstration: _link to be added after upload_.

---

## 18. References

The complete IIE Harvard reference list for Parts 1 to 3 is in [REFERENCES.md](REFERENCES.md). Works cited in this README:

- Espressif Systems, n.d.a. *ESP-WIFI-MESH: ESP-IDF Programming Guide*.
- GitHub, n.d. *Building and testing .NET*.
- IIE, 2026. *PROG7312 Part 1 and Part 2 lecturer feedback*. Pretoria: The Independent Institute of Education.
- Microsoft, 2026h. *PriorityQueue<TElement,TPriority> Class (System.Collections.Generic)*.
- NIST, n.d. *AVL tree*. Dictionary of Algorithms and Data Structures.
- Sedgewick, R. and Wayne, K., 2011. *Algorithms*. 4th ed. Boston: Addison-Wesley.
