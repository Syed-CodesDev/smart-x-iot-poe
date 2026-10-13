import { useCallback, useState } from "react";
import { api } from "../api.js";
import { usePolling } from "../hooks/usePolling.js";
import { thresholdsFor } from "../thresholds.js";
import LineChart from "./LineChart.jsx";

// Timeline graph. The points come from GET /api/devices/timeline, which reads the
// backend's SortedDictionary<TimelineKey,TelemetryLogEntry> in ascending key order,
// so the series arrives already chronological and can be plotted as-is.
export default function TimelineChartPanel({ deviceOptions, chart, setChart }) {
    const [points, setPoints] = useState([]);

    const options = (deviceOptions ?? []).filter((d) => d.lastMetricName && d.lastMetricName !== "—");
    const selected = options.find((d) => d.macAddress === chart.mac) ?? options[0];
    const mac = selected?.macAddress;
    const metric = selected?.lastMetricName;

    const load = useCallback(async (signal) => {
        if (!mac || !metric) { setPoints([]); return; }
        const q = new URLSearchParams({ mac, metric, take: "120", ascending: "true", numericOnly: "true" });
        const rows = await api(`/api/devices/timeline?${q}`, { signal });
        setPoints(rows.filter((r) => r.numericValue !== null).map((r) => ({ t: new Date(r.timestampUtc).getTime(), v: r.numericValue })));
    }, [mac, metric]);
    usePolling(load, 2000);

    return (
        <div className="card">
            <h2>Sensor Timeline Graph</h2>
            <p className="sub">Values from the backend SortedDictionary, already in timestamp order. Dashed lines are the warning / critical limits.</p>
            <label>Device</label>
            <select value={mac ?? ""} onChange={(e) => setChart({ mac: e.target.value, metric: "" })}>
                {options.length === 0 && <option value="">No readings yet</option>}
                {options.map((d) => (
                    <option key={d.macAddress} value={d.macAddress}>{d.deploymentLocation} · {d.lastMetricName}</option>
                ))}
            </select>
            <LineChart points={points} unit={selected?.lastUnit && selected.lastUnit !== "bool" ? selected.lastUnit : ""} thresholds={thresholdsFor(metric)} />
        </div>
    );
}
