// Alert priority queue, backed by PriorityQueue<TelemetryAlert,(int,long)>
// (CriticalAlertQueue.cs). The ingestion pipeline raises Critical alerts
// automatically (power spike, moisture drop, breaker trip) and they jump to the
// front regardless of arrival order. "Process next" always takes the most urgent.
export default function PriorityAlertPanel({ alerts, onRaise, onProcessNext, onInjectFault, raiseForm, setRaiseForm, deviceOptions }) {
    return (
        <div className="card">
            <h2>Critical Alert Priority Queue</h2>
            <p className="sub">PriorityQueue: Critical alerts bypass the FIFO queue. Equal severities are handled first-come-first-served.</p>

            <div className="row">
                <select value={raiseForm.deviceMacAddress} onChange={e => setRaiseForm({ ...raiseForm, deviceMacAddress: e.target.value })}>
                    <option value="">Device…</option>
                    {deviceOptions.map(d => <option key={d.macAddress} value={d.macAddress}>{d.deploymentLocation} ({d.macAddress})</option>)}
                </select>
                <select value={raiseForm.severity} onChange={e => setRaiseForm({ ...raiseForm, severity: e.target.value })}>
                    <option>Critical</option>
                    <option>High</option>
                    <option>Medium</option>
                    <option>Low</option>
                </select>
            </div>
            <input
                value={raiseForm.message}
                onChange={e => setRaiseForm({ ...raiseForm, message: e.target.value })}
                placeholder="e.g. Moisture sensor B critical drop"
            />
            <div className="row">
                <button onClick={onRaise} disabled={!raiseForm.deviceMacAddress}>Raise manual alert</button>
                <button className="secondary" onClick={() => onInjectFault(raiseForm.deviceMacAddress)}>
                    Inject device fault{raiseForm.deviceMacAddress ? "" : " (random)"}
                </button>
            </div>
            <button className="secondary" onClick={onProcessNext} disabled={!alerts || alerts.count === 0}>
                Process most urgent ({alerts?.count ?? 0} queued)
            </button>

            <div className="history-list">
                {alerts?.orderedByPriority?.length === 0 && <p className="sub" style={{ margin: 0 }}>No alerts waiting.</p>}
                {alerts?.orderedByPriority?.map(a => (
                    <div key={a.alertId} className={`history-item severity-${a.severity?.toLowerCase()}`}>
                        <span className="rec-badge">{a.severity} · {a.source}</span>
                        <div><strong>{a.deviceMacAddress}</strong>: {a.message || "(no message)"}</div>
                    </div>
                ))}
            </div>

            {alerts?.recentlyProcessed?.length > 0 && (
                <>
                    <label>Recently processed</label>
                    <div className="history-list" style={{ maxHeight: 110 }}>
                        {alerts.recentlyProcessed.map(a => (
                            <div key={a.alertId} className="history-item processed">
                                {a.severity} · {a.deviceMacAddress}: {a.message || "(no message)"}
                            </div>
                        ))}
                    </div>
                </>
            )}
        </div>
    );
}
