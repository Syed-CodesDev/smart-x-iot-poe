namespace PROG7312_PART1_ST10443021.Models
{
    /// <summary>
    /// Sensor category used to classify a device / packet on the Micro-Grid mesh.
    /// </summary>
    public enum SensorCategory
    {
        Environmental,
        PowerConsumption,
        Actuator,
        BatteryManagement
    }

    /// <summary>
    /// Generic telemetry wrapper for the Smart-X Micro-Grid gateway.
    ///
    /// Constraining T to `struct` means the CLR generates a specialised, JIT-compiled
    /// version of this class for every value type used (float, int, bool, etc.).
    /// The payload is therefore stored and passed around as a genuine T, never as
    /// `object`, so no boxing/unboxing occurs on the resource-constrained gateway -
    /// this is the whole point of using generics here instead of a single class with
    /// an `object Value` field (which WOULD box every float/int/bool assignment)
    /// (Microsoft, 2026a).
    /// </summary>
    /// <typeparam name="T">
    /// The raw CLR value type of the reading, e.g. float for bus-bar voltage,
    /// int for wattage / battery SoC, bool for relay/breaker state.
    /// </typeparam>
    public sealed class TelemetryPacket<T> where T : struct
    {
        public Guid PacketId { get; init; } = Guid.NewGuid();
        public required string DeviceMacAddress { get; init; }
        public required string DeploymentLocation { get; init; }
        public required SensorCategory Category { get; init; }
        public required string MetricName { get; init; }   // e.g. "BusBarVoltage", "BatterySoC", "BreakerState"
        public required T Value { get; init; }
        public required string Unit { get; init; }          // "V", "W", "%", "bool"
        public DateTimeOffset TimestampUtc { get; init; } = DateTimeOffset.UtcNow;

        public override string ToString() =>
            $"[{TimestampUtc:HH:mm:ss.fff}] {DeviceMacAddress}@{DeploymentLocation} " +
            $"{MetricName}={Value}{Unit} ({Category})";
    }
}