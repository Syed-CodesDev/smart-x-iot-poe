export default function SensorList({ sensors }) {
    return (
        <div className="card">
            <h2>Registered Sensors ({sensors.length})</h2>
            {sensors.map(s => (
                <div key={s.sensorId} className="sub" style={{ marginBottom: 6 }}>
                    <strong>{s.deviceMacAddress}</strong> · {s.deploymentLocation} · {s.attachments?.length ?? 0} attachment(s)
                    {s.attachments?.length > 0 && (
                        <ul className="attachment-list">
                            {s.attachments.map(a => (
                                <li key={a.fileId}>{a.originalFileName} · {a.sizeBytes} bytes · stored as <code>{a.storedFileName}</code></li>
                            ))}
                        </ul>
                    )}
                </div>
            ))}
            <pre>{JSON.stringify(sensors, null, 2)}</pre>
        </div>
    );
}
