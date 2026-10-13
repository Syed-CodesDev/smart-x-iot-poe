#!/usr/bin/env node
// Smart-X device simulator (PROG7312 Part 2).
//
// The brief says simulated data "has to hit the API like it was a device". This
// script is a separate process that behaves like a fleet of ESP32-class nodes:
// each virtual device wakes on its own interval and publishes one JSON reading
// to the gateway over HTTP using the Fetch API (MDN Web Docs, 2026a). It talks to
// the API exactly as hardware would, so every packet crosses the network, the
// ingestion endpoint, the FIFO queue / priority path and the device registry.
//
// Real ESP32 firmware would more commonly publish over MQTT (OASIS, 2019;
// Espressif Systems, 2026). This PoE gateway exposes HTTP POST instead, and the
// payload keeps the same per-device, per-metric shape an MQTT topic such as
// smartx/<site>/<mac>/telemetry would carry.
//
// Scenarios that make the Part 2 features visible without any clicking:
//   - Battery Bank A drains steadily  -> trend forecast ("heading for critical")
//   - Moisture Sensor B dries out     -> critical moisture drop -> priority alert
//   - random spikes / breaker trips   -> critical bypass of the FIFO queue
//   - optional dropouts (DROPOUT_RATE)-> HashSet disconnect tracking
//
// Usage:   node simulator/device-simulator.mjs
// Options (environment variables):
//   API_URL        gateway base URL                  default http://localhost:5080
//   INTERVAL_MS    base publish interval per device  default 2000
//   FAULT_RATE     chance per packet of a fault      default 0.01
//   DROPOUT_RATE   chance per packet a node goes dark default 0
//   DROPOUT_SECONDS how long a dark node stays silent default 150
//   BURST          packets sent back-to-back at start default 0 (try 500 to load-test)

const API_URL = (process.env.API_URL ?? "http://localhost:5080").replace(/\/$/, "");
const INTERVAL_MS = Number(process.env.INTERVAL_MS ?? 2000);
const FAULT_RATE = Number(process.env.FAULT_RATE ?? 0.01);
const DROPOUT_RATE = Number(process.env.DROPOUT_RATE ?? 0);
const DROPOUT_SECONDS = Number(process.env.DROPOUT_SECONDS ?? 150);
const BURST = Number(process.env.BURST ?? 0);

const rand = (min, max) => min + Math.random() * (max - min);
const clamp = (v, lo, hi) => Math.min(hi, Math.max(lo, v));

// Same fleet as DeviceFleet.cs on the server.
const fleet = [
  { mac: "3A:1F:9C:22:B0:01", location: "Inverter Array 01", category: "PowerConsumption", metric: "ActiveDrawWatts", unit: "W", type: "Int",
    next: (s) => (s.v = clamp((s.v ?? 2000) + rand(-250, 250), 1200, 2900)), fault: () => Math.round(rand(3600, 4200)) },
  { mac: "3A:1F:9C:22:B0:04", location: "MPPT Tracker 04", category: "PowerConsumption", metric: "BusBarVoltage", unit: "V", type: "Float",
    next: () => 230 + rand(-5, 5), fault: () => (Math.random() < 0.5 ? 252 : 205) },
  { mac: "3A:1F:9C:22:B0:07", location: "Battery Bank A", category: "BatteryManagement", metric: "BatterySoC", unit: "%", type: "Int",
    // steady drain, then "recharge": gives the trend engine a clean downward line
    next: (s) => { s.v = (s.v ?? 85) - 0.4 + rand(-0.15, 0.15); if (s.v < 6) s.v = 90; return Math.round(s.v * 10) / 10; },
    fault: () => Math.round(rand(6, 14)), intOnly: true },
  { mac: "3A:1F:9C:22:B0:09", location: "Sub-Zone B DB", category: "Environmental", metric: "AmbientTempC", unit: "°C", type: "Float",
    next: (s) => (s.v = clamp((s.v ?? 28) + rand(-0.8, 0.8), 18, 40)), fault: () => rand(65, 80) },
  { mac: "3A:1F:9C:22:B0:11", location: "Main DB", category: "PowerConsumption", metric: "ActiveDrawWatts", unit: "W", type: "Int",
    next: (s) => (s.v = clamp((s.v ?? 1800) + rand(-300, 300), 1200, 2900)), fault: () => Math.round(rand(3600, 4200)) },
  { mac: "3A:1F:9C:22:B0:13", location: "Substation A", category: "Actuator", metric: "BreakerTripped", unit: "bool", type: "Bool",
    next: () => false, fault: () => true },
  { mac: "3A:1F:9C:22:B0:21", location: "Hydroponic Bay / Moisture Sensor B", category: "Environmental", metric: "SoilMoisture", unit: "%", type: "Float",
    // slow dry-out, then "irrigation" refills it
    next: (s) => { s.v = (s.v ?? 66) - 0.5 + rand(-0.2, 0.2); if (s.v < 6) s.v = 68; return s.v; }, fault: () => rand(8, 18) },
  { mac: "3A:1F:9C:22:B0:22", location: "Hydroponic Bay / Pump A", category: "Actuator", metric: "PumpRunning", unit: "bool", type: "Bool",
    next: () => Math.random() < 0.5, fault: () => Math.random() < 0.5 },
];

