import { useEffect } from "react";
import { apiStatus } from "../api.js";

// Runs `fn(signal)` immediately, then every `intervalMs` while the calling component is mounted.
// - Each run gets an AbortSignal; it is aborted on cleanup (route change, filter change), so a
//   slow, stale response can never overwrite newer state and a page the user has left stops
//   polling completely (verify: Network tab on /ingestion shows no dashboard or timeline calls).
// - A run is skipped while the previous one is still in flight, so a slow API can never cause
//   requests to pile up.
// - Polling is skipped while the browser tab is hidden and resumes the moment it is visible.
// - While the API is offline, pollers go quiet (no error spam) and fire again immediately when
//   the connection returns. Only the lightweight health check (`whenOffline: true`) keeps probing.
export function usePolling(fn, intervalMs, { enabled = true, whenOffline = false } = {}) {
    useEffect(() => {
        if (!enabled) return undefined;
        const controller = new AbortController();
        let inFlight = false;

        const run = async () => {
            if (document.hidden || inFlight) return;
            if (!whenOffline && !apiStatus.get().online) return;
            inFlight = true;
            try {
                await fn(controller.signal);
            } catch { /* callers report their own errors */ } finally {
                inFlight = false;
            }
        };

        run();
        const id = setInterval(run, intervalMs);
        const onVisible = () => { if (!document.hidden) run(); };
        document.addEventListener("visibilitychange", onVisible);
        let wasOnline = apiStatus.get().online;
        const unsubscribe = apiStatus.subscribe(() => {
            const nowOnline = apiStatus.get().online;
            if (nowOnline && !wasOnline) run();      // reconnect: refresh straight away, do not wait for the next tick
            wasOnline = nowOnline;
        });

        return () => {
            controller.abort();
            clearInterval(id);
            document.removeEventListener("visibilitychange", onVisible);
            unsubscribe();
        };
    }, [fn, intervalMs, enabled, whenOffline]);
}
