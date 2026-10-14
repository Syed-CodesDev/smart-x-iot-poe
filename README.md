# Smart-X: IoT Mesh Telemetry & Command Orchestrator

**PROG7312 — Portfolio of Evidence — Part 2: Real-Time Processing and Device Management**
Student: ST10443021 — BCAD0701

Smart-X is a .NET 10 Minimal API gateway plus a React dashboard for a fleet of ESP32-class
nodes: hybrid inverters, battery banks, a breaker, and a hydroponic bay (Moisture Sensor B and
Pump A). Part 1 built the ingestion gateway and the Vector Anomaly Radar. Part 2 turns it into
a real-time processing engine: every device packet flows through a FIFO queue, a priority-queue
alert path, a live device dictionary, a sorted timeline, a duplicate-safe disconnect set and a
predictive Action Engine.

**Part 1 YouTube demo**: https://youtu.be/Nxh2SvmQUGM
**Part 2 YouTube demo**: _paste your Part 2 link here before submitting_
**GitHub repository**: _paste your repository URL here before submitting_

---

## 1. How a packet flows (the whole system in one picture)

```
 device-simulator.mjs  (or any ESP32 / curl)            React dashboard
        |  HTTP POST /api/telemetry                          ^  GET /api/dashboard every 2 s
        v                                                    |
  TelemetryPipeline.Ingest ──> Part 1 ring buffers (hot window of recent packets)
        |
        |-- ReadingClassifier: Normal / Warning / Anomaly
        |
        |-- routine ---------> Queue<T> (FIFO) --> TelemetryConsumerService (background)
        |                                                   |
        |-- critical (anomaly) ──────────────────────────┐  v
        |        bypasses the FIFO queue:                 └> DeviceRegistryService
        |        1) updates the device immediately           Dictionary<mac,DeviceState>       O(1) lookup
        |        2) raises an alert on the                    SortedDictionary<TimelineKey,..>  chronological timeline
        |           PriorityQueue (Critical first)            HashSet<mac>                      duplicate-free disconnects
        v
  ActionRecommendationEngine reads registry + learns from searches / commands / alerts
```

Nothing has to be clicked for this to work: start the API and the simulator and the dashboard
fills itself. Critical readings (a power spike, a moisture drop below 20%, a breaker trip) raise
priority alerts automatically.

---

## 2. Solution structure

```
PROG7312_PART2_ST10443021/                       (repository root: README.md, .gitignore)
└── PROG7312_PART1_ST10443021/                   (solution folder)
├── PROG7312_PART1_ST10443021.slnx
├── docker-compose.yml  Dockerfile               API + dashboard (+ simulator profile)
├── REFERENCES.md                                IIE Harvard reference list
├── simulator/device-simulator.mjs               external client that POSTs telemetry like a device
├── PROG7312_PART1_ST10443021/                   Backend Web API (ASP.NET Core 10 Minimal API)
│   ├── Models/        TelemetryPacket, InverterLoad, SensorProfile (Part 1) · AlertModels, CommandModels,
│   │                  DeviceModels, RecommendationModels, ApiContracts (Part 2)
│   ├── Collections/   TelemetryRingBuffer (Part 1) · TelemetryMessageQueue (Queue<T>) ·
│   │                  CriticalAlertQueue (PriorityQueue) · CommandHistoryStack (Stack<T>)
│   ├── Services/      DeviceRegistryService (Dictionary + SortedDictionary + HashSet)
│   │                  TelemetryPipeline · TelemetryConsumerService (background) · CommandService (issue/undo)
│   │                  ReadingClassifier · ActionRecommendationEngine · DeviceFleet · Part 1 services
│   └── Program.cs     endpoint wiring
├── PROG7312_PART1_ST10443021.Tests/             xUnit tests for the Part 2 structures (see section 8)
└── frontend-smartx/                             React 19 + Vite + React Router
    └── src/  App.jsx (routes) · pages/ · components/ · state/ (persistent stores) · hooks/usePolling.js
```

---

## 3. Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) 20 or newer (dashboard and simulator)
- Optional: Docker Desktop

## 4. Run it (three terminals)

