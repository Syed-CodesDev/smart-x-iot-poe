namespace PROG7312_PART1_ST10443021.Models
{
    /// <summary>
    /// Represents the load on a single AC phase of a hybrid inverter at a point in time.
    /// Overloading arithmetic/comparison operators lets calling code aggregate or compare
    /// phase loads directly (e.g. TotalLoad = LoadPhaseA + LoadPhaseB) instead of writing
    /// out manual field-by-field math every time two readings need to be combined
    /// (Microsoft, 2026b).
    /// </summary>
    public readonly struct InverterLoad : IEquatable<InverterLoad>
    {
        public string PhaseId { get; }
        public float VoltageBusVolts { get; }
        public int ActiveDrawWatts { get; }
        public float ThermalTempCelsius { get; }

        public InverterLoad(string phaseId, float voltageBusVolts, int activeDrawWatts, float thermalTempCelsius)
        {
            PhaseId = phaseId;
            VoltageBusVolts = voltageBusVolts;
            ActiveDrawWatts = activeDrawWatts;
            ThermalTempCelsius = thermalTempCelsius;
        }

        /// <summary>Combines two phase loads, e.g. TotalLoad = LoadPhaseA + LoadPhaseB.</summary>
        public static InverterLoad operator +(InverterLoad a, InverterLoad b) =>
            new(
                phaseId: $"{a.PhaseId}+{b.PhaseId}",
                voltageBusVolts: (a.VoltageBusVolts + b.VoltageBusVolts) / 2f, // bus voltage averages, doesn't sum
                activeDrawWatts: a.ActiveDrawWatts + b.ActiveDrawWatts,
                thermalTempCelsius: Math.Max(a.ThermalTempCelsius, b.ThermalTempCelsius)
            );

        /// <summary>Calculates net power, e.g. NetPower = SolarGeneration - CurrentConsumption.</summary>
        public static InverterLoad operator -(InverterLoad generation, InverterLoad consumption) =>
            new(
                phaseId: $"{generation.PhaseId}-net",
                voltageBusVolts: generation.VoltageBusVolts,
                activeDrawWatts: generation.ActiveDrawWatts - consumption.ActiveDrawWatts,
                thermalTempCelsius: generation.ThermalTempCelsius
            );

        /// <summary>Tests whether one load exceeds another, e.g. combined draw exceeding a rated inverter max.</summary>
        public static bool operator >(InverterLoad a, InverterLoad b) => a.ActiveDrawWatts > b.ActiveDrawWatts;
        public static bool operator <(InverterLoad a, InverterLoad b) => a.ActiveDrawWatts < b.ActiveDrawWatts;
        public static bool operator >=(InverterLoad a, InverterLoad b) => a.ActiveDrawWatts >= b.ActiveDrawWatts;
        public static bool operator <=(InverterLoad a, InverterLoad b) => a.ActiveDrawWatts <= b.ActiveDrawWatts;

        public static bool operator ==(InverterLoad a, InverterLoad b) => a.Equals(b);
        public static bool operator !=(InverterLoad a, InverterLoad b) => !a.Equals(b);

        /// <summary>Convenience helper used by the API to flag an over-current branch against a rated ceiling.</summary>
        public bool ExceedsSafeRating(int maxSafeInverterRatingWatts) => ActiveDrawWatts > maxSafeInverterRatingWatts;

        public bool Equals(InverterLoad other) =>
            PhaseId == other.PhaseId &&
            VoltageBusVolts.Equals(other.VoltageBusVolts) &&
            ActiveDrawWatts == other.ActiveDrawWatts &&
            ThermalTempCelsius.Equals(other.ThermalTempCelsius);

        public override bool Equals(object? obj) => obj is InverterLoad other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(PhaseId, VoltageBusVolts, ActiveDrawWatts, ThermalTempCelsius);

        public override string ToString() =>
            $"{PhaseId}: {ActiveDrawWatts}W @ {VoltageBusVolts:F1}V ({ThermalTempCelsius:F1}°C)";
    }
}