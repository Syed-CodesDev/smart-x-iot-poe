import { useCallback, useState } from "react";
import { NavLink } from "react-router-dom";
import { api } from "../api.js";
import { usePolling } from "../hooks/usePolling.js";

// The 3-pillar menu. The list comes from GET /api/pillars, but a built-in copy
// is used as a fallback, so the menu still renders when the API is offline
// (marking-report fix: previously the whole menu vanished) and the operator
// sees an explicit "API offline" chip instead of a blank bar.
const FALLBACK_PILLARS = [
    { id: 1, title: "Micro-Grid Ingestion & Telemetry", active: true, route: "/ingestion" },
    { id: 2, title: "Real-Time Command Stream & History", active: true, route: "/command-stream" },
    { id: 3, title: "Network Topology & Mesh Routing", active: false, route: "/topology" },
];

export default function NavBar() {
    const [pillars, setPillars] = useState(FALLBACK_PILLARS);
    const [online, setOnline] = useState(null);

    const load = useCallback(async (signal) => {
        try {
            setPillars(await api("/api/pillars", { signal }));
            setOnline(true);
        } catch (e) {
            if (e.name !== "AbortError") setOnline(false);
        }
    }, []);
    usePolling(load, 10000);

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
            <span className={`api-chip ${online === false ? "offline" : online ? "online" : ""}`}>
                {online === null ? "Checking API…" : online ? "API online" : "API offline"}
            </span>
        </nav>
    );
}