Start every terminal in the **solution folder** (`cd PROG7312_PART1_ST10443021`, the folder that contains `docker-compose.yml`).

**Port note:** the API listens on **http://localhost:5080** everywhere (`dotnet run`, Visual Studio,
Docker). The dashboard expects exactly that.

```bash
# Terminal 1: API
cd PROG7312_PART1_ST10443021/PROG7312_PART1_ST10443021
dotnet run

# Terminal 2: dashboard   ->  http://localhost:5500
cd frontend-smartx
npm install
npm run dev

# Terminal 3: virtual device fleet (optional but recommended)
node simulator/device-simulator.mjs
```

Swagger: http://localhost:5080/swagger.

**Docker alternative:**

```bash
docker compose up --build                       # API on 5080, dashboard on 5500
docker compose --profile simulator up --build   # ...plus the device simulator
```

---

## 5. Navigation and state (Main Menu, 30 marks)

- The menu is built from `GET /api/pillars`, with a built-in fallback so it still renders, with an
  "API offline" chip, if the API is down.
- Navigation uses **React Router**: `/ingestion`, `/command-stream`, `/topology` (locked). Back button,
  deep links and refresh all work; `/` redirects to `/ingestion`.
- **State survives navigation.** Forms, search filters, the selected chart device, the streak and last
  results live in module-level stores (`src/state`) rather than inside page components, and are mirrored
  to `sessionStorage`, so they even survive a refresh.
- A page only polls while it is on screen, so hidden pages do not keep hitting the API. The only request
  that runs on every page is a tiny health probe (`GET /api/health`, every 4 s) that drives the offline banner.
- **Offline handling.** Every request updates one shared connectivity flag. If the API stops, a red
  *API offline* banner appears on every page, the nav chip turns red, pollers go quiet (no error spam) and the
  last known data stays on screen. When the API returns, a green *Connection restored* banner shows and
  every page refreshes immediately.
- **Filters live in the address bar** (`/command-stream?status=Anomaly&q=pump`) as well as `sessionStorage`,
  so F5, a bookmark or a duplicated tab keeps them.

**Test it:** on Command Stream type `pump` in the search box and pick a status filter, switch to
Ingestion, half-fill the sensor form, press the browser Back button, and return. The filter, the
form and the data are all still there. Press F5: you stay on the same page with the filters kept (and see them in the address bar).

---

## 6. Testing the Part 2 data structures (explicit steps)

Open **Real-Time Command Stream & History** (`/command-stream`). Start the simulator, or click
**Seed mock devices** first.

### Queue\<T\>: FIFO telemetry
1. Click **Pause consumer** (stops the background drain so you can see the queue).
2. Click **Send 25** (server-generated packets that go through the same `POST /api/telemetry` path).
   *FIFO backlog* rises and the waiting packets are listed oldest first. Critical packets in the batch
   do not appear here because they bypass the queue.
3. Click **Process next** repeatedly. The first packet listed (the oldest) is always the one processed.
4. Click **Resume consumer**: the background service drains the rest.
5. **Load test 1,000** shows 1,000 packets ingested with the elapsed milliseconds in the notice bar.

### PriorityQueue: simulating a high-priority alert
1. In **Critical Alert Priority Queue** pick a device, set *Low*, type a message, **Raise manual alert**.
   Do the same for *Medium*, then finally for *Critical*.
2. The list shows the **Critical alert first** even though it was raised last (equal severities stay in arrival order).
3. **Automatic path:** click **Inject device fault** with a device selected (for example *Inverter Array 01*).
   The packet is a real power spike; the response says `route: CriticalBypass`. The device turns
   **Anomaly** immediately and an automatic Critical alert appears. Inject it again: the duplicate is
   blocked (*Duplicate alerts blocked* increases) until the first one is processed.
4. **Process most urgent** removes the top alert and moves it to *Recently processed*.

From the command line (the same thing a device does):
```bash
curl -X POST http://localhost:5080/api/telemetry -H "Content-Type: application/json" \
  -d '{"deviceMacAddress":"3A:1F:9C:22:B0:01","deploymentLocation":"Inverter Array 01","category":"PowerConsumption","metricName":"ActiveDrawWatts","unit":"W","valueType":"Int","intValue":3900}'
```

