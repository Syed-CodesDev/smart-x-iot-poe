import { useEffect, useRef, useState } from "react";
import { apiStatus } from "../api.js";
import { useStore } from "../state/store.js";

// Dashboard-wide connectivity banner (shown on every page, driven by apiStatus).
// Offline: red banner, pollers pause quietly, last known data stays on screen.
// Back online: a short green confirmation, then the banner clears itself.
export default function ConnectionBanner() {
    const { online } = useStore(apiStatus);
    const wasOffline = useRef(false);
    const [restored, setRestored] = useState(false);

    useEffect(() => {
        if (!online) {
            wasOffline.current = true;   // the offline banner takes precedence, so no state change is needed here
            return undefined;
        }
        if (wasOffline.current) {
            wasOffline.current = false;
            setRestored(true);
            const id = setTimeout(() => setRestored(false), 4000);
            return () => clearTimeout(id);
        }
        return undefined;
    }, [online]);

    if (!online) {
        return (
            <div className="banner bad" role="alert">
                <strong>API offline.</strong> Cannot reach the Smart-X gateway. Showing the last known data; checking again every few seconds.
            </div>
        );
    }
    if (restored) {
        return <div className="banner good" role="status">Connection restored. Live data is streaming again.</div>;
    }
    return null;
}
