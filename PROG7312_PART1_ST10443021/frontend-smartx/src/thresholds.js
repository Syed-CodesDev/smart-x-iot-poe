// Safe-operating bands drawn on the timeline chart. These mirror MetricProfiles
// in Services/ReadingClassifier.cs on the server, which is the source of truth
// for classification; the client copy is for drawing guide lines only.
const PROFILES = {
    moisture: { warnLow: 30, critLow: 20 },
    soc: { warnLow: 25, critLow: 15 },
    battery: { warnLow: 25, critLow: 15 },
    temp: { warnHigh: 45, critHigh: 60 },
    voltage: { warnLow: 223, critLow: 215, warnHigh: 237, critHigh: 245 },
    watt: { warnHigh: 3000, critHigh: 3500 },
};

export function thresholdsFor(metricName = "") {
    const m = metricName.toLowerCase();
    const key = Object.keys(PROFILES).find((k) => m.includes(k));
    return key ? PROFILES[key] : {};
}
