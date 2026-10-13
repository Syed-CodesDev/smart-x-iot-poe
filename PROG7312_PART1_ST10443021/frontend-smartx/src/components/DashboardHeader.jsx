export default function DashboardHeader({ streak }) {
    return (
        <header>
            <div>
                <h1>Smart-X: IoT Mesh Telemetry &amp; Command Orchestrator</h1>
                <div className="tag">Micro-grid inverters, battery banks and hydroponic nodes on one gateway</div>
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