function packet(device, forceFault = false) {
  const state = (device.state ??= {});
  const isFault = forceFault || (device.metric !== "BreakerTripped" ? Math.random() < FAULT_RATE : Math.random() < FAULT_RATE / 3);
  const value = isFault ? device.fault() : device.next(state);
  const body = {
    deviceMacAddress: device.mac,
    deploymentLocation: device.location,
    category: device.category,
    metricName: device.metric,
    unit: device.unit,
    valueType: device.type,
    floatValue: null,
    intValue: null,
    boolValue: null,
  };
  if (device.type === "Float") body.floatValue = Math.round(value * 100) / 100;
  else if (device.type === "Int") body.intValue = Math.round(value);
  else body.boolValue = Boolean(value);
  return { body, isFault };
}

async function send(device, forceFault = false) {
  const { body, isFault } = packet(device, forceFault);
  try {
    const res = await fetch(`${API_URL}/api/telemetry`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(body),
    });
    const result = await res.json().catch(() => ({}));
    const tag = result.route === "CriticalBypass" ? "CRITICAL->bypass" : (result.route ?? res.status);
    console.log(`${new Date().toISOString()}  ${device.mac}  ${device.metric.padEnd(16)} ${String(body.floatValue ?? body.intValue ?? body.boolValue).padEnd(8)} ${isFault ? "[fault] " : ""}${tag}`);
  } catch (err) {
    console.error(`${new Date().toISOString()}  ${device.mac}  gateway unreachable (${err.cause?.code ?? err.message}); retrying next cycle`);
  }
}

async function runDevice(device) {
  // stagger start-up so 8 nodes do not all fire in the same millisecond
  await new Promise((r) => setTimeout(r, rand(0, INTERVAL_MS)));
  let silentUntil = 0;
  for (;;) {
    if (Date.now() >= silentUntil) {
      if (DROPOUT_RATE > 0 && Math.random() < DROPOUT_RATE) {
        silentUntil = Date.now() + DROPOUT_SECONDS * 1000;
        console.log(`${new Date().toISOString()}  ${device.mac}  going dark for ${DROPOUT_SECONDS}s (simulated dropout)`);
      } else {
        await send(device);
      }
    }
    await new Promise((r) => setTimeout(r, INTERVAL_MS * rand(0.8, 1.2)));
  }
}

console.log(`Smart-X device simulator -> ${API_URL}  (${fleet.length} nodes, every ~${INTERVAL_MS} ms, fault rate ${FAULT_RATE})`);

if (BURST > 0) {
  console.log(`Sending an initial burst of ${BURST} packets...`);
  const started = Date.now();
  for (let i = 0; i < BURST; i++) await send(fleet[i % fleet.length]);
  console.log(`Burst finished in ${Date.now() - started} ms.`);
}

fleet.forEach((d) => runDevice(d));
