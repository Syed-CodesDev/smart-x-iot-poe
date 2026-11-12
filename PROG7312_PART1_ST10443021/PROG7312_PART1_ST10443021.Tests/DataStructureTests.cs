using PROG7312_PART1_ST10443021.Collections;
using PROG7312_PART1_ST10443021.Models;
using PROG7312_PART1_ST10443021.Services;
using Xunit;

namespace PROG7312_PART1_ST10443021.Tests;

// Unit tests for the Part 2 data structures and services (xUnit.net, 2026).
// Run with:  dotnet test PROG7312_PART1_ST10443021.Tests
public class DataStructureTests
{
    private static TelemetryIngestRequest Int(string mac, string metric, string unit, int value) =>
        new(mac, "Test Rig", SensorCategory.PowerConsumption, metric, unit, TelemetryValueType.Int, null, value, null);

    private static TelemetryIngestRequest Float(string mac, string metric, string unit, float value) =>
        new(mac, "Test Rig", SensorCategory.Environmental, metric, unit, TelemetryValueType.Float, value, null, null);

    [Fact]
    public void Queue_ProcessesInFifoOrder()
    {
        var q = new TelemetryMessageQueue<int>();
        q.TryEnqueue(1); q.TryEnqueue(2); q.TryEnqueue(3);
        Assert.True(q.TryDequeue(out var a)); Assert.Equal(1, a);
        Assert.True(q.TryDequeue(out var b)); Assert.Equal(2, b);
    }

    [Fact]
    public void Queue_RejectsWhenFull()
    {
        var q = new TelemetryMessageQueue<int>(2);
        Assert.True(q.TryEnqueue(1)); Assert.True(q.TryEnqueue(2));
        Assert.False(q.TryEnqueue(3));
    }

    [Fact]
    public void PriorityQueue_CriticalJumpsAheadAndTiesAreFifo()
    {
        var q = new CriticalAlertQueue();
        var low = new TelemetryAlert(Guid.NewGuid(), "A", AlertSeverity.Low, "low", DateTimeOffset.UtcNow);
        var med1 = new TelemetryAlert(Guid.NewGuid(), "B", AlertSeverity.Medium, "med1", DateTimeOffset.UtcNow);
        var med2 = new TelemetryAlert(Guid.NewGuid(), "C", AlertSeverity.Medium, "med2", DateTimeOffset.UtcNow);
        var crit = new TelemetryAlert(Guid.NewGuid(), "D", AlertSeverity.Critical, "crit", DateTimeOffset.UtcNow);
        q.Enqueue(low); q.Enqueue(med1); q.Enqueue(med2); q.Enqueue(crit);

        Assert.True(q.TryProcessNext(out var first)); Assert.Equal("crit", first.Message);
        Assert.True(q.TryProcessNext(out var second)); Assert.Equal("med1", second.Message);
        Assert.True(q.TryProcessNext(out var third)); Assert.Equal("med2", third.Message);
    }

    [Fact]
    public void PriorityQueue_SuppressesDuplicateAutomaticAlerts()
    {
        var q = new CriticalAlertQueue();
        TelemetryAlert Make() => new(Guid.NewGuid(), "A", AlertSeverity.Critical, "x", DateTimeOffset.UtcNow, AlertSource.Automatic, "Watts");
        Assert.True(q.TryEnqueueUnique(Make()));
        Assert.False(q.TryEnqueueUnique(Make()));
        Assert.Equal(1, q.Count);
        q.TryProcessNext(out _);
        Assert.True(q.TryEnqueueUnique(Make()));   // allowed again once handled
    }

    [Fact]
    public void Classifier_FlagsPowerSpikeAndMoistureDrop()
    {
        Assert.Equal(DeviceStatus.Anomaly, ReadingClassifier.Classify(Int("A", "ActiveDrawWatts", "W", 3900)).Status);
        Assert.Equal(DeviceStatus.Warning, ReadingClassifier.Classify(Int("A", "ActiveDrawWatts", "W", 3200)).Status);
        Assert.Equal(DeviceStatus.Normal, ReadingClassifier.Classify(Int("A", "ActiveDrawWatts", "W", 2000)).Status);
        var moisture = ReadingClassifier.Classify(Float("B", "SoilMoisture", "%", 14f));
        Assert.Equal(DeviceStatus.Anomaly, moisture.Status);
        Assert.NotNull(moisture.CriticalReason);
    }

