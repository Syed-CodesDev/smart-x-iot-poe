import { useCallback } from "react";
import { Navigate, Route, Routes } from "react-router-dom";
import DashboardHeader from "./components/DashboardHeader.jsx";
import NavBar from "./components/NavBar.jsx";
import ConnectionBanner from "./components/ConnectionBanner.jsx";
import IngestionPage from "./pages/IngestionPage.jsx";
import CommandStreamPage from "./pages/CommandStreamPage.jsx";
import PlaceholderPage from "./pages/PlaceholderPage.jsx";
import { api } from "./api.js";
import { usePolling } from "./hooks/usePolling.js";
import { ingestionStore } from "./state/stores.js";
import { useStore } from "./state/store.js";

// Top-level layout and routes (React Router, 2026).
//   /ingestion       Pillar 1: Micro-Grid Ingestion & Telemetry   (Part 1)
//   /command-stream  Pillar 2: Real-Time Command Stream & History (Part 2)
//   /topology        Pillar 3: Network Topology & Mesh Routing    (final PoE, locked)
// Each page owns its polling while mounted, and all page state lives in
// module-level stores (src/state), so navigating between pillars keeps
// forms, filters and results intact without keeping hidden pages running.
//
// The only thing that runs on every page is a tiny health probe (GET /api/health, a few
// bytes every 4 s). It is what notices the API going down and coming back, which drives
// the offline banner on every page.
export default function App() {
    const { streak } = useStore(ingestionStore);

    const probe = useCallback(async (signal) => {
        try { await api("/api/health", { signal }); } catch { /* api() already updated the shared status */ }
    }, []);
    usePolling(probe, 4000, { whenOffline: true });

    return (
        <>
            <DashboardHeader streak={streak} />
            <NavBar />
            <ConnectionBanner />
            <Routes>
                <Route path="/" element={<Navigate to="/ingestion" replace />} />
                <Route path="/ingestion" element={<IngestionPage />} />
                <Route path="/command-stream" element={<CommandStreamPage />} />
                <Route
                    path="/topology"
                    element={<PlaceholderPage title="Network Topology & Mesh Routing" message="This pillar is unlocked in the final PoE." />}
                />
                <Route
                    path="*"
                    element={<PlaceholderPage title="Page not found" message="That address does not match a Smart-X pillar. Use the menu above." />}
                />
            </Routes>
        </>
    );
}
