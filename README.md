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