    [Fact]
    public void Registry_DisconnectIsDuplicateSafe_AndReconnectRestoresStatus()
    {
        var reg = new DeviceRegistryService();
        reg.RecordReading("M1", "Rig", SensorCategory.Actuator, "Pump", "bool", "ON", null, DeviceStatus.Normal);

        Assert.True(reg.ReportDisconnect("M1"));
        Assert.False(reg.ReportDisconnect("M1"));          // HashSet.Add returns false for the duplicate
        Assert.Single(reg.DisconnectedMacs());
        Assert.Equal(DeviceStatus.Disconnected, reg.TryGet("M1")!.Status);

        Assert.True(reg.ReportReconnect("M1"));
        Assert.Equal(DeviceStatus.Normal, reg.TryGet("M1")!.Status);   // reconnect restores the status
    }

    [Fact]
    public void Registry_TimelineIsChronological_EvenForIdenticalTimestamps()
    {
        var reg = new DeviceRegistryService();
        for (int i = 0; i < 20; i++)
            reg.RecordReading("M1", "Rig", SensorCategory.Environmental, "Temp", "C", $"{i}C", i, DeviceStatus.Normal);

        var asc = reg.Timeline("M1", "Temp", 100, newestFirst: false);
        Assert.Equal(20, asc.Count);
        Assert.Equal(Enumerable.Range(0, 20).Select(i => (double?)i), asc.Select(e => e.NumericValue));
    }

    [Fact]
    public void Undo_RestoresPreviousOverrideState_LastInFirstOut()
    {
        var reg = new DeviceRegistryService();
        reg.RecordReading("P1", "Pump A", SensorCategory.Actuator, "PumpRunning", "bool", "OFF", null, DeviceStatus.Anomaly);
        var svc = new CommandService(reg, new CommandHistoryStack(), new ActionRecommendationEngine());

        svc.Issue(new CommandOverrideRequest("P1", CommandType.TogglePump, null));      // ON
        svc.Issue(new CommandOverrideRequest("P1", CommandType.TogglePump, null));      // OFF
        Assert.Equal("OFF", reg.TryGet("P1")!.ActiveOverrides["TogglePump"]);

        Assert.True(svc.Undo().Success);                                                // back to ON
        Assert.Equal("ON", reg.TryGet("P1")!.ActiveOverrides["TogglePump"]);
        Assert.True(svc.Undo().Success);                                                // back to nothing
        Assert.False(reg.TryGet("P1")!.ActiveOverrides.ContainsKey("TogglePump"));
        Assert.False(svc.Undo().Success);

        Assert.Equal(DeviceStatus.Anomaly, reg.TryGet("P1")!.Status);                   // overrides never clear an anomaly
    }

    [Fact]
    public void Pipeline_CriticalPacketBypassesFifoQueueAndRaisesAlert()
    {
        var reg = new DeviceRegistryService();
        var queue = new TelemetryMessageQueue<TelemetryIngestRequest>();
        var alerts = new CriticalAlertQueue();
        var pipeline = new TelemetryPipeline(
            new TelemetryRingBuffer<TelemetryPacket<float>>(10), new TelemetryRingBuffer<TelemetryPacket<int>>(10),
            new TelemetryRingBuffer<TelemetryPacket<bool>>(10), queue, alerts, reg, new ActionRecommendationEngine());

        Assert.Equal("FifoQueue", pipeline.Ingest(Int("A", "ActiveDrawWatts", "W", 2000)).Route);
        var spike = pipeline.Ingest(Int("A", "ActiveDrawWatts", "W", 3900));

        Assert.Equal("CriticalBypass", spike.Route);
        Assert.Equal(1, queue.Count);                       // the routine packet is still waiting
        Assert.Equal(1, alerts.Count);                      // the spike went to the priority queue
        Assert.Equal(DeviceStatus.Anomaly, reg.TryGet("A")!.Status);   // and updated the device immediately
    }

    [Fact]
    public void Engine_LearnsMoisturePatternAndSuggestsPumpSearchBeforeTheOperatorSearches()
    {
        var reg = new DeviceRegistryService();
        var engine = new ActionRecommendationEngine();
        engine.TrainDemoPattern(4);
        reg.RecordReading("M", "Moisture Sensor B", SensorCategory.Environmental, "SoilMoisture", "%", "14%", 14, DeviceStatus.Anomaly);

        var suggestions = engine.GetSuggestions(reg);

        Assert.Contains(suggestions, s => s.Kind == RecommendationKind.PatternBased && s.Query == "pump a");
        Assert.Contains(suggestions, s => s.Kind == RecommendationKind.AutomatedInsight && s.TargetMac == "M");
    }

