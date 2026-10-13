// Base URL of the Smart-X gateway (ASP.NET Core Minimal API).
// Defaults to http://localhost:5080, the port the API uses under `dotnet run`
// (launchSettings.json), Docker and the README. Override with a Vite env var:
//   VITE_API_URL=http://myhost:5080 npm run dev   (Vite, 2026)
export const API = import.meta.env.VITE_API_URL ?? "http://localhost:5080";

// Small fetch wrapper: JSON in/out, throws on non-2xx so callers can show the
// API-offline state instead of silently swallowing failures (MDN Web Docs, 2026a).
export async function api(path, { method = "GET", body, signal } = {}) {
    const res = await fetch(`${API}${path}`, {
        method,
        signal,
        headers: body !== undefined ? { "Content-Type": "application/json" } : undefined,
        body: body !== undefined ? JSON.stringify(body) : undefined,
    });
    if (!res.ok) {
        const text = await res.text().catch(() => "");
        throw new Error(text || `${method} ${path} failed (${res.status})`);
    }
    const text = await res.text();
    return text ? JSON.parse(text) : null;
}
