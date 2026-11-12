// Standard FIFO telemetry queue, backed by Queue<TelemetryIngestRequest> on the
// backend (TelemetryMessageQueue.cs). Devices POST to /api/telemetry; routine
// packets wait here and a background service drains them. To SEE the FIFO order:
// pause the consumer, send a few packets, then press "Process next" and watch the
// OLDEST packet leave first. Queue semantics and hosted consumption are
// documented by Microsoft (2026k; 2026n); see root REFERENCES.md.
export default function TelemetryQueuePanel({ queue, onSend, onPause, onResume, onProcessNext, lastProcessed }) {
    const waiting = queue?.queuedCount ?? 0;
    const paused = queue?.consumerPaused ?? false;

    const capacity = queue?.maxDepth ?? 10000;

    return (
        <div className="card">
            <h2>Telemetry FIFO Queue</h2>
            <p className="sub">Queue&lt;T&gt;: routine packets are processed strictly in arrival order by a background consumer.</p>

            <p className="sub" role="status">
                {waiting.toLocaleString()} / {capacity.toLocaleString()} packets waiting · {paused ? "Consumer paused" : "Background consumer running"}.
                {waiting >= capacity && " Queue full: routine packets are rejected until space is available."}
            </p>
            <progress aria-label="Telemetry FIFO capacity used" value={waiting} max={capacity} style={{ width: "100%" }} />
            <div className="row">
                <button className="secondary" onClick={() => onSend(1)}>Send 1 packet</button>
                <button className="secondary" onClick={() => onSend(25)}>Send 25</button>
                <button className="secondary" onClick={() => onSend(1000)}>Load test 1,000</button>
            </div>
            <div className="row">
                {paused
                    ? <button onClick={onResume}>Resume consumer</button>
                    : <button className="secondary" onClick={onPause}>Pause consumer</button>}
                <button onClick={onProcessNext} disabled={waiting === 0}>Process next ({waiting} waiting)</button>
            </div>

            <div className="history-list" style={{ maxHeight: 160 }}>
                {waiting === 0 && <p className="sub" style={{ margin: 0 }}>Queue empty{paused ? "" : " (the consumer is draining it as packets arrive)"}.</p>}
                {queue?.snapshot?.map((p, i) => (
                    <div key={i} className="history-item">
                        <strong>#{i + 1}</strong> {p.deviceMacAddress} · {p.metricName}
                    </div>
                ))}
                {waiting > (queue?.snapshot?.length ?? 0) && <p className="sub" style={{ margin: 0 }}>…and {waiting - queue.snapshot.length} more.</p>}
            </div>

            {lastProcessed?.processed && (
                <p className="sub" style={{ marginTop: 10 }}>
                    Last processed (oldest first): <strong>{lastProcessed.device?.macAddress}</strong> {lastProcessed.packet}, status {lastProcessed.status}.
                </p>
            )}
        </div>
    );
}
