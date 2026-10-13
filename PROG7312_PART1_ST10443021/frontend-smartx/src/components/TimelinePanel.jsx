// Chronological reading log, backed by SortedDictionary<TimelineKey,TelemetryLogEntry>
// on the backend, which keeps every entry in timestamp order on insert. Command
// events (overrides and undos) appear here too, so the operator sees cause and effect.
export default function TimelinePanel({ timeline }) {
    return (
        <div className="card">
            <h2>Sorted Event Timeline</h2>
            <p className="sub">SortedDictionary&lt;TimelineKey,TelemetryLogEntry&gt;: newest first, no client-side sorting.</p>
            <div className="history-list">
                {(!timeline || timeline.length === 0) && <p className="sub">No readings yet.</p>}
                {timeline?.map((t, i) => (
                    <div key={i} className={`history-item status-${t.status?.toLowerCase()}`}>
                        <strong>{t.deviceMacAddress}</strong> {t.metricName} = {t.valueDisplay}
                        <div className="sub">{new Date(t.timestampUtc).toLocaleTimeString()} · {t.status}</div>
                    </div>
                ))}
            </div>
        </div>
    );
}
