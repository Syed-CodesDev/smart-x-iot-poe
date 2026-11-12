# Technology recommendations and rationale

## 1. MQTT ingestion and device lifecycle - first extension

I would replace the high-frequency per-reading HTTP calls with a broker-based MQTT adapter and keep TelemetryPipeline as the validation and processing boundary. I would use topics such as `smartx/pretoria/greenhouse/node-id/telemetry`, separate command and acknowledgement topics, and event IDs so that at-least-once delivery is idempotent. A .NET worker can convert broker messages into the existing DTO, so the AVL index and graph services stay unchanged.

A broker decouples device connectivity from HTTP request lifetimes, copes with intermittent field links and gives me last-will and birth notifications. Home Assistant's MQTT integration already has availability and discovery conventions, so it works with moisture, power and valve entities. A production UI should only show an actuator as changed once the device has acknowledged the command. Broker persistence, topic ACLs and client certificate management add operational work, so I would test failure and retry explicitly (OASIS, 2019; Home Assistant, n.d.).

I would check this by testing reconnects without duplicated archive events, confirming that a last-will message marks a node down, and measuring end-to-end ingestion delay and queue depth under a 2,000-node publication schedule.

## 2. PostgreSQL time-series archive and retention

I would store sensor metadata, event identifiers, UTC event time, metric, typed value and link-change events in PostgreSQL through a .NET data-access layer, with a composite index on sensor ID and timestamp and a unique event identity for deduplication. Time-based partitioning and scheduled retention would bound storage while allowing longer historical windows (PostgreSQL Global Development Group, n.d.). I would keep my AVL tree as the in-memory index or hot cache and rebuild it after a restart.

This fixes the biggest limitation of my application: all state is lost when the gateway stops, and 500,000 in-memory records are not a real long-term archive. PostgreSQL works well with ASP.NET Core and containers. The cost is operational complexity, migrations, index write overhead and backups, and the database port must never be exposed without authentication.

I would check this by restarting the API and retrieving a known historical interval, restoring a backup, and measuring p95 query time for one sensor and day and ingestion throughput with indexes on. The cursor's timestamp-plus-identity ordering must be preserved in SQL.

## 3. Azure IoT Operations for managed industrial edge growth

For a larger industrial installation I would evaluate Azure IoT Operations, where the estate already uses Azure Arc/Kubernetes. It provides an edge MQTT broker and dataflow integration with cloud services such as Event Hubs and Fabric, so Smart-X's .NET gateway could consume the resulting telemetry stream and keep exposing its dashboard API, with site-level gateways forwarding selected events upstream (Microsoft, 2026q).

The benefit is a supported route from distributed devices to managed analytics without putting every sensor directly on a public gateway endpoint. It fits best when the organisation already has Azure identity, observability and operational skills. The trade-off is considerable infrastructure, licensing and cloud cost, identity configuration and ongoing management, which is not worth it for a few simulated sensors. I would start with a small broker deployment first.

I would check this by calculating cost per device per month, verifying buffering while a site is disconnected, confirming least-privilege identities and comparing outage recovery with the simpler local broker.

## 4. GitHub Actions and container verification - included foundation

My repository includes a workflow that runs the Release backend tests, npm ci, lint and a production client build, then uploads the test results. It uses the same commands I run locally, so every push gets a reviewable result. GitHub's .NET guidance supports setup-dotnet and the standard restore, build and test commands, so it fits my toolchain (GitHub, n.d.).

I would extend the workflow with the HTTP smoke test against a temporary gateway, container image builds, dependency scanning and a staging deployment once the basic workflow passes, using repository secrets or workload identity for deployment credentials. Branch protection could then require the checks to pass, once I enable it in the repository settings.

I would check this by confirming that a broken AVL invariant fails CI, a valid change produces build and test artifacts, and a deployment can be traced to its exact source commit. Docker and nginx give portable packaging, and I would verify container start-up with `docker compose up --build` (Docker, n.d.).

## 5. OpenTelemetry and operational dashboards

I would instrument the gateway with .NET ActivitySource/Meter and OpenTelemetry exporters, recording accepted and rejected packets, queue age, critical bypass count, archive evictions, range-query duration and visited nodes, and mesh recalculation latency. A collector would send these to a monitoring backend, and I could correlate API traces with simulator event IDs. OpenTelemetry's .NET guidance supports ASP.NET Core instrumentation and the standard System.Diagnostics APIs (OpenTelemetry, n.d.).

This would let me tell apart a slow historical query, a blocked archive lock and an offline device. I would keep MACs and location identifiers out of high-cardinality metric labels and use sampled traces or controlled logs for per-device detail, and plan sampling, collector security and retention so that instrumentation does not overload ingestion.

I would check this by reproducing a queue backlog and spotting it in the metrics, confirming that no secret or private attachment appears in traces, and comparing overhead with and without instrumentation on the same seeded workload.

## 6. Ordering and rationale

My order of priority is persistent storage and authenticated identities first, before the application is used beyond local assessment. I would add MQTT once real, intermittent devices are introduced, switch the CI workflow on as soon as I push the final branch, and add observability before choosing a managed edge platform. I would only upgrade the SVG viewer to clustered canvas/WebGL when users need to explore thousands of nodes visually; the backend already computes over the full seed fleet.

Each recommendation answers a limitation of my current build: memory-only history, unauthenticated local control, HTTP device transport, limited drawing density and missing operational traces. I would judge success by measured recovery, latency, cost and maintainability, not by adopting a technology for its own sake.