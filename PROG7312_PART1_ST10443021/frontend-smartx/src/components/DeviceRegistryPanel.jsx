// Live device cache, backed by the backend's Dictionary<string,DeviceState> (O(1)
// lookup by MAC). Filters are sent to the server on every refresh, so a search
// stays applied while the dashboard keeps updating. The "Search" button (or
// Enter) additionally records the query so the recommendation engine can learn
// from it.
export default function DeviceRegistryPanel({
    devices, totalDevices, filters, setFilters, onSearch, onClear, onSeed, onReportDisconnect, disconnectedMacs, loading = false,
}) {
    const filtered = filters.category || filters.status || filters.query;
    return (
        <div className="card">
            <h2>Live Device Registry</h2>
            <p className="sub">Dictionary-backed O(1) device cache. Filter by category or alert state, or search by MAC, location or metric.</p>

            <div className="row">
                <div>
                    <label>Category</label>
                    <select value={filters.category} onChange={e => setFilters({ ...filters, category: e.target.value })}>
                        <option value="">Any</option>
                        <option>Environmental</option>
                        <option>PowerConsumption</option>
                        <option>Actuator</option>
                        <option>BatteryManagement</option>
                    </select>
                </div>
                <div>
                    <label>Alert state</label>
                    <select value={filters.status} onChange={e => setFilters({ ...filters, status: e.target.value })}>
                        <option value="">Any</option>
                        <option>Normal</option>
                        <option>Warning</option>
                        <option>Anomaly</option>
                        <option>Disconnected</option>
                    </select>
                </div>
            </div>
            <label>Search (MAC, location or metric)</label>
            <input
                value={filters.query}
                onChange={e => setFilters({ ...filters, query: e.target.value })}
                onKeyDown={e => { if (e.key === "Enter") onSearch(); }}
                placeholder="e.g. Pump A"
            />
            <div className="row">
                <button onClick={onSearch}>Search</button>
                <button className="secondary" onClick={onClear} disabled={!filtered}>Clear filters</button>
                <button className="secondary" onClick={onSeed}>Seed mock devices</button>
            </div>

            <p className="sub" style={{ margin: "10px 0 0" }}>{loading ? "Loading devices…" : `Showing ${devices.length} of ${totalDevices} devices${filtered ? " (filtered)" : ""}.`}</p>
            <div className="device-list">
                {!loading && totalDevices === 0 && <p className="sub">No devices yet. Click "Seed mock devices", run the device simulator, or register a sensor on the Ingestion pillar.</p>}
                {!loading && totalDevices > 0 && devices.length === 0 && <p className="sub">No devices match these filters.</p>}
                {devices.map(d => (
                    <div key={d.macAddress} className={`device-row status-${d.status?.toLowerCase()}`}>
                        <div>
                            <strong>{d.deploymentLocation}</strong> <span className="mac">{d.macAddress}</span>
                            <div className="sub">{d.category} · {d.lastMetricName} = {d.lastValueDisplay}</div>
                            {Object.entries(d.activeOverrides ?? {}).length > 0 && (
                                <div className="chips">
                                    {Object.entries(d.activeOverrides).map(([k, v]) => <span key={k} className="chip">{k}: {v}</span>)}
                                </div>
                            )}
                        </div>
                        <div className="device-row-actions">
                            <span className={`status-pill status-${d.status?.toLowerCase()}`}>{d.status}</span>
                            {!disconnectedMacs.includes(d.macAddress) && (
                                <button className="secondary small-btn" onClick={() => onReportDisconnect(d.macAddress)}>Flag disconnect</button>
                            )}
                        </div>
                    </div>
                ))}
            </div>
        </div>
    );
}
