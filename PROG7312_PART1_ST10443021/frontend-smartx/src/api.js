import { createStore } from "./state/store.js";

// Base URL of the Smart-X gateway (ASP.NET Core Minimal API).
// Defaults to http://localhost:5080, the port the API uses under `dotnet run`
// (launchSettings.json), Docker and the README. Override with a Vite env var:
//   VITE_API_URL=http://myhost:5080 npm run dev   (Vite, 2026)
export const API = import.meta.env.VITE_API_URL ?? "http://localhost:5080";

// One shared connectivity flag for the whole dashboard. Every request made through
// api() updates it: any HTTP response (even a 4xx/5xx) proves the gateway is reachable,
// while a network failure or timeout marks it offline. The banner, the nav chip and the
// pollers all read this single source of truth, so they can never disagree.
// Not persisted: a page refresh always re-checks the real state.
export const apiStatus = createStore("smartx.api", { online: true, checked: false }, []);

const REQUEST_TIMEOUT_MS = 5000;

function setOnline(online) {
    const cur = apiStatus.get();
    if (cur.online !== online || !cur.checked) apiStatus.set({ online, checked: true });
}

// Small fetch wrapper: JSON in/out, throws on non-2xx so callers can show the
// API-offline state instead of silently swallowing failures (MDN Web Docs, 2026a).
// Pass `form` (a FormData) for multipart uploads.
export async function api(path, { method = "GET", body, form, signal } = {}) {
    // A hung request must not look "online" forever: give up after a few seconds.
    const timeout = AbortSignal.timeout(REQUEST_TIMEOUT_MS);
    const combined = signal && AbortSignal.any ? AbortSignal.any([signal, timeout]) : (signal ?? timeout);

    let res;
    try {
        res = await fetch(`${API}${path}`, {
            method,
            signal: combined,
            headers: body !== undefined ? { "Content-Type": "application/json" } : undefined,
            body: form ?? (body !== undefined ? JSON.stringify(body) : undefined),
        });
    } catch (err) {
        if (signal?.aborted) throw err;          // the caller cancelled (route change): not an outage
        setOnline(false);
        const offline = new Error("Cannot reach the Smart-X API.");
        offline.name = "NetworkError";
        offline.cause = err;
        throw offline;
    }

    setOnline(true);
    if (!res.ok) {
        const text = await res.text().catch(() => "");
        let message = text;
        try { const parsed = JSON.parse(text); if (typeof parsed === "string") message = parsed; } catch { /* plain text */ }
        throw new Error(message || `${method} ${path} failed (${res.status})`);
    }
    const text = await res.text();
    return text ? JSON.parse(text) : null;
}
