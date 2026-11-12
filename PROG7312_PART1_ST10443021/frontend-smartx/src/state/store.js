import { useSyncExternalStore } from "react";

// A tiny external store. State lives OUTSIDE React components, at module level,
// so it survives route changes (components unmount, the store does not).
// useSyncExternalStore is React's supported way to subscribe components to an
// external store (Meta Platforms, 2026a). Selected keys are mirrored into
// sessionStorage so a browser refresh also keeps filters, forms and results;
// every storage call is wrapped in try/catch because storage can be unavailable.
export function createStore(storageKey, initial, persistKeys = []) {
    let state = { ...initial };

    try {
        const raw = sessionStorage.getItem(storageKey);
        if (raw) state = { ...state, ...JSON.parse(raw) };
    } catch { /* storage unavailable or corrupt: start from defaults */ }

    const listeners = new Set();

    const persist = () => {
        try {
            const subset = {};
            for (const k of persistKeys) subset[k] = state[k];
            sessionStorage.setItem(storageKey, JSON.stringify(subset));
        } catch { /* ignore quota / privacy-mode errors */ }
    };

    return {
        get: () => state,
        set(patch) {
            const next = typeof patch === "function" ? patch(state) : patch;
            state = { ...state, ...next };
            persist();
            listeners.forEach((l) => l());
        },
        subscribe(listener) {
            listeners.add(listener);
            return () => listeners.delete(listener);
        },
    };
}

export function useStore(store) {
    return useSyncExternalStore(store.subscribe, store.get);
}
