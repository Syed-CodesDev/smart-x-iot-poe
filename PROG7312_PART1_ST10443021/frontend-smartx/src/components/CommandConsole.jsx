// Manual override console. Each command is pushed onto the backend's
// Stack<OverrideCommand> together with a snapshot of the device's previous
// override state. Undo pops the newest command and restores that snapshot, so
// the "Overrides" chips on the device list really revert (LIFO).
// LIFO collection semantics: Microsoft (2026g); see root REFERENCES.md.
export default function CommandConsole({ deviceOptions, form, setForm, onIssue, onUndo, history, undoMessage }) {
    return (
        <div className="card" id="override-console">
            <h2>Manual Override Console</h2>
            <p className="sub">Stack&lt;OverrideCommand&gt;: issue an override, then Undo reverts the most recent one first.</p>

            <label>Target Device</label>
            <select value={form.deviceMacAddress} onChange={e => setForm({ ...form, deviceMacAddress: e.target.value })}>
                <option value="">Select a device…</option>
                {deviceOptions.map(d => <option key={d.macAddress} value={d.macAddress}>{d.deploymentLocation} ({d.macAddress})</option>)}
                <option value="*">* All devices (emergency)</option>
            </select>

            <label>Command</label>
            <select value={form.type} onChange={e => setForm({ ...form, type: e.target.value })}>
                <option>TogglePump</option>
                <option>ToggleRelay</option>
                <option>SetValveState</option>
                <option>EmergencyShutdownAll</option>
            </select>

            <label>Parameter (optional, e.g. valve position)</label>
            <input value={form.parameter} onChange={e => setForm({ ...form, parameter: e.target.value })} placeholder="e.g. Closed" />

            <div className="row">
                <button onClick={onIssue} disabled={!form.deviceMacAddress}>Issue Override</button>
                <button className="secondary" onClick={onUndo} disabled={!history || history.count === 0}>Undo Last ({history?.count ?? 0})</button>
            </div>
            {undoMessage && <p className="sub" style={{ marginTop: 10 }}>{undoMessage}</p>}

            <div className="history-list">
                {history?.mostRecentFirst?.map((c, i) => (
                    <div key={c.commandId} className={`history-item ${i === 0 ? "top-of-stack" : ""}`}>
                        {i === 0 && <span className="rec-badge">Next to undo</span>}
                        <div><strong>{c.type}</strong> → {c.deviceMacAddress} {c.parameter ? `(${c.parameter})` : ""}</div>
                        <details style={{ marginTop: 8 }}>
                            <summary>Undo snapshots ({c.snapshots?.length ?? 0} devices)</summary>
                            {c.snapshots?.map(snapshot => (
                                <div key={snapshot.macAddress} className="sub" style={{ padding: "6px 0", overflowWrap: "anywhere" }}>
                                    <strong>{snapshot.macAddress}</strong>: {Object.entries(snapshot.overrides).map(([key, value]) => `${key}=${value}`).join(", ") || "No overrides before this command"}
                                </div>
                            ))}
                        </details>
                        <div className="sub">{new Date(c.issuedUtc).toLocaleTimeString()} · now: {c.appliedStateDescription} · undo restores: {c.previousStateDescription}</div>
                    </div>
                ))}
            </div>
        </div>
    );
}
