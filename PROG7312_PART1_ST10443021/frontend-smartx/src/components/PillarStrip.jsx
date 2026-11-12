// Shared pillar labels returned by GET /api/pillars; all three modules are active.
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
