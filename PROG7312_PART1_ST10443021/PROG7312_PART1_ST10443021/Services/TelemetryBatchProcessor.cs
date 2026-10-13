namespace PROG7312_PART1_ST10443021.Services
{
    public sealed record PhaseAverage(string PhaseLabel, float AverageVoltage, float MinVoltage, float MaxVoltage, int SampleCount);

    /// <summary>
    /// Buffers raw, high-frequency (100ms) voltage-spike samples across the 3 AC phases
    /// of a hybrid inverter using a JAGGED array (float[][]) rather than a rectangular
    /// float[,]: each phase can legitimately arrive with a different number of raw
    /// samples per batch window (a dropped packet on Phase B shouldn't force Phase A
    /// and C's arrays to be padded/truncated to match). Once a batch window closes,
    /// each phase's raw array is reduced to a clean PhaseAverage and only THAT is
    /// committed into a List&lt;T&gt; for optimised, longer-term collection use -
    /// exactly the "raw jagged batches -> optimised List&lt;T&gt;" pipeline the
    /// brief requires (Microsoft, 2026c).
    /// </summary>
    public sealed class TelemetryBatchProcessor
    {
        private const int PhaseCount = 3;
        private static readonly string[] PhaseLabels = { "Phase A", "Phase B", "Phase C" };

        /// <summary>Historical, cleaned batch averages - the optimised List&lt;T&gt; side of the pipeline.</summary>
        private readonly object _sync = new();
        private readonly List<PhaseAverage[]> _historicalBatches = new();

        /// <summary>
        /// Copy of the history. Part 2 fix: the list is now guarded by a lock
        /// (Microsoft, 2026m) and callers get a snapshot, so concurrent requests
        /// cannot trigger a "collection was modified" error.
        /// </summary>
        public List<PhaseAverage[]> HistoricalBatches
        {
            get { lock (_sync) { return _historicalBatches.ToList(); } }
        }

        /// <summary>
        /// Accepts a jagged array of raw voltage spike samples (outer index = phase 0..2,
        /// inner array = however many raw samples that phase produced in this window),
        /// reduces each phase to a PhaseAverage, and appends the reduced batch to the
        /// List&lt;T&gt; history.
        /// </summary>
        public PhaseAverage[] ProcessRawBatch(float[][] voltageSpikeBuffer)
        {
            if (voltageSpikeBuffer.Length != PhaseCount)
                throw new ArgumentException($"Expected exactly {PhaseCount} phases, got {voltageSpikeBuffer.Length}.");

            var reducedBatch = new PhaseAverage[PhaseCount];

            for (int phase = 0; phase < PhaseCount; phase++)
            {
                float[] samples = voltageSpikeBuffer[phase]; // ragged inner length per phase

                if (samples.Length == 0)
                {
                    reducedBatch[phase] = new PhaseAverage(PhaseLabels[phase], 0f, 0f, 0f, 0);
                    continue;
                }

                float sum = 0f, min = float.MaxValue, max = float.MinValue;
                foreach (float v in samples)
                {
                    sum += v;
                    if (v < min) min = v;
                    if (v > max) max = v;
                }

                reducedBatch[phase] = new PhaseAverage(
                    PhaseLabel: PhaseLabels[phase],
                    AverageVoltage: sum / samples.Length,
                    MinVoltage: min,
                    MaxVoltage: max,
                    SampleCount: samples.Length
                );
            }

            lock (_sync) { _historicalBatches.Add(reducedBatch); }
            return reducedBatch;
        }

        /// <summary>
        /// Generates a mock jagged batch for seeding/demo purposes, simulating slightly
        /// different sample counts per phase (as real ESP32 nodes would produce under
        /// imperfect network conditions).
        /// </summary>
        public static float[][] SeedMockBatch(Random rng, float nominalVoltage = 230f)
        {
            var batch = new float[PhaseCount][];
            for (int phase = 0; phase < PhaseCount; phase++)
            {
                int sampleCount = rng.Next(6, 11); // 6-10 raw 100ms samples this window
                batch[phase] = new float[sampleCount];
                for (int i = 0; i < sampleCount; i++)
                {
                    float jitter = (float)(rng.NextDouble() * 6.0 - 3.0);
                    // occasionally simulate a genuine spike for demo/testing of the radar
                    bool spike = rng.NextDouble() < 0.05;
                    batch[phase][i] = nominalVoltage + jitter + (spike ? rng.Next(15, 40) : 0);
                }
            }
            return batch;
        }
    }
}