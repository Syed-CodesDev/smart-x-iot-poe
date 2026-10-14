# Part 2 revision: what changed and why

Each row maps a point from the marking report to the fix.

| Marking-report issue | Fix | Where |
|---|---|---|
| API port mismatch (5247 vs 5080) | launchSettings now 5080; API URL overridable with `VITE_API_URL` | `Properties/launchSettings.json`, `src/api.js` |
| No device simulator | External client POSTs telemetry over HTTP; also `/api/simulate/*` for load and faults | `simulator/device-simulator.mjs` |
| Queues not on the real ingestion path | `POST /api/telemetry` -> pipeline -> FIFO `Queue<T>` or critical bypass + `PriorityQueue` alert; background consumer drains the queue | `TelemetryPipeline.cs`, `TelemetryConsumerService.cs` |
| No automatic Critical alert for anomalies | `ReadingClassifier` + automatic alerts (de-duplicated with a HashSet) | `ReadingClassifier.cs`, `CriticalAlertQueue.cs` |
| Alert marked the device Disconnected | Alerts no longer touch the disconnect set; heartbeat sweep handles real outages | `DeviceRegistryService.SweepStale` |
| Search results wiped by polling | Filters are sent with every poll and applied server-side (`/api/dashboard`) | `CommandStreamPage.jsx` |
| Undo did not undo; override cleared Anomaly | Commands carry per-device snapshots restored on pop; overrides never change sensor status | `CommandService.cs`, `DeviceRegistryService.ApplyOverride` |
| "Mark reconnected" left status Disconnected | Reconnect restores status | `DeviceRegistryService.ReportReconnect` |
| No thread safety | Private locks on every shared collection; copies returned to callers; `Interlocked` counters | all `Collections/` and `Services/` |
| No real graphs | SVG timeline chart fed by the SortedDictionary, with threshold lines | `LineChart.jsx`, `TimelineChartPanel.jsx` |
| Navigation not real routing | React Router; persistent stores keep state; pages poll only while mounted | `App.jsx`, `src/state/` |
| Predictive engine too shallow | Markov-style transition table, active-alert context, least-squares trend forecasts, priority-queue ranking, Apply buttons | `ActionRecommendationEngine.cs` |
| README / GitHub / Docker gaps | README rewritten with explicit tests; compose now has API + web + simulator; placeholders flagged | `README.md`, `docker-compose.yml` |
| Housekeeping | `npm` dependency removed, unused React import removed, `.Backup.tmp` and `packages.config` deleted, `.slnx` path case fixed, uploaded keys removed and git-ignored, xUnit tests added | various |
| Attachment upload still showed `Attachments: []` | The server stored the file, but the page never re-read `/api/sensors`. It now reloads after every upload, lists each attachment, shows a count in the picker and reports success or failure in-page. A stale remembered sensor id (API restarted) is cleared | `IngestionPage.jsx`, `SensorList.jsx`, `FileUploadCard.jsx` |
| Filters lost on F5 | Filters are mirrored into the address (`?status=..&q=..`) and read back before the first render, on top of `sessionStorage`. A loading state replaces the misleading "No devices yet" flash | `state/filterUrl.js`, `state/stores.js`, `CommandStreamPage.jsx` |
| Offline banner never appeared / always "online" | One shared connectivity flag set by every request (5 s timeout), a 4 s health probe on every page, a global banner and nav chip, quiet pollers while offline and instant refresh on reconnect. Demo buttons and uploads can no longer throw unhandled errors | `api.js`, `usePolling.js`, `ConnectionBanner.jsx`, `App.jsx`, `NavBar.jsx`, `GET /api/health` |
| Polling firing in the background | Pollers are strictly per mounted page, never overlap (in-flight guard), pause on a hidden tab, and the nav menu is fetched once instead of every 10 s | `usePolling.js`, `NavBar.jsx` |
| New device missing from the Sensor Timeline Graph | The dropdown lists every registry device; one with no readings says so and starts plotting as soon as it reports | `TimelineChartPanel.jsx` |
| "Prefill command" button missing | The demo's last learned event was the command itself, and the engine hides a suggestion equal to the last event, so "Run TogglePump on Pump A" vanished on a second click or whenever the simulator had already raised the moisture alert. The demo now ends on the alert. Repeated identical searches no longer dilute the search-to-command link, so confidence rises as the pattern is reinforced. Prefill scrolls to and flashes the console | `ActionRecommendationEngine.cs`, `RecommendationsPanel`/`CommandStreamPage.jsx` |
