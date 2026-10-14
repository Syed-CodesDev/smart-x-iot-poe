import { useCallback, useState } from "react";
import { api } from "../api.js";
import { usePolling } from "../hooks/usePolling.js";
import { thresholdsFor } from "../thresholds.js";
import LineChart from "./LineChart.jsx";

// Timeline graph. The points come from GET /api/devices/timeline, which reads the
// backend's SortedDictionary<TimelineKey,TelemetryLogEntry> in ascending key order,
// so the series arrives already chronological and can be plotted as-is.
//
// EVERY device in the registry is selectable, including a sensor that was just registered on
// the Ingestion page and has not reported yet (previously such devices were filtered out of the
// list). A device with no readings shows an explanation instead of a chart, and its graph
// starts drawing by itself as soon as its first two numeric readings arrive.
const hasReadings = (d) => Boolean(d?.lastMetricName) && d.lastMetricName !== "—";

export default function TimelineChartPanel({ deviceOptions, chart, setChart }) {
    const [points, setPoints] = useState([]);

    const options = deviceOptions ?? [];
    const selected = options.find((d) => d.macAddress === chart.mac) ?? options[0];
    const mac = selected?.macAddress;
    const metric = hasReadings(selected) ? selected.lastMetricName : "";

    const load = useCallback(async (signal) => {
        if (!mac || !metric) { setPoints([]); return; }
        try {
            const q = new URLSearchParams({ mac, metric, take: "120", ascending: "true", numericOnly: "true" });
            const rows = await api(`/api/devices/timeline?${q}`, { signal });
            setPoints(rows.filter((r) => r.numericValue !== null).map((r) => ({ t: new Date(r.timestampUtc).getTime(), v: r.numericValue })));
        } catch { /* offline or cancelled: keep the last plotted points */ }
    }, [mac, metric]);
    usePolling(load, 2000);

    return (
        <div className="card">
            <h2>Sensor Timeline Graph</h2>
            <p className="sub">Values from the backend SortedDictionary, already in timestamp order. Dashed lines are the warning / critical limits.</p>
            <label>Device ({options.length})</label>
            <select value={mac ?? ""} onChange={(e) => setChart({ mac: e.target.value, metric: "" })}>
                {options.length === 0 && <option value="">No devices yet</option>}
                {options.map((d) => (
                    <option key={d.macAddress} value={d.macAddress}>
                        {d.deploymentLocation} · {hasReadings(d) ? d.lastMetricName : "no readings yet"}
                    </option>
                ))}
            </select>
            {selected && !metric ? (
                <p className="sub" style={{ margin: "14px 0 0" }}>
                    {selected.deploymentLocation} is registered but has not reported any telemetry yet. Send readings for MAC {selected.macAddress}
                    {" "}(POST /api/telemetry, or the device simulator) and the graph will start plotting automatically.
                </p>
            ) : (
                <LineChart points={points} unit={selected?.lastUnit && selected.lastUnit !== "bool" ? selected.lastUnit : ""} thresholds={thresholdsFor(metric)} />
            )}
        </div>
    );
}
