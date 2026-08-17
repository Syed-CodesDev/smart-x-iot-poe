import { useEffect } from "react";

// Runs `fn` immediately, then again every `intervalMs`. Used to keep the
// Power Flow Vector Anomaly Radar in sync with the live /api/radar feed.
export function usePolling(fn, intervalMs) {
    useEffect(() => {
        fn();
        const id = setInterval(fn, intervalMs);
        return () => clearInterval(id);
    }, [fn, intervalMs]);
}