### Stack\<T\>: override history and a real Undo
1. In **Manual Override Console** choose *Pump A*, command `TogglePump`, **Issue Override**. The device
   row shows the chip `TogglePump: ON`. Issue it again: `OFF`. Then issue `SetValveState` with parameter `Closed`.
2. The history list shows the newest command on top, marked **Next to undo**.
3. Click **Undo Last**: the valve chip disappears. Undo again: the pump returns to `ON`, then to no override.
   Undo restores the saved snapshot, and the sensor status (for example an *Anomaly*) is never changed by an override.
4. `EmergencyShutdownAll` on `*` switches every device off in one command, and one Undo reverses all of it.

### Dictionary: O(1) device cache and search
1. Use **Category**, **Alert state** and the search box. Results update live and **stay applied** while the
   dashboard refreshes; **Clear filters** resets them.
2. `GET /api/devices/3A:1F:9C:22:B0:22` (Swagger) is the direct keyed lookup.

### SortedDictionary: timeline graph
Pick a device in **Sensor Timeline Graph**: a line chart of its readings, drawn from the server's
`SortedDictionary` in ascending order with no client-side sorting. Dashed lines are the warning and
critical limits. **Sorted Event Timeline** lists every reading and every command or undo, newest first.

### HashSet: duplicate-free disconnects
1. Click **Flag disconnect** on a device, then call `POST /api/nodes/disconnected/{mac}` twice in Swagger:
   `wasNewDisconnect` is `true` once, then `false`. The node is listed once.
2. **Mark reconnected** clears the flag *and* sets the device back to Normal.
3. A node that stops reporting for 120 seconds (`Smartx:HeartbeatTimeoutSeconds`, 0 disables it) is
   flagged automatically. Try `DROPOUT_RATE=0.05 node simulator/device-simulator.mjs`.

### Predictive Action and Recommendation Engine
The engine mixes three sources and ranks them with a priority queue:

| Kind | How it works | Shown as |
|---|---|---|
| Suggested Action | A Markov-style transition table learned from searches, commands and alerts, weighted by recency and distance. Context also includes the alerts currently active on the fleet. | "Suggested Action" with confidence and an *Apply* button |
| Trend Forecast | Least-squares line over each sensor's last readings. If it is heading for a critical limit with a good fit, it projects the minutes remaining. | "Trend Forecast" |
| Automated Insight | Devices already Warning, Anomaly or Disconnected. | "Automated Insight" |

**Test the brief's own example (moisture drop, then Pump A):**
1. Click **Demo: learn "moisture alert → Pump A"**. This teaches the engine four repetitions of
   *critical moisture alert → search "pump a" → TogglePump on Pump A* and injects a real critical moisture drop.
2. Without searching anything, the panel now shows an Automated Insight for Moisture Sensor B **and** the
   suggestions *Search for "pump a"* and *Run TogglePump on Hydroponic Bay / Pump A*, with confidence values.
3. **Search this** fills the search box; **Prefill command** fills the console and scrolls to it (it never runs a command by itself).
4. **Dynamic confidence:** press **Search** for `pump a` three or four more times. The *Run TogglePump* confidence
   rises (about 31% → 39% → 48% → 52%) because each search reinforces *search → command*. The *Search for "pump a"*
   suggestion disappears once you have just done it (the engine never suggests the step you just took).
   The demo button can be pressed repeatedly; the suggestions stay.

**Test trend forecasting:** run the simulator for about a minute. Battery Bank A drains steadily and a
*Trend Forecast* appears such as "BatterySoC on Battery Bank A is heading for critical ... about N min".

---

## 7. Endpoints

