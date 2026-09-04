export default function AdvancedMechanicsPanel({
    batchResult,
    validationResult,
    powerResult,
    onSeedBatch,
    onValidateTree,
    onGetPowerAggregate,
}) {
    return (
        <div className="card">
            <h2>Advanced C# Mechanics — Live Demo</h2>
            <p className="sub">Calls endpoints backed by TelemetryPacket&lt;T&gt;, operator overloading, jagged arrays and recursion.</p>
            <div className="row">
                <button className="secondary" onClick={onSeedBatch}>Seed jagged-array voltage batch</button>
                <button className="secondary" onClick={onValidateTree}>Run recursive tree validation</button>
                <button className="secondary" onClick={onGetPowerAggregate}>Aggregate phase loads (operators)</button>
            </div>
            {batchResult && <pre>{JSON.stringify(batchResult, null, 2)}</pre>}
            {validationResult && <pre>{JSON.stringify(validationResult, null, 2)}</pre>}
            {powerResult && <pre>{JSON.stringify(powerResult, null, 2)}</pre>}
        </div>
    );
}
