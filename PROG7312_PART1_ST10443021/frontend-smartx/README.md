# Smart-X React dashboard - Final PoE

This client is part of the complete .NET 10 + React Smart-X application. All three modules are active: ingestion, command stream and network topology.

See [the root README](../../README.md) for complete setup, configuration, code structure, usage and validation. Run the backend on port 5080, then in this folder run:

```bash
npm ci
npm run dev
```

Open http://localhost:5500. Use Node.js 22.12 or newer. `npm run lint` checks the client; `npm run build` produces dist; `npm run preview` serves the production bundle locally. VITE_API_URL defaults to http://localhost:5080 and must be set before building when using another gateway address.

The new topology page is src/pages/TopologyPage.jsx. It reuses src/api.js and hooks/usePolling.js, and routes through src/App.jsx. Its scoped responsive styles are in src/pages/topology.css. Full operational instructions and API contracts are in the root README.
