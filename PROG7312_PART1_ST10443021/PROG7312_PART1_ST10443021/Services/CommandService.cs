using PROG7312_PART1_ST10443021.Collections;
using PROG7312_PART1_ST10443021.Models;

namespace PROG7312_PART1_ST10443021.Services;

/// <summary>
/// Issues manual override commands and undoes them. Issue and Undo share one
/// lock (Microsoft, 2026m) so a push, the device change and a pop can never
/// interleave and leave the stack and the device state out of step.
///
/// Retained following positive Part 2 feedback: Undo is a genuine revert. each pushed command carries a
/// snapshot of every affected device's overrides taken before the change, and
/// popping the Stack&lt;T&gt; restores those snapshots (Microsoft, 2026g).
/// </summary>
public sealed class CommandService(
    DeviceRegistryService registry,
    CommandHistoryStack history,
    ActionRecommendationEngine engine)
{
    private readonly object _sync = new();

    public IssueResult Issue(CommandOverrideRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.DeviceMacAddress))
            return new IssueResult(false, null, "DeviceMacAddress is required (use \"*\" for all devices).");

        lock (_sync)
        {
            var applied = registry.ApplyOverride(req.Type, req.DeviceMacAddress, req.Parameter);
            if (!applied.Found)
                return new IssueResult(false, null, applied.Applied);

            var command = new OverrideCommand(
                Guid.NewGuid(), req.DeviceMacAddress, req.Type, req.Parameter, DateTimeOffset.UtcNow,
                applied.Previous, applied.Applied, applied.Before);

            history.Push(command);
            engine.RecordCommand(req.DeviceMacAddress, req.Type);
            return new IssueResult(true, command, $"{req.Type} applied: {applied.Applied}");
        }
    }

    public UndoResult Undo()
    {
        lock (_sync)
        {
            if (!history.TryPop(out var command))
                return new UndoResult(false, null, "No commands left to undo.");

            registry.RestoreOverrides(command.Snapshots);
            return new UndoResult(true, command,
                $"Reverted {command.Type} on {command.DeviceMacAddress}. Restored: {command.PreviousStateDescription}.");
        }
    }
}
