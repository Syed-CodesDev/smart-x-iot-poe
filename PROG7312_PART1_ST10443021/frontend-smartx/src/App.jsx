import { useState, useEffect, useRef, useCallback } from "react";
import { API } from "./api.js";
import { usePolling } from "./hooks/usePolling.js";

import DashboardHeader from "./components/DashboardHeader.jsx";
import PillarStrip from "./components/PillarStrip.jsx";
import RadarPanel from "./components/RadarPanel.jsx";
import AdvancedMechanicsPanel from "./components/AdvancedMechanicsPanel.jsx";
import SensorRegistrationForm from "./components/SensorRegistrationForm.jsx";
import FileUploadCard from "./components/FileUploadCard.jsx";
import SensorList from "./components/SensorList.jsx";

export default function App() {
    const [pillars, setPillars] = useState([]);
    const [sensors, setSensors] = useState([]);
    const [form, setForm] = useState({ deviceMacAddress: "", deploymentLocation: "", category: "Environmental" });
    const [radar, setRadar] = useState([]);
    const [streak, setStreak] = useState(0);
    const [ackedThisTick, setAckedThisTick] = useState({});
    const [batchResult, setBatchResult] = useState(null);
    const [validationResult, setValidationResult] = useState(null);
    const [powerResult, setPowerResult] = useState(null);
    const [uploadSensorId, setUploadSensorId] = useState("");
    const fileRef = useRef(null);

    useEffect(() => {
        fetch(`${API}/api/pillars`).then(r => r.json()).then(setPillars).catch(() => { });
        fetch(`${API}/api/sensors`).then(r => r.json()).then(setSensors).catch(() => { });
    }, []);

    const pollRadar = useCallback(() => {
        fetch(`${API}/api/radar`).then(r => r.json()).then(data => {
            setRadar(data);
            setAckedThisTick({});
        }).catch(() => { });
    }, []);
    usePolling(pollRadar, 3000);

    const registerSensor = async (e) => {
        e.preventDefault();
        const res = await fetch(`${API}/api/sensors`, {
            method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(form)
        });
        if (res.ok) {
            const created = await res.json();
            setSensors(prev => [...prev, created]);
            setUploadSensorId(created.sensorId);
            setForm({ deviceMacAddress: "", deploymentLocation: "", category: "Environmental" });
        }
    };

    const uploadAttachment = async () => {
        if (!fileRef.current.files[0] || !uploadSensorId) return;
        const fd = new FormData();
        fd.append("file", fileRef.current.files[0]);
        await fetch(`${API}/api/sensors/${uploadSensorId}/upload`, { method: "POST", body: fd });
        alert("Attachment uploaded and encrypted at rest.");
    };

    const acknowledge = (nodeName) => {
        if (ackedThisTick[nodeName]) return;
        setStreak(s => s + 1);
        setAckedThisTick(prev => ({ ...prev, [nodeName]: true }));
    };

    const seedBatch = () => fetch(`${API}/api/telemetry/batch/seed`, { method: "POST" }).then(r => r.json()).then(setBatchResult);
    const validateTree = () => fetch(`${API}/api/deployment/seed`).then(r => r.json())
        .then(tree => fetch(`${API}/api/deployment/validate`, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(tree) }))
        .then(r => r.json()).then(setValidationResult);
    const getPowerAggregate = () => fetch(`${API}/api/power/aggregate`).then(r => r.json()).then(setPowerResult);

    return (
        <>
            <DashboardHeader streak={streak} />
            <PillarStrip pillars={pillars} />

            <main>
                <div>
                    <RadarPanel radar={radar} ackedThisTick={ackedThisTick} onAcknowledge={acknowledge} />
                    <AdvancedMechanicsPanel
                        batchResult={batchResult}
                        validationResult={validationResult}
                        powerResult={powerResult}
                        onSeedBatch={seedBatch}
                        onValidateTree={validateTree}
                        onGetPowerAggregate={getPowerAggregate}
                    />
                </div>

                <div>
                    <SensorRegistrationForm form={form} setForm={setForm} onSubmit={registerSensor} />
                    <FileUploadCard
                        sensors={sensors}
                        uploadSensorId={uploadSensorId}
                        setUploadSensorId={setUploadSensorId}
                        fileRef={fileRef}
                        onUpload={uploadAttachment}
                    />
                    <SensorList sensors={sensors} />
                </div>
            </main>
        </>
    );
}
