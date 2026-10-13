export default function SensorRegistrationForm({ form, setForm, onSubmit }) {
    return (
        <div className="card">
            <h2>Register Sensor / Inverter Node</h2>
            <p className="sub">Device MAC, deployment location and category. Registered sensors also appear in the live device registry on the Command Stream page.</p>
            <form onSubmit={onSubmit}>
                <label>Device MAC Address</label>
                <input required value={form.deviceMacAddress} onChange={e => setForm({ ...form, deviceMacAddress: e.target.value })} placeholder="AA:BB:CC:DD:EE:FF" />
                <label>Deployment Location</label>
                <input required value={form.deploymentLocation} onChange={e => setForm({ ...form, deploymentLocation: e.target.value })} placeholder="Sub-Zone B / Inverter Array 01" />
                <label>Sensor Category</label>
                <select value={form.category} onChange={e => setForm({ ...form, category: e.target.value })}>
                    <option>Environmental</option>
                    <option>PowerConsumption</option>
                    <option>Actuator</option>
                    <option>BatteryManagement</option>
                </select>
                <button type="submit">Register Sensor</button>
            </form>
        </div>
    );
}
