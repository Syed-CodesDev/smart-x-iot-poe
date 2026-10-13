import { createStore } from "./store.js";

// Part 1 (Ingestion) page state. Kept here, not in the page component, so that
// switching to the Command Stream and back never loses a half-filled form,
// the streak counter or the last demo results.
export const ingestionStore = createStore(
    "smartx.ingestion",
    {
        form: { deviceMacAddress: "", deploymentLocation: "", category: "Environmental" },
        sensors: [],
        uploadSensorId: "",
        streak: 0,
        batchResult: null,
        validationResult: null,
        powerResult: null,
        radar: [],
        ackedThisTick: {},
    },
    ["form", "uploadSensorId", "streak", "batchResult", "validationResult", "powerResult"],
);

// Part 2 (Command Stream) page state: search filters, in-progress forms, the
// selected chart device and the latest server snapshot (shown instantly on
// return while the next poll is in flight).
export const commandStore = createStore(
    "smartx.commandStream",
    {
        filters: { category: "", status: "", query: "" },
        raiseForm: { deviceMacAddress: "", severity: "Critical", message: "" },
        commandForm: { deviceMacAddress: "", type: "TogglePump", parameter: "" },
        chart: { mac: "", metric: "" },
        notice: "",
        lastProcessed: null,
        lastProcessedAlert: null,
        dashboard: null,
        online: true,
    },
    ["filters", "raiseForm", "commandForm", "chart"],
);
