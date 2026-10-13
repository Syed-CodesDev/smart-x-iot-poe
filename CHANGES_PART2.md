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
