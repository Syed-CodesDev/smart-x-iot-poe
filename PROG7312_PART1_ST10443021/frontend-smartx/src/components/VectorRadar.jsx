// --- Power Flow Vector Anomaly Radar --------------------------------------
// The dynamic dashboard engagement feature: live node vectors whose length
// and colour encode load/deviation, with anomalous branches pulsing red so
// they can be spotted and triaged at a glance instead of scanning a table.
export default function VectorRadar({ nodes }) {
    const size = 420, cx = size / 2, cy = size / 2, maxR = 150;
    const colorFor = (status) =>
        status === "anomaly" ? "var(--bad)" : status === "warning" ? "var(--warn)" : "var(--good)";

    return (
        <svg width={size} height={size} viewBox={`0 0 ${size} ${size}`}>
            {[0.25, 0.5, 0.75, 1].map((f, i) => (
                <circle key={i} cx={cx} cy={cy} r={maxR * f} fill="none" stroke="#243252" strokeWidth="1" />
            ))}
            {nodes.map((n, i) => {
                const angle = (2 * Math.PI * i) / nodes.length - Math.PI / 2;
                const r = maxR * n.magnitude;
                const x = cx + r * Math.cos(angle);
                const y = cy + r * Math.sin(angle);
                const lx = cx + (maxR + 26) * Math.cos(angle);
                const ly = cy + (maxR + 26) * Math.sin(angle);
                const color = colorFor(n.status);
                return (
                    <g key={n.node}>
                        <line x1={cx} y1={cy} x2={x} y2={y} stroke={color} strokeWidth={n.status === "anomaly" ? 4 : 3} strokeLinecap="round">
                            {n.status === "anomaly" && <animate attributeName="stroke-opacity" values="1;0.35;1" dur="0.9s" repeatCount="indefinite" />}
                        </line>
                        <circle cx={x} cy={y} r={n.status === "anomaly" ? 7 : 5.5} fill={color} stroke="#0b1220" strokeWidth="1.5" />
                        <text x={lx} y={ly} fill="#93a1bd" fontSize="10.5" textAnchor="middle" dominantBaseline="middle">{n.node}</text>
                    </g>
                );
            })}
            <circle cx={cx} cy={cy} r="4" fill="#e7ecf5" />
        </svg>
    );
}
