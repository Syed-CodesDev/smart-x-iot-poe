// Dependency-free SVG line chart for the sorted timeline (MDN Web Docs, 2026b).
// Receives points already in chronological order from the server's
// SortedDictionary, so no client-side sorting is needed. Dashed guide lines
// show the warning (amber) and critical (red) thresholds when they fall inside
// the plotted range.
export default function LineChart({ points, unit = "", thresholds = {}, height = 220 }) {
    const W = 640, H = height, padL = 46, padR = 12, padT = 12, padB = 26;

    if (!points || points.length < 2) {
        return <p className="sub" style={{ margin: "14px 0 0" }}>Waiting for at least two numeric readings…</p>;
    }

    const values = points.map((p) => p.v);
    const guides = [
        ["critLow", "var(--bad)"], ["warnLow", "var(--warn)"], ["warnHigh", "var(--warn)"], ["critHigh", "var(--bad)"],
    ].filter(([k]) => thresholds[k] !== undefined);

    let min = Math.min(...values), max = Math.max(...values);
    for (const [k] of guides) {
        const g = thresholds[k];
        if (g >= min - (max - min) * 0.5 && g <= max + (max - min) * 0.5) { min = Math.min(min, g); max = Math.max(max, g); }
    }
    if (max - min < 1e-6) { max += 1; min -= 1; }
    const span = max - min;
    min -= span * 0.08; max += span * 0.08;

    const t0 = points[0].t, t1 = points[points.length - 1].t;
    const tSpan = Math.max(t1 - t0, 1);
    const x = (t) => padL + ((t - t0) / tSpan) * (W - padL - padR);
    const y = (v) => padT + (1 - (v - min) / (max - min)) * (H - padT - padB);

    const line = points.map((p, i) => `${i === 0 ? "M" : "L"}${x(p.t).toFixed(1)},${y(p.v).toFixed(1)}`).join(" ");
    const area = `${line} L${x(t1).toFixed(1)},${H - padB} L${x(t0).toFixed(1)},${H - padB} Z`;
    const ticks = [0, 0.25, 0.5, 0.75, 1].map((f) => min + f * (max - min));
    const last = points[points.length - 1];
    const fmt = (v) => (Math.abs(v) >= 100 ? v.toFixed(0) : v.toFixed(1));
    const time = (t) => new Date(t).toLocaleTimeString([], { hour: "2-digit", minute: "2-digit", second: "2-digit" });

    return (
        <svg viewBox={`0 0 ${W} ${H}`} className="line-chart" role="img" aria-label="Sensor value over time">
            {ticks.map((v, i) => (
                <g key={i}>
                    <line x1={padL} x2={W - padR} y1={y(v)} y2={y(v)} stroke="#243252" strokeWidth="1" />
                    <text x={padL - 6} y={y(v) + 3} textAnchor="end" fontSize="10" fill="#93a1bd">{fmt(v)}</text>
                </g>
            ))}
            {guides.map(([k, color]) => (
                <g key={k}>
                    <line x1={padL} x2={W - padR} y1={y(thresholds[k])} y2={y(thresholds[k])} stroke={color} strokeDasharray="5 4" strokeWidth="1.2" />
                    <text x={W - padR} y={y(thresholds[k]) - 3} textAnchor="end" fontSize="9.5" fill={color}>{k.startsWith("crit") ? "critical" : "warning"} {thresholds[k]}{unit}</text>
                </g>
            ))}
            <path d={area} fill="var(--accent)" opacity="0.12" />
            <path d={line} fill="none" stroke="var(--accent)" strokeWidth="2" strokeLinejoin="round" />
            <circle cx={x(last.t)} cy={y(last.v)} r="4" fill="var(--accent)" />
            <text x={Math.min(x(last.t), W - padR - 2)} y={Math.max(y(last.v) - 8, 10)} textAnchor="end" fontSize="11" fontWeight="700" fill="#e7ecf5">{fmt(last.v)}{unit}</text>
            <text x={padL} y={H - 8} fontSize="10" fill="#93a1bd">{time(t0)}</text>
            <text x={W - padR} y={H - 8} textAnchor="end" fontSize="10" fill="#93a1bd">{time(t1)}</text>
        </svg>
    );
}
