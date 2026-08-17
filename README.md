# Smart-X: Micro-Grid Clean Energy & Telemetry Orchestrator

**PROG7312 — Part 1 Portfolio of Evidence — Task 2 (Implementation)**
Student: XRon (ST10443021) — BCAD0701

A South African off-grid **Micro-Grid & Load-Shedding Ingestion Engine** built on the Smart-X
brief: hybrid inverters, solar arrays and lithium battery banks publish continuous telemetry
(bus-bar voltage, wattage draw, battery state-of-charge, breaker states) into a .NET 10 Minimal
API gateway visualised through an **Interactive Power Flow & Vector Anomaly Radar** dashboard.

---

## 1. Architecture

| Layer | Technology |
|---|---|
| Backend API | ASP.NET Core 10 Minimal API (C#) |
| Frontend | React 18 (via CDN, no build step) + SVG radar visualisation |
| Data structures | `TelemetryPacket<T>` generics, `InverterLoad` operator overloading, jagged arrays, custom `TelemetryRingBuffer<T>` collection, recursive tree validator |
| Containerisation | Docker + docker-compose |

```
SmartX-MicroGrid/
├── backend/SmartX.Api/
│   ├── Models/            TelemetryPacket<T>, InverterLoad, SensorProfile, DeploymentNode
│   ├── Collections/       TelemetryRingBuffer<T> (custom circular buffer)
│   ├── Services/          DeploymentTreeValidator (recursion), TelemetryBatchProcessor (jagged arrays), FileUploadService (encrypted uploads)
│   ├── Program.cs         Minimal API endpoint wiring
│   └── SmartX.Api.csproj
├── frontend/
│   └── index.html         React dashboard (3-pillar landing, sensor registration, radar, uploads)
├── Dockerfile
├── docker-compose.yml
└── README.md
```
---

## 2. Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- A modern browser (Chrome/Edge/Firefox) — the frontend needs no `npm install`
- Optional: [Docker Desktop](https://www.docker.com/products/docker-desktop/) if you prefer the containerised route
- Optional: [Git](https://git-scm.com/) for cloning / committing
---

## 3. Restore & Run — Backend API

```bash
cd backend/SmartX.Api
dotnet restore
dotnet build
dotnet run
```

The API starts on **http://localhost:5080** (configured in `appsettings.json`).
Swagger UI is available at **http://localhost:5080/swagger** for exploring/testing every endpoint
directly, which is also the fastest way to seed mock telemetry without the frontend.

### Run with Docker instead

```bash
docker compose up --build
```

This builds the API image from the `Dockerfile` and publishes it on port `5080`, with uploaded
(encrypted) attachments persisted in the `smartx-uploads` named volume.

---

## 4. Run the Client (Frontend)

The dashboard is a single static file with no build step:

```bash
cd frontend
# any static file server works, e.g.:
python3 -m http.server 5500
```

Then open **http://localhost:5500** in your browser. The dashboard talks to the API at
`http://localhost:5080` (see the `API` constant near the top of `index.html` — change it if you
run the backend on a different port/host).
---

## 5. What to Try First

1. Open the dashboard — the **3-pillar landing strip** shows Pillar 1 (Ingestion & Telemetry)
   active, Pillars 2 and 3 locked for later PoE parts.
2. Watch the **Power Flow Vector Anomaly Radar** — it polls `/api/radar` every 3 seconds and
   pulses red vectors on any node flagged as anomalous, mapped onto the same
   Substation → Main DB → Inverter Array → MPPT Tracker hierarchy used by the recursive validator.
3. Click **Acknowledge** on a flagged node to grow your **Clean Grid Streak** counter (the
   gamification layer described in the Task 1 research report).
4. Use the **Advanced C# Mechanics** panel to trigger, live, against the real API:
   - *Seed jagged-array voltage batch* → `POST /api/telemetry/batch/seed`
   - *Run recursive tree validation* → `GET /api/deployment/seed` + `POST /api/deployment/validate`
   - *Aggregate phase loads* → `GET /api/power/aggregate` (operator `+`, `-`, `>` demo)
5. Register a sensor node and attach a deployment photo/log file — it is AES-encrypted on disk
   under `backend/SmartX.Api/wwwroot/uploads/`.



> If you open `index.html` directly via `file://`, some browsers block the `fetch()` calls to
> `localhost:5080` due to CORS/mixed-content rules — serving it over `http://localhost:5500` (as
> above) avoids that.
---

## 6. Key Endpoints

| Method | Route | Purpose |
|---|---|---|
| GET | `/api/pillars` | 3-pillar landing menu state |
| POST | `/api/sensors` | Register a sensor (MAC, location, category) |
| GET | `/api/sensors` | List registered sensors |
| POST | `/api/sensors/{id}/upload` | Encrypted multipart file upload |
| POST | `/api/telemetry` | Ingest one `TelemetryPacket<float\|int\|bool>` |
| GET | `/api/telemetry/recent` | Snapshot of the ring-buffer collections |
| POST | `/api/telemetry/batch/seed` | Generate + reduce a jagged-array voltage batch |
| GET | `/api/telemetry/batch/history` | `List<T>` of committed batch averages |
| POST | `/api/deployment/validate` | Recursive breaker-capacity validation |
| GET | `/api/deployment/seed` | Sample nested deployment tree |
| GET | `/api/power/aggregate` | `InverterLoad` operator overloading demo |
| GET | `/api/radar` | Live feed for the Vector Anomaly Radar |
---

## 7. Where Each Rubric Requirement Lives

- **Generics (`TelemetryPacket<T>`)** → `Models/TelemetryPacket.cs`
- **Operator overloading (`+`, `-`, `>`, `==`)** → `Models/InverterLoad.cs`
- **Jagged/multi-dimensional arrays → `List<T>`** → `Services/TelemetryBatchProcessor.cs`
- **Recursion** → `Services/DeploymentTreeValidator.cs`
- **Custom collection alongside `List<T>`** → `Collections/TelemetryRingBuffer.cs`
- **Media/log upload with encryption** → `Services/FileUploadService.cs`
- **Dynamic engagement feature** → `frontend/index.html` (`VectorRadar` component + streak counter)
- **3-pillar startup interface** → `GET /api/pillars` + the pillar strip in the frontend
---

## 8. Version Control

This project is tracked on GitHub with incremental, message-per-change commits (20+ commits)
covering: project scaffolding → models → collections → services → API endpoints → frontend →
Docker → documentation. Suggested commit sequence if reproducing history:

```
chore: scaffold SmartX.Api project
feat: add TelemetryPacket<T> generic model
feat: add InverterLoad struct with operator overloading
feat: add SensorProfile and DeploymentNode models
feat: add TelemetryRingBuffer<T> custom collection
feat: add DeploymentTreeValidator recursive algorithm
feat: add TelemetryBatchProcessor jagged-array batching
feat: add FileUploadService with AES encryption
feat: wire Minimal API endpoints in Program.cs
feat: add React dashboard shell and 3-pillar nav
feat: add Power Flow Vector Anomaly Radar component
feat: add sensor registration and file upload UI
feat: add advanced C# mechanics demo panel
feat: add clean grid streak gamification counter
chore: add Dockerfile and docker-compose
docs: add README with setup instructions
...
```

## 9. Known Scope / Next Parts

- Part 2 will enable **Pillar 2: Real-Time Command Stream & History**.
- The final PoE will enable **Pillar 3: Network Topology & Mesh Routing**.
- Encryption keys are stored alongside ciphertext for PoE demonstration purposes only; a
  production deployment would use a managed secrets store (e.g. Azure Key Vault).

---
## 10. References for the Code (IIE Harvard format)

### Backend architecture and API

- Microsoft (2025) Minimal APIs overview. Available at: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/overview (Accessed: 17 August 2026).
- Microsoft (2025) Dependency injection in ASP.NET Core. Available at: https://learn.microsoft.com/en-us/aspnet/core/fundamentals/dependency-injection (Accessed: 17 August 2026).
- Microsoft (2025) Upload files in ASP.NET Core. Available at: https://learn.microsoft.com/en-us/aspnet/core/mvc/models/file-uploads (Accessed: 17 August 2026).

### C# language mechanics (generics, operators, arrays, collections)

- Microsoft (2025) Generics (C# Programming Guide). Available at: https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/types/generics (Accessed: 17 August 2026).
- Microsoft (2025) Operator overloading (C# reference). Available at: https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/operators/operator-overloading (Accessed: 17 August 2026).
- Microsoft (2025) Arrays (C# Programming Guide). Available at: https://learn.microsoft.com/en-us/dotnet/csharp/programming-guide/arrays/ (Accessed: 17 August 2026).
- Microsoft (2025) IEnumerable<T> Interface. Available at: https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.ienumerable-1 (Accessed: 17 August 2026).

### Encryption

- Microsoft (2025) Aes Class (System.Security.Cryptography). Available at: https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.aes (Accessed: 17 August 2026).

### Frontend

- React (2025) React documentation. Available at: https://react.dev/reference/react (Accessed: 17 August 2026).

### Containerisation

- Docker (2025) Dockerfile reference. Available at: https://docs.docker.com/reference/dockerfile/ (Accessed: 17 August 2026).
