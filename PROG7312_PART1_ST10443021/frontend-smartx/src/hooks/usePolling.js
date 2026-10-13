import { useEffect } from "react";

// Runs `fn(signal)` immediately, then every `intervalMs` while `enabled`.
// - Each run gets an AbortSignal; it is aborted on cleanup (route change,
//   filter change), so a slow, stale response can never overwrite newer state.
// - Polling is skipped while the browser tab is hidden, saving requests.
// Because pages only poll while mounted, a page the user has navigated away
// from no longer polls in the background (marking-report fix).
export function usePolling(fn, intervalMs, enabled = true) {
    useEffect(() => {
        if (!enabled) return undefined;
        const controller = new AbortController();
        const run = () => {
            if (document.hidden) return;
            Promise.resolve(fn(controller.signal)).catch(() => { });
        };
        run();
        const id = setInterval(run, intervalMs);
        return () => {
            controller.abort();
            clearInterval(id);
        };
    }, [fn, intervalMs, enabled]);
}
