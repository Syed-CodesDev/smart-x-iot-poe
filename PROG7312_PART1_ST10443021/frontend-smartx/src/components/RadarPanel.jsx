import VectorRadar from "./VectorRadar.jsx";

export default function RadarPanel({ radar, ackedThisTick, onAcknowledge }) {
    return (
        <div className="card">
            <h2>Power Flow &amp; Vector Anomaly Radar</h2>
            <p className="sub">Live node vectors — length &amp; colour encode load / deviation. Red vectors pulse to isolate the failing branch.</p>
            <div className="radar-wrap">
                <VectorRadar nodes={radar} />
                <div className="legend">
                    <span><span className="dot" style={{ background: "var(--good)" }}></span>Normal</span>
                    <span><span className="dot" style={{ background: "var(--warn)" }}></span>Warning</span>
                    <span><span className="dot" style={{ background: "var(--bad)" }}></span>Anomaly</span>
                </div>
            </div>
            <div className="anomaly-list">
                {radar.map(n => (
                    <div key={n.node} className={`anomaly-item ${n.status}`}>
                        <span>{n.node} — {n.status} ({n.magnitude})</span>
                        {n.status !== "normal" && (
                            <button className="ack-btn" onClick={() => onAcknowledge(n.node)} disabled={!!ackedThisTick[n.node]}>
                                {ackedThisTick[n.node] ? "Acked ✓" : "Acknowledge"}
                            </button>
                        )}
                    </div>
                ))}
            </div>
        </div>
    );
}