| Method | Route | Purpose |
|---|---|---|
| POST | `/api/telemetry` | **Device entry point.** Ingest one packet (FIFO queue or critical bypass) |
| POST | `/api/telemetry/bulk` | Ingest an array of packets |
| GET | `/api/telemetry/recent` | Part 1 ring-buffer snapshot |
| GET | `/api/telemetry/queue/status` | FIFO depth and next packets |
| POST | `/api/telemetry/queue/process-next` · `pause` · `resume` | Manual drain / pause / resume the consumer |
| POST | `/api/alerts/critical` | Raise a manual alert |
| POST | `/api/alerts/critical/process-next` | Dequeue the most urgent alert |
| GET | `/api/alerts/critical/preview` | Priority-ordered alerts and recently processed |
| POST | `/api/commands/override` · `/api/commands/undo` | Push / pop the override Stack |
| GET | `/api/commands/history` | Stack contents, newest first |
| GET | `/api/devices` · `/api/devices/{mac}` · `/api/devices/search` | Dictionary lookups and filters |
| GET | `/api/devices/timeline` | SortedDictionary log (`mac`, `metric`, `take`, `ascending`, `numericOnly`) |
| POST | `/api/devices/seed` | One reading per simulated device through the pipeline |
| GET/POST | `/api/nodes/disconnected` · `/api/nodes/disconnected/{mac}` · `/api/nodes/reconnect/{mac}` | HashSet |
| POST/GET | `/api/recommendations/search` · `/api/recommendations` · `/api/recommendations/train-demo` | Engine |
| POST | `/api/simulate/load?count=` · `/api/simulate/fault` | Load test and fault injection |
| GET | `/api/system/stats` · `/api/dashboard` · `/api/health` | Counters; the one-call dashboard snapshot; liveness probe |
| GET | `/api/pillars`, `/api/sensors`, `/api/radar`, `/api/power/aggregate`, `/api/deployment/*` | Part 1 |

---

## 8. Unit tests

```bash
dotnet test PROG7312_PART1_ST10443021.Tests
```
They cover FIFO order, queue back-pressure, priority ordering and tie-breaking, alert de-duplication,
the classifier, HashSet duplicate safety, reconnect, timeline ordering, Undo (LIFO and snapshot
restore), the critical-bypass path, the engine's learned suggestion, and that the demo always yields the
Insight, the Search and the Command suggestion (so the *Prefill command* button exists) with confidence that rises.

---

## 9. IoT design notes

- **Device model.** Nodes publish typed values (floats such as soil moisture and voltage, integers such as
  wattage and state of charge, booleans such as valve and breaker state). `TelemetryPacket<T>` keeps those
  as true value types, with no boxing.
- **Protocol.** ESP32 firmware commonly publishes over MQTT (OASIS, 2019; Espressif Systems, 2026).
  This PoE gateway exposes HTTP POST, and the simulator sends over a real network connection, but it is
  **not** an MQTT client. The payload (mac, location, metric, unit, typed value) is the same shape an
  MQTT topic like `smartx/<site>/<mac>/telemetry` would carry, so adding an MQTT subscriber that calls
  `TelemetryPipeline.Ingest` is the natural next step.
- **Back-pressure.** The FIFO queue is bounded (10,000). When full, the API returns **503** so a device
  can retry, instead of the gateway running out of memory.
- **Heartbeat.** Silence is a fault signal in IoT. A node that misses its heartbeat is added to the
  disconnected HashSet once, however many sweeps run.
- **Thresholds.** `MetricProfiles` holds the safe bands (230V bus bar, 3000W inverter draw, moisture 20%,
  battery 15%, and so on) in one place; the same bands drive classification, alerts and trend forecasts.

---

## 10. References

`REFERENCES.md` holds the IIE Harvard reference list. In-text citations (for example *Microsoft, 2026g*)
sit in the XML-doc and code comments directly above the class or method they support.

## 11. Version control

Commit the work in small, descriptive steps so the history shows the build-up, for example:
`feat(queue): add bounded thread-safe FIFO queue`, `feat(pipeline): route critical packets around the queue`,
`fix(ui): keep search filters across polls`. The brief asks for more than 20 commits (25+ for the top band),
and a second contributor if you are working in a pair. The repository must be pushed to GitHub and the
link added at the top of this file.

## 12. Known scope and limits

- State is in memory; restarting the API resets it.
- Encrypted uploads (Part 1) store demo keys next to the ciphertext. That is for the PoE only; use a secrets
  store such as Azure Key Vault in production. Uploaded files are now git-ignored.
- The simulator uses HTTP, not MQTT (see section 9).
- Pillar 3 (Network Topology & Mesh Routing) is unlocked in the final PoE.
