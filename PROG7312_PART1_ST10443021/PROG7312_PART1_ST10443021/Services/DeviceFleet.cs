using PROG7312_PART1_ST10443021.Models;

namespace PROG7312_PART1_ST10443021.Services;

/// <summary>One simulated ESP32-class node.</summary>
public sealed record FleetDevice(
    string Mac, string Location, SensorCategory Category,
    string Metric, string Unit, TelemetryValueType ValueType);

/// <summary>
/// The simulated Smart-X fleet. The Smart-X brief spans hydroponic farms,
/// utility trackers and smart-grid installs, so the fleet mixes micro-grid
/// nodes with a hydroponic bay (Moisture Sensor B and Pump A, the brief's own
/// example). The same definitions are mirrored by simulator/device-simulator.mjs,
/// the external client that POSTs telemetry to the API like a real device would.
/// Values are plain random draws inside or outside each safe band, so this is
/// seeding data only, not a physical model.
/// </summary>
public static class DeviceFleet
{
    public const string MoistureMac = "3A:1F:9C:22:B0:21";
    public const string PumpMac = "3A:1F:9C:22:B0:22";

    public static readonly IReadOnlyList<FleetDevice> Devices = new List<FleetDevice>
    {
        new("3A:1F:9C:22:B0:01", "Inverter Array 01",         SensorCategory.PowerConsumption,  "ActiveDrawWatts", "W",    TelemetryValueType.Int),
        new("3A:1F:9C:22:B0:04", "MPPT Tracker 04",           SensorCategory.PowerConsumption,  "BusBarVoltage",   "V",    TelemetryValueType.Float),
        new("3A:1F:9C:22:B0:07", "Battery Bank A",            SensorCategory.BatteryManagement, "BatterySoC",      "%",    TelemetryValueType.Int),
        new("3A:1F:9C:22:B0:09", "Sub-Zone B DB",             SensorCategory.Environmental,     "AmbientTempC",    "°C",   TelemetryValueType.Float),
        new("3A:1F:9C:22:B0:11", "Main DB",                   SensorCategory.PowerConsumption,  "ActiveDrawWatts", "W",    TelemetryValueType.Int),
        new("3A:1F:9C:22:B0:13", "Substation A",              SensorCategory.Actuator,          "BreakerTripped",  "bool", TelemetryValueType.Bool),
        new(MoistureMac,         "Hydroponic Bay / Moisture Sensor B", SensorCategory.Environmental, "SoilMoisture", "%",  TelemetryValueType.Float),
        new(PumpMac,             "Hydroponic Bay / Pump A",   SensorCategory.Actuator,          "PumpRunning",     "bool", TelemetryValueType.Bool),
    };

    public static FleetDevice? Find(string mac) =>
        Devices.FirstOrDefault(d => d.Mac.Equals(mac, StringComparison.OrdinalIgnoreCase));

    private static TelemetryIngestRequest Build(FleetDevice d, float? f, int? i, bool? b) =>
        new(d.Mac, d.Location, d.Category, d.Metric, d.Unit, d.ValueType, f, i, b);

    /// <summary>A reading inside the safe operating band.</summary>
    public static TelemetryIngestRequest NormalReading(FleetDevice d, Random rng) => d.Metric switch
    {
        "ActiveDrawWatts" => Build(d, null, rng.Next(1200, 2900), null),
        "BusBarVoltage"   => Build(d, 230f + (float)(rng.NextDouble() * 10 - 5), null, null),
        "BatterySoC"      => Build(d, null, rng.Next(40, 95), null),
        "AmbientTempC"    => Build(d, 18f + (float)(rng.NextDouble() * 20), null, null),
        "SoilMoisture"    => Build(d, 45f + (float)(rng.NextDouble() * 25), null, null),
        "BreakerTripped"  => Build(d, null, null, false),
        _                 => Build(d, null, null, rng.NextDouble() < 0.5),
    };

    /// <summary>A reading that breaches the critical band (power spike, moisture drop, and so on).</summary>
    public static TelemetryIngestRequest FaultReading(FleetDevice d, Random rng) => d.Metric switch
    {
        "ActiveDrawWatts" => Build(d, null, rng.Next(3600, 4200), null),
        "BusBarVoltage"   => Build(d, rng.NextDouble() < 0.5 ? 252f : 205f, null, null),
        "BatterySoC"      => Build(d, null, rng.Next(6, 14), null),
        "AmbientTempC"    => Build(d, 65f + (float)(rng.NextDouble() * 15), null, null),
        "SoilMoisture"    => Build(d, 8f + (float)(rng.NextDouble() * 10), null, null),
        "BreakerTripped"  => Build(d, null, null, true),
        _                 => NormalReading(d, rng),
    };
}
