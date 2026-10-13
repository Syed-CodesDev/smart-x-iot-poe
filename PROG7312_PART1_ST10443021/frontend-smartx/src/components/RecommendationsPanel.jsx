// Predictive Action and Recommendation Engine output (ActionRecommendationEngine.cs).
// Three kinds, ranked together by a priority queue on the server:
//  - Automated Insight: devices already Warning / Anomaly / Disconnected.
//  - Trend Forecast: a least-squares fit of the recent readings projects when a
//    metric will cross its critical limit, before it actually does.
//  - Suggested Action: a learned (Markov-style) pattern, e.g. a moisture alert is
//    usually followed by searching "pump a" and running TogglePump on Pump A.
// "Apply" pre-fills the console or search; it never runs a command by itself.
const BADGE = {
    AutomatedInsight: ["Automated Insight", "insight"],
    TrendForecast: ["Trend Forecast", "forecast"],
    PatternBased: ["Suggested Action", "pattern"],
};

export default function RecommendationsPanel({ recommendations, onApply, onTrainDemo }) {
    return (
        <div className="card">
            <h2>Suggested Actions &amp; Automated Insights</h2>
            <p className="sub">Predictive engine: learned patterns, trend forecasts and live anomaly flags, ranked by urgency and confidence.</p>
            <button className="secondary" onClick={onTrainDemo} style={{ marginTop: 0 }}>
                Demo: learn "moisture alert → Pump A"
            </button>

            {(!recommendations || recommendations.length === 0) && (
                <p className="sub" style={{ marginTop: 10 }}>No suggestions yet. Seed devices, run the simulator, or train the demo pattern.</p>
            )}
            <div className="history-list">
                {recommendations?.map((r, i) => {
                    const [label, css] = BADGE[r.kind] ?? ["Insight", "insight"];
                    return (
                        <div key={i} className={`history-item rec-${css}`}>
                            <span className="rec-badge">{label} · {(r.confidence * 100).toFixed(0)}% confidence</span>
                            <div><strong>{r.title}</strong></div>
                            <div className="sub">{r.detail}</div>
                            {r.actionType !== "None" && (
                                <button className="secondary small-btn" style={{ marginTop: 6 }} onClick={() => onApply(r)}>
                                    {r.actionType === "Search" ? "Search this" : r.actionType === "Command" ? "Prefill command" : "Show device"}
                                </button>
                            )}
                        </div>
                    );
                })}
            </div>
        </div>
    );
}
