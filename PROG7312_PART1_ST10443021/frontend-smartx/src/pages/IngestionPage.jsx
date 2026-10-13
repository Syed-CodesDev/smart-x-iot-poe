import { useCallback, useEffect, useRef } from "react";
import { api, API } from "../api.js";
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
export default function IngestionPage() {
    const s = useStore(ingestionStore);
    const fileRef = useRef(null);

    useEffect(() => {
        api("/api/sensors").then((sensors) => ingestionStore.set({ sensors })).catch(() => { });
    }, []);

    // The radar only polls while this page is on screen.
    const pollRadar = useCallback(async (signal) => {
        const radar = await api("/api/radar", { signal });
        ingestionStore.set({ radar, ackedThisTick: {} });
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
        } catch (err) {
            alert(err.message);
        }
    };

    const uploadAttachment = async () => {
        if (!fileRef.current?.files[0] || !s.uploadSensorId) return;
        const fd = new FormData();
        fd.append("file", fileRef.current.files[0]);
        const res = await fetch(`${API}/api/sensors/${s.uploadSensorId}/upload`, { method: "POST", body: fd });
        alert(res.ok ? "Attachment uploaded and encrypted at rest." : "Upload failed.");
    };

    const acknowledge = (nodeName) => {
        if (s.ackedThisTick[nodeName]) return;
        ingestionStore.set((cur) => ({
            streak: cur.streak + 1,
            ackedThisTick: { ...cur.ackedThisTick, [nodeName]: true },
        }));
    };

    const seedBatch = () => api("/api/telemetry/batch/seed", { method: "POST" }).then((batchResult) => ingestionStore.set({ batchResult }));
    const validateTree = () =>
        api("/api/deployment/seed")
            .then((tree) => api("/api/deployment/validate", { method: "POST", body: tree }))
            .then((validationResult) => ingestionStore.set({ validationResult }));
    const getPowerAggregate = () => api("/api/power/aggregate").then((powerResult) => ingestionStore.set({ powerResult }));

    return (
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
    );
}
