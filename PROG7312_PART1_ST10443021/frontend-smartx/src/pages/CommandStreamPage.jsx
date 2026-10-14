import { useCallback, useEffect } from "react";
import { api, apiStatus } from "../api.js";
import { usePolling } from "../hooks/usePolling.js";
import { useStore } from "../state/store.js";
import { commandStore } from "../state/stores.js";
import { searchFromFilters } from "../state/filterUrl.js";

import StatsStrip from "../components/StatsStrip.jsx";
import DeviceRegistryPanel from "../components/DeviceRegistryPanel.jsx";
import TelemetryQueuePanel from "../components/TelemetryQueuePanel.jsx";
import PriorityAlertPanel from "../components/PriorityAlertPanel.jsx";
import RecommendationsPanel from "../components/RecommendationsPanel.jsx";
import CommandConsole from "../components/CommandConsole.jsx";
import TimelineChartPanel from "../components/TimelineChartPanel.jsx";
import DisconnectedNodesPanel from "../components/DisconnectedNodesPanel.jsx";
import TimelinePanel from "../components/TimelinePanel.jsx";

// Pillar 2: Real-Time Command Stream & History (PROG7312 Part 2).
//
// One poll of GET /api/dashboard (instead of seven separate requests) refreshes
// everything every 2 seconds. The current filters are part of that request, so the
// server applies them on every refresh and a search is never wiped by the next
// poll (marking-report fix). All state is in commandStore, so it survives
// navigating to another pillar, and polling stops while this page is not mounted.
// The filters are also written into the address (?status=Anomaly&q=pump) so F5, a bookmark or a
// duplicated tab reopens the page with them already applied.
export default function CommandStreamPage() {
    const s = useStore(commandStore);
    const { filters, dashboard } = s;

    const buildQuery = (f) => {
        const p = new URLSearchParams();
        if (f.category) p.set("category", f.category);
        if (f.status) p.set("status", f.status);
        if (f.query.trim()) p.set("query", f.query.trim());
        return p.toString();
    };

    // api() records online/offline in the shared apiStatus (see api.js); the global banner shows it.
    const refresh = useCallback(async (signal) => {
        try {
            const data = await api(`/api/dashboard?${buildQuery(commandStore.get().filters)}`, { signal });
            commandStore.set({ dashboard: data });
        } catch { /* offline or cancelled: keep showing the last known data */ }
    }, []);
    // Re-poll immediately whenever a filter changes (new callback identity restarts the hook).
    const pollWithFilters = useCallback((signal) => refresh(signal), [refresh, filters.category, filters.status, filters.query]); // eslint-disable-line react-hooks/exhaustive-deps
    usePolling(pollWithFilters, 2000);

    // Mirror the filters into the address bar (replaceState: no extra history entries, no router
    // re-render, so it cannot loop).
    useEffect(() => {
        const qs = searchFromFilters({ category: filters.category, status: filters.status, query: filters.query });
        const target = window.location.pathname + (qs ? `?${qs}` : "");
        if (target !== window.location.pathname + window.location.search) window.history.replaceState(window.history.state, "", target);
    }, [filters.category, filters.status, filters.query]);

    // Runs an action, reports failures in the notice bar and always refreshes afterwards.
    const act = (fn) => async (...args) => {
        try {
            commandStore.set({ notice: "" });
            await fn(...args);
        } catch (e) {
            // When the API is down the global banner already says so; do not stack a second message.
            if (apiStatus.get().online) commandStore.set({ notice: e.message || "Request failed" });
        } finally {
            refresh();
        }
    };

    const setFilters = (f) => commandStore.set({ filters: f });
    const setRaiseForm = (f) => commandStore.set({ raiseForm: f });
    const setCommandForm = (f) => commandStore.set({ commandForm: f });

    const search = act(async () => {
        if (filters.query.trim())
            await api("/api/recommendations/search", { method: "POST", body: { query: filters.query } });
    });
    const clearFilters = () => commandStore.set({ filters: { category: "", status: "", query: "" } });
    const seed = act(() => api("/api/devices/seed", { method: "POST" }));
    const reportDisconnect = act(async (mac) => {
        const r = await api(`/api/nodes/disconnected/${encodeURIComponent(mac)}`, { method: "POST" });
        commandStore.set({ notice: r.message });
    });
    const reconnect = act((mac) => api(`/api/nodes/reconnect/${encodeURIComponent(mac)}`, { method: "POST" }));

    const issue = act(async () => {
        const f = commandStore.get().commandForm;
        const cmd = await api("/api/commands/override", { method: "POST", body: { ...f, parameter: f.parameter || null } });
        commandStore.set({ commandForm: { ...f, parameter: "" }, notice: `Applied: ${cmd.appliedStateDescription}` });
    });
    const undo = act(async () => {
        const r = await api("/api/commands/undo", { method: "POST" });
        commandStore.set({ notice: r.message });
    });

    const sendPackets = act((count) => api(`/api/simulate/load?count=${count}`, { method: "POST" }).then((r) => {
        commandStore.set({ notice: `Sent ${r.sent} packet(s): ${r.queued} queued, ${r.criticalBypass} critical bypass, ${r.rejected} rejected (${r.elapsedMs} ms).` });
    }));
    const pause = act(() => api("/api/telemetry/queue/pause", { method: "POST" }));
    const resume = act(() => api("/api/telemetry/queue/resume", { method: "POST" }));
    const processNext = act(async () => {
        const r = await api("/api/telemetry/queue/process-next", { method: "POST" });
        commandStore.set({ lastProcessed: r });
    });

    const raiseAlert = act(async () => {
        const f = commandStore.get().raiseForm;
        await api("/api/alerts/critical", { method: "POST", body: f });
        commandStore.set({ raiseForm: { ...f, message: "" } });
    });
    const processNextAlert = act(() => api("/api/alerts/critical/process-next", { method: "POST" }));
    const injectFault = act(async (mac) => {
        const r = await api("/api/simulate/fault", { method: "POST", body: { deviceMacAddress: mac || null } });
        commandStore.set({ notice: `Fault injected on ${r.device}: ${r.result.message} (route: ${r.result.route}).` });
    });

    const trainDemo = act(async () => {
        await api("/api/recommendations/train-demo", { method: "POST" });
        commandStore.set({ notice: "Engine trained: moisture alert, then search \"pump a\", then TogglePump on Pump A. A critical moisture drop was just injected." });
    });

    const applySuggestion = (r) => {
        if (r.actionType === "Search") {
            commandStore.set({ filters: { ...filters, query: r.query ?? "" } });
            api("/api/recommendations/search", { method: "POST", body: { query: r.query } }).catch(() => { });
        } else if (r.actionType === "Command") {
            commandStore.set({
                commandForm: { deviceMacAddress: r.targetMac ?? "", type: r.command ?? "TogglePump", parameter: "" },
                notice: `Prefilled ${r.command} for ${r.targetMac}. Review it in the Manual Override Console, then press Issue Override. Nothing has been run yet.`,
            });
            // Bring the console into view and flash it, so it is obvious the form was filled (not executed).
            requestAnimationFrame(() => {
                const card = document.getElementById("override-console");
                card?.scrollIntoView({ behavior: "smooth", block: "center" });
                card?.classList.remove("flash");
                void card?.offsetWidth;
                card?.classList.add("flash");
            });
        } else if (r.actionType === "Inspect") {
            commandStore.set({ filters: { ...filters, query: r.targetMac ?? "" }, chart: { mac: r.targetMac ?? "", metric: "" } });
        }
    };

    const d = dashboard;
    const deviceOptions = d?.deviceOptions ?? [];

    return (
        <>
            {s.notice && <div className="banner">{s.notice} <button className="link" onClick={() => commandStore.set({ notice: "" })}>dismiss</button></div>}

            <StatsStrip stats={d?.stats} totalDevices={d?.totalDevices ?? 0} paused={d?.queue?.consumerPaused} />

            <main>
                <div>
                    <DeviceRegistryPanel
                        devices={d?.devices ?? []} totalDevices={d?.totalDevices ?? 0}
                        filters={filters} setFilters={setFilters} onSearch={search} onClear={clearFilters} onSeed={seed}
                        onReportDisconnect={reportDisconnect} disconnectedMacs={d?.disconnected ?? []} loading={d === null}
                    />
                    <TimelineChartPanel deviceOptions={deviceOptions} chart={s.chart} setChart={(chart) => commandStore.set({ chart })} />
                    <TelemetryQueuePanel
                        queue={d?.queue} onSend={sendPackets} onPause={pause} onResume={resume}
                        onProcessNext={processNext} lastProcessed={s.lastProcessed}
                    />
                    <PriorityAlertPanel
                        alerts={d?.alerts} onRaise={raiseAlert} onProcessNext={processNextAlert} onInjectFault={injectFault}
                        raiseForm={s.raiseForm} setRaiseForm={setRaiseForm} deviceOptions={deviceOptions}
                    />
                </div>
                <div>
                    <RecommendationsPanel recommendations={d?.recommendations} onApply={applySuggestion} onTrainDemo={trainDemo} />
                    <CommandConsole
                        deviceOptions={deviceOptions} form={s.commandForm} setForm={setCommandForm}
                        onIssue={issue} onUndo={undo} history={d?.history}
                    />
                    <DisconnectedNodesPanel disconnectedMacs={d?.disconnected ?? []} onReconnect={reconnect} />
                    <TimelinePanel timeline={d?.timeline} />
                </div>
            </main>
        </>
    );
}
