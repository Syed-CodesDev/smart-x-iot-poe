import { useCallback, useState } from "react";
import { NavLink } from "react-router-dom";
import { api, apiStatus } from "../api.js";
import { usePolling } from "../hooks/usePolling.js";
import { useStore } from "../state/store.js";

// The 3-pillar menu. The list comes from GET /api/pillars, but a built-in copy
// is used as a fallback, so the menu still renders when the API is offline
// (an earlier version lost the whole menu when the API was down). The chip reads the shared
// connectivity flag (see api.js), so it matches the banner exactly. The pillar list itself
// almost never changes, so it is fetched once and again on reconnect, not on a timer.
const FALLBACK_PILLARS = [
    { id: 1, title: "Micro-Grid Ingestion & Telemetry", active: true, route: "/ingestion" },
    { id: 2, title: "Real-Time Command Stream & History", active: true, route: "/command-stream" },
    { id: 3, title: "Network Topology & Mesh Routing", active: true, route: "/topology" },
];

export default function NavBar() {
    const [pillars, setPillars] = useState(FALLBACK_PILLARS);
    const { online, checked } = useStore(apiStatus);

    const load = useCallback(async (signal) => {
        try { setPillars(await api("/api/pillars", { signal })); } catch { /* keep the fallback menu */ }
    }, []);
    usePolling(load, 10 * 60 * 1000);

    const label = !checked ? "Checking API…" : online ? "API online" : "API offline";
    return (
        <nav className="pillars" aria-label="Smart-X pillars">
            {pillars.map((p) =>
                p.active ? (
                    <NavLink key={p.id} to={p.route} className={({ isActive }) => `pillar active ${isActive ? "selected" : ""}`}>
                        {p.title}
                    </NavLink>
                ) : (
                    <span key={p.id} className="pillar disabled" aria-disabled="true">
                        {p.title} · locked (final PoE)
                    </span>
                ),
            )}
            <span className={`api-chip ${!checked ? "" : online ? "online" : "offline"}`}>{label}</span>
        </nav>
    );
}
