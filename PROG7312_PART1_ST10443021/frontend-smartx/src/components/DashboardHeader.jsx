export default function DashboardHeader({ streak }) {
    return (
        <header>
            <div>
                <h1>Smart-X: Micro-Grid Clean Energy &amp; Telemetry Orchestrator</h1>
                <div className="tag">Off-Grid Solar Inverter &amp; Lithium Battery Bank Management Gateway</div>
            </div>
            <div className="streak">
                <div>
                    <div style={{ fontSize: 11, color: "var(--muted)" }}>Clean Grid Streak</div>
                    <div className="num">{streak}</div>
                </div>
            </div>
        </header>
    );
}
