using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using PROG7312_PART1_ST10443021.Collections;
using PROG7312_PART1_ST10443021.Models;
using PROG7312_PART1_ST10443021.Services;
using Xunit;

namespace PROG7312_PART1_ST10443021.Tests;

// Evidence for the positive Part 2 assessment (IIE, 2026). LIFO snapshots,
// FIFO and hosted consumption follow Microsoft (2026k; 2026n; 2026g).
public sealed class FeedbackRegressionTests
{
    private static (DeviceRegistryService Registry, CommandHistoryStack History, CommandService Commands) Create()
    {
        var registry = new DeviceRegistryService();
        registry.EnsureDevice("A", "Greenhouse valve", SensorCategory.Actuator);
        registry.EnsureDevice("B", "Micro-grid relay", SensorCategory.Actuator);
        var history = new CommandHistoryStack();
        return (registry, history, new CommandService(registry, history, new ActionRecommendationEngine()));
    }

    [Fact]
    public void EmergencyUndo_RestoresDifferentPriorStatesForEachDevice()
    {
        var s = Create();
        s.Commands.Issue(new("A", CommandType.SetValveState, "Half open"));
        s.Commands.Issue(new("B", CommandType.ToggleRelay, null));
        var result = s.Commands.Issue(new("*", CommandType.EmergencyShutdownAll, null));
        Assert.Equal(2, result.Command!.Snapshots.Count);
        Assert.True(s.Commands.Undo().Success);
        Assert.Equal("Half open", s.Registry.TryGet("A")!.ActiveOverrides["SetValveState"]);
        Assert.Single(s.Registry.TryGet("A")!.ActiveOverrides);
        Assert.Equal("ON", s.Registry.TryGet("B")!.ActiveOverrides["ToggleRelay"]);
        Assert.Single(s.Registry.TryGet("B")!.ActiveOverrides);
    }

    [Fact]
    public void Undo_RevertsSuccessiveDeviceCommandsInLifoOrder()
    {
        var s = Create();
        var first = s.Commands.Issue(new("A", CommandType.TogglePump, null));
        var second = s.Commands.Issue(new("B", CommandType.SetValveState, "Closed"));
        Assert.Equal(second.Command!.CommandId, s.Commands.Undo().RevertedCommand!.CommandId);
        Assert.Empty(s.Registry.TryGet("B")!.ActiveOverrides);
        Assert.Equal("ON", s.Registry.TryGet("A")!.ActiveOverrides["TogglePump"]);
        Assert.Equal(first.Command!.CommandId, s.Commands.Undo().RevertedCommand!.CommandId);
        Assert.Empty(s.Registry.TryGet("A")!.ActiveOverrides);
        Assert.False(s.Commands.Undo().Success);
    }

    [Fact]
    public void Undo_DoesNotAlterADeviceOutsideTheTargetSnapshot()
    {
        var s = Create();
        s.Commands.Issue(new("B", CommandType.SetValveState, "Open"));
        s.Commands.Issue(new("A", CommandType.TogglePump, null));
        s.Commands.Undo();
        Assert.Equal("Open", s.Registry.TryGet("B")!.ActiveOverrides["SetValveState"]);
        Assert.Empty(s.Registry.TryGet("A")!.ActiveOverrides);
        Assert.Equal(1, s.History.Count);
    }

    [Fact]
    public void UnknownTarget_DoesNotPolluteUndoHistory()
    {
        var s = Create();
        Assert.False(s.Commands.Issue(new("UNKNOWN", CommandType.TogglePump, null)).Success);
        Assert.Equal(0, s.History.Count);
        Assert.Empty(s.Registry.TryGet("A")!.ActiveOverrides);
    }

    [Fact]
    public async Task HostedConsumer_ProcessesRealQueuedTelemetryWithoutManualDrain()
    {
        var registry = new DeviceRegistryService();
        var history = new TelemetryHistoryService();
        var queue = new TelemetryMessageQueue<TelemetryIngestRequest>(2);
        var control = new ConsumerControl { Paused = true };
        var pipeline = new TelemetryPipeline(new(10), new(10), new(10), queue, new(), registry, new(), history);
        var at = DateTimeOffset.UtcNow;
        Assert.True(pipeline.Ingest(new("A", "Greenhouse", SensorCategory.Environmental,
            "SoilMoisture", "%", TelemetryValueType.Float, 55, null, null, at)).Accepted);
        Assert.Equal(1, queue.Count);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["Smartx:HeartbeatTimeoutSeconds"] = "0" }).Build();
        using var worker = new TelemetryConsumerService(pipeline, control, registry, config,
            NullLogger<TelemetryConsumerService>.Instance);
        await worker.StartAsync(CancellationToken.None);
        try
        {
            // Poll an outcome with a deadline; no manual ProcessNext/Drain call is made.
            control.Paused = false;
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (registry.TryGet("A")?.ReadingCount != 1)
                await Task.Delay(10, deadline.Token);
            Assert.Equal(0, queue.Count);
            Assert.Single(history.Query("A", at, at, 10).Items);
        }
        finally { await worker.StopAsync(CancellationToken.None); }
    }
}
