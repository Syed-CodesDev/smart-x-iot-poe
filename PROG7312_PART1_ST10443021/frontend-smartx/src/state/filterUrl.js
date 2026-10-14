// Keeps the Command Stream filters in the page address, e.g.
//   /command-stream?category=Actuator&status=Anomaly&q=pump%20a
// The address survives F5, a duplicated tab, a bookmark and Back/Forward, so the filters
// no longer depend on sessionStorage alone. Values are validated because the API rejects
// unknown enum names with a 400.
const CATEGORIES = ["Environmental", "PowerConsumption", "Actuator", "BatteryManagement"];
const STATUSES = ["Normal", "Warning", "Anomaly", "Disconnected"];

export function filtersFromSearch(search) {
    const p = new URLSearchParams(search);
    if (!["category", "status", "q"].some((k) => p.has(k))) return null;
    const category = p.get("category") ?? "";
    const status = p.get("status") ?? "";
    return {
        category: CATEGORIES.includes(category) ? category : "",
        status: STATUSES.includes(status) ? status : "",
        query: p.get("q") ?? "",
    };
}

export function searchFromFilters(f) {
    const p = new URLSearchParams();
    if (f.category) p.set("category", f.category);
    if (f.status) p.set("status", f.status);
    if (f.query?.trim()) p.set("q", f.query.trim());
    return p.toString();
}