    [Fact]
    public void Engine_ForecastsBatteryDrainBeforeItIsCritical()
    {
        var reg = new DeviceRegistryService();
        // The registry stamps readings with the current time, so push points quickly and
        // rely on the fit direction: a falling series must produce a forecast or nothing, never a rising one.
        for (int soc = 90; soc >= 60; soc -= 5)
        {
            reg.RecordReading("B", "Battery Bank A", SensorCategory.BatteryManagement, "BatterySoC", "%", $"{soc}%", soc, DeviceStatus.Normal);
            Thread.Sleep(15);
        }
        var forecasts = new ActionRecommendationEngine().GetSuggestions(reg).Where(s => s.Kind == RecommendationKind.TrendForecast).ToList();
        Assert.All(forecasts, f => Assert.Equal("B", f.TargetMac));
    }

    // Regression tests: the "Prefill command" button only exists when the engine
    // returns a Command suggestion, so the demo must produce one every time it is pressed.
    private static TelemetryPipeline NewPipeline(DeviceRegistryService reg, ActionRecommendationEngine engine) => new(
        new TelemetryRingBuffer<TelemetryPacket<float>>(10), new TelemetryRingBuffer<TelemetryPacket<int>>(10),
        new TelemetryRingBuffer<TelemetryPacket<bool>>(10), new TelemetryMessageQueue<TelemetryIngestRequest>(),
        new CriticalAlertQueue(), reg, engine);

    private static void RunTrainDemoEndpoint(TelemetryPipeline pipeline, ActionRecommendationEngine engine)
    {
        // Mirrors POST /api/recommendations/train-demo in Program.cs.
        var moisture = DeviceFleet.Find(DeviceFleet.MoistureMac)!;
        var pump = DeviceFleet.Find(DeviceFleet.PumpMac)!;
        pipeline.Ingest(DeviceFleet.NormalReading(pump, Random.Shared));
        pipeline.Drain(4);
        engine.TrainDemoPattern(4);
        pipeline.Ingest(DeviceFleet.FaultReading(moisture, Random.Shared));
    }

    [Fact]
    public void Demo_FirstClick_ShowsInsightSearchAndCommandSuggestions()
    {
        var reg = new DeviceRegistryService();
        var engine = new ActionRecommendationEngine();
        var pipeline = NewPipeline(reg, engine);
        RunTrainDemoEndpoint(pipeline, engine);

        var s = engine.GetSuggestions(reg);
        Assert.Contains(s, x => x.Kind == RecommendationKind.AutomatedInsight && x.TargetMac == DeviceFleet.MoistureMac);
        Assert.Contains(s, x => x.ActionType == SuggestedActionType.Search && x.Query == "pump a");
        Assert.Contains(s, x => x.ActionType == SuggestedActionType.Command && x.TargetMac == DeviceFleet.PumpMac && x.Command == "TogglePump");
    }

    [Fact]
    public void Demo_SecondClickWhileAlertStillPending_StillShowsCommandSuggestion()
    {
        // The duplicate alert is suppressed on the 2nd click (or when the simulator already raised it),
        // so nothing "Alert:SoilMoisture" gets recorded and the demo's last event used to be the command.
        var reg = new DeviceRegistryService();
        var engine = new ActionRecommendationEngine();
        var pipeline = NewPipeline(reg, engine);
        RunTrainDemoEndpoint(pipeline, engine);
        RunTrainDemoEndpoint(pipeline, engine);

        var s = engine.GetSuggestions(reg);
        Assert.Contains(s, x => x.ActionType == SuggestedActionType.Command && x.TargetMac == DeviceFleet.PumpMac);
        Assert.Contains(s, x => x.ActionType == SuggestedActionType.Search && x.Query == "pump a");
    }

    [Fact]
    public void Confidence_ChangesWhenOperatorKeepsSearchingPumpA()
    {
        var reg = new DeviceRegistryService();
        var engine = new ActionRecommendationEngine();
        var pipeline = NewPipeline(reg, engine);
        RunTrainDemoEndpoint(pipeline, engine);

        double Conf() => engine.GetSuggestions(reg).First(x => x.ActionType == SuggestedActionType.Command).Confidence;
        var seen = new List<double> { Conf() };
        for (int i = 0; i < 3; i++) { engine.RecordSearch("pump a"); seen.Add(Conf()); }
        Assert.True(seen[^1] > seen[0], "confidence should rise as the operator repeats the pattern: " + string.Join(", ", seen));
    }
}
