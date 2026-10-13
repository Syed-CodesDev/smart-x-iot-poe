// Live pipeline counters from GET /api/dashboard (TelemetryPipeline.Stats()).
// "Critical bypass" counts packets that skipped the FIFO Queue<T> and went
// straight to the registry + PriorityQueue alert.
function Stat({ label, value, tone }) {
    return (
        <div className={`stat ${tone ?? ""}`}>
            <div className="stat-value">{value}</div>
            <div className="stat-label">{label}</div>
        </div>
    );
}

export default function StatsStrip({ stats, totalDevices, paused }) {
    if (!stats) return null;
    return (
        <div className="stats-strip">
            <Stat label="Devices" value={totalDevices} />
            <Stat label="Packets ingested" value={stats.ingested} />
            <Stat label="Processed" value={stats.processed} />
            <Stat label="FIFO backlog" value={stats.queueDepth} tone={stats.queueDepth > 0 ? "warn" : ""} />
            <Stat label="Critical bypass" value={stats.criticalBypassed} tone={stats.criticalBypassed > 0 ? "bad" : ""} />
            <Stat label="Alerts waiting" value={stats.pendingAlerts} tone={stats.pendingAlerts > 0 ? "bad" : ""} />
            <Stat label="Duplicate alerts blocked" value={stats.alertsSuppressed} />
            <Stat label="Consumer" value={paused ? "PAUSED" : "running"} tone={paused ? "warn" : "good"} />
        </div>
    );
}
