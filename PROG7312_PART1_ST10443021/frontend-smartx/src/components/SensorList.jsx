export default function SensorList({ sensors }) {
    return (
        <div className="card">
            <h2>Registered Sensors ({sensors.length})</h2>
            <pre>{JSON.stringify(sensors, null, 2)}</pre>
        </div>
    );
}
