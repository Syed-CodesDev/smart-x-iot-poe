// Renders the 3-pillar landing menu returned by GET /api/pillars:
// Pillar 1 (Sensor Ingestion & Telemetry) is active in this Part 1 POE;
// Pillars 2 and 3 are shown disabled, to be enabled in later POE parts.
export default function PillarStrip({ pillars }) {
    return (
        <div className="pillars">
            {pillars.map(p => (
                <div key={p.id} className={`pillar ${p.active ? "active" : "disabled"}`}>
                    {p.title} {p.active ? "" : "· locked (later PoE part)"}
                </div>
            ))}
        </div>
    );
}
