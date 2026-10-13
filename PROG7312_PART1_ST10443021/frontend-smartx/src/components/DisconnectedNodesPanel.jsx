// Currently-disconnected node tracker, backed by HashSet<string> on the backend
// (DeviceRegistryService.cs). HashSet.Add returns false for a MAC already present,
// which is what stops duplicate disconnect alerts for the same sensor from
// stacking up. Nodes also land here automatically when they miss their heartbeat.
// "Mark reconnected" clears the flag AND restores the device status.
export default function DisconnectedNodesPanel({ disconnectedMacs, onReconnect, lastDisconnectMessage }) {
    return (
        <div className="card">
            <h2>Disconnected / Error Nodes</h2>
            <p className="sub">HashSet&lt;string&gt;: duplicate disconnect reports for the same MAC are suppressed. Silent nodes are added automatically.</p>
            {lastDisconnectMessage && <p className="sub">{lastDisconnectMessage}</p>}
            {disconnectedMacs.length === 0 && <p className="sub">No disconnected nodes currently flagged.</p>}
            <div className="history-list">
                {disconnectedMacs.map(mac => (
                    <div key={mac} className="history-item severity-critical node-row">
                        <strong>{mac}</strong>
                        <button className="secondary small-btn" onClick={() => onReconnect(mac)}>Mark reconnected</button>
                    </div>
                ))}
            </div>
        </div>
    );
}
