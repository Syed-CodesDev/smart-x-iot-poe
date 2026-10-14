export default function FileUploadCard({ sensors, uploadSensorId, setUploadSensorId, fileRef, onUpload }) {
    return (
        <div className="card">
            <h2>Attach Deployment Photo / Log</h2>
            <p className="sub">Encrypted (AES) multipart upload, linked to a registered sensor.</p>
            <label>Sensor</label>
            <select value={uploadSensorId} onChange={e => setUploadSensorId(e.target.value)}>
                <option value="">Select a sensor…</option>
                {sensors.map(s => (
                    <option key={s.sensorId} value={s.sensorId}>
                        {s.deviceMacAddress} — {s.deploymentLocation} ({s.attachments?.length ?? 0} attached)
                    </option>
                ))}
            </select>
            <label>File (.json, .log, .txt, .jpg, .png)</label>
            <input type="file" ref={fileRef} />
            <button onClick={onUpload}>Upload &amp; Encrypt</button>
            <small className="hint">Max 10MB. Stored under wwwroot/uploads as AES ciphertext.</small>
        </div>
    );
}
