import { useCallback, useRef } from "react";
import { api } from "../api.js";
import { usePolling } from "../hooks/usePolling.js";
import { useStore } from "../state/store.js";
import { ingestionStore } from "../state/stores.js";

import RadarPanel from "../components/RadarPanel.jsx";
import AdvancedMechanicsPanel from "../components/AdvancedMechanicsPanel.jsx";
import SensorRegistrationForm from "../components/SensorRegistrationForm.jsx";
import FileUploadCard from "../components/FileUploadCard.jsx";
import SensorList from "../components/SensorList.jsx";

// Pillar 1: Micro-Grid Ingestion & Telemetry (PROG7312 Part 1).
// All state is read from ingestionStore, so leaving this page and coming back
// keeps the half-filled form, selected sensor, streak and last demo results.
// This page polls only the radar (3 s) and the sensor list (30 s, plus straight after an
// upload or registration). It never touches the Command Stream endpoints.
export default function IngestionPage() {
    const s = useStore(ingestionStore);
    const fileRef = useRef(null);

    const say = (text, bad = false) => ingestionStore.set({ notice: { text, bad } });

    // The server is the source of truth for sensors AND their attachments, so always re-read it.
    const loadSensors = useCallback(async (signal) => {
        try {
            const sensors = await api("/api/sensors", { signal });
            // A remembered selection can point at a sensor that no longer exists (API restarted).
            const stillThere = sensors.some((x) => x.sensorId === ingestionStore.get().uploadSensorId);
            ingestionStore.set(stillThere ? { sensors } : { sensors, uploadSensorId: "" });
        } catch { /* offline: keep the last list; the global banner explains why */ }
    }, []);
    usePolling(loadSensors, 30000);

    // The radar only polls while this page is on screen.
    const pollRadar = useCallback(async (signal) => {
        try {
            const radar = await api("/api/radar", { signal });
            ingestionStore.set({ radar, ackedThisTick: {} });
        } catch { /* offline or cancelled */ }
    }, []);
    usePolling(pollRadar, 3000);

    const setForm = (form) => ingestionStore.set({ form });

    const registerSensor = async (e) => {
        e.preventDefault();
        try {
            const created = await api("/api/sensors", { method: "POST", body: s.form });
            ingestionStore.set((cur) => ({
                sensors: [...cur.sensors, created],
                uploadSensorId: created.sensorId,
                form: { deviceMacAddress: "", deploymentLocation: "", category: "Environmental" },
            }));
            say(`Registered ${created.deviceMacAddress}. It is now also in the live device registry and the timeline device list.`);
        } catch (err) {
            say(`Could not register the sensor: ${err.message}`, true);
        }
    };

    const uploadAttachment = async () => {
        const file = fileRef.current?.files[0];
        if (!s.uploadSensorId) return say("Select a sensor first.", true);
        if (!file) return say("Choose a file first.", true);
        try {
            const fd = new FormData();
            fd.append("file", file);
            const attached = await api(`/api/sensors/${s.uploadSensorId}/upload`, { method: "POST", form: fd });
            // Re-read the sensors so the Attachments array in "Registered Sensors" shows the new file straight away.
            await loadSensors();
            if (fileRef.current) fileRef.current.value = "";
            say(`Attached "${attached.originalFileName}" (${attached.sizeBytes} bytes), encrypted at rest as ${attached.storedFileName}.`);
        } catch (err) {
            say(`Upload failed: ${err.message}`, true);
        }
    };

    const acknowledge = (nodeName) => {
        if (s.ackedThisTick[nodeName]) return;
        ingestionStore.set((cur) => ({
            streak: cur.streak + 1,
            ackedThisTick: { ...cur.ackedThisTick, [nodeName]: true },
        }));
    };

    // Demo buttons: a failure (for example the API is down) becomes a message, never an unhandled error.
    const demo = (fn) => async () => {
        try { await fn(); } catch (err) { say(err.message, true); }
    };
    const seedBatch = demo(() => api("/api/telemetry/batch/seed", { method: "POST" }).then((batchResult) => ingestionStore.set({ batchResult })));
    const validateTree = demo(() =>
        api("/api/deployment/seed")
            .then((tree) => api("/api/deployment/validate", { method: "POST", body: tree }))
            .then((validationResult) => ingestionStore.set({ validationResult })));
    const getPowerAggregate = demo(() => api("/api/power/aggregate").then((powerResult) => ingestionStore.set({ powerResult })));

    return (
        <>
            {s.notice && (
                <div className={`banner ${s.notice.bad ? "bad" : ""}`}>
                    {s.notice.text} <button className="link" onClick={() => ingestionStore.set({ notice: null })}>dismiss</button>
                </div>
            )}
            <main>
                <div>
                    <RadarPanel radar={s.radar} ackedThisTick={s.ackedThisTick} onAcknowledge={acknowledge} />
                    <AdvancedMechanicsPanel
                        batchResult={s.batchResult}
                        validationResult={s.validationResult}
                        powerResult={s.powerResult}
                        onSeedBatch={seedBatch}
                        onValidateTree={validateTree}
                        onGetPowerAggregate={getPowerAggregate}
                    />
                </div>
                <div>
                    <SensorRegistrationForm form={s.form} setForm={setForm} onSubmit={registerSensor} />
                    <FileUploadCard
                        sensors={s.sensors}
                        uploadSensorId={s.uploadSensorId}
                        setUploadSensorId={(id) => ingestionStore.set({ uploadSensorId: id })}
                        fileRef={fileRef}
                        onUpload={uploadAttachment}
                    />
                    <SensorList sensors={s.sensors} />
                </div>
            </main>
        </>
    );
}
