namespace PROG7312_PART1_ST10443021.Models;

/// <summary>
/// The manual override actions an operator can issue to a device from the
/// Real-Time Command Stream page (PROG7312 Part 2).
/// </summary>
public enum CommandType
{
    TogglePump,
    ToggleRelay,
    SetValveState,
    EmergencyShutdownAll
}

/// <summary>
/// The override state of one device captured immediately BEFORE a command was
/// applied. Undo restores exactly this snapshot, which is what makes the
/// Stack-based Undo a real revert rather than just a message
/// (Microsoft, 2026g).
/// </summary>
/// <param name="MacAddress">Device the snapshot belongs to.</param>
/// <param name="Overrides">Copy of the device's active overrides (command name to state) before the command.</param>
public sealed record DeviceOverrideSnapshot(string MacAddress, IReadOnlyDictionary<string, string> Overrides);

/// <summary>
/// A single manual override command. Immutable once issued: history is never
/// edited in place, only pushed and popped on the command-history
/// Stack&lt;T&gt; (see <see cref="Collections.CommandHistoryStack"/>), which is
/// the intended use of Stack&lt;T&gt; for reversible Last-In-First-Out actions
/// (Microsoft, 2026g).
/// </summary>
/// <param name="CommandId">Unique id for this command instance.</param>
/// <param name="DeviceMacAddress">Target device, or "*" for an all-device command such as EmergencyShutdownAll.</param>
/// <param name="Type">The override action performed.</param>
/// <param name="Parameter">Optional free-text parameter, e.g. a valve position.</param>
/// <param name="IssuedUtc">When the command was issued.</param>
/// <param name="PreviousStateDescription">Short human readable description of the state before the command.</param>
/// <param name="AppliedStateDescription">Short human readable description of the state after the command.</param>
/// <param name="Snapshots">Per-device snapshots that Undo restores.</param>
public sealed record OverrideCommand(
    Guid CommandId,
    string DeviceMacAddress,
    CommandType Type,
    string? Parameter,
    DateTimeOffset IssuedUtc,
    string PreviousStateDescription,
    string AppliedStateDescription,
    IReadOnlyList<DeviceOverrideSnapshot> Snapshots);

/// <summary>Result of popping the command-history stack to revert the last override.</summary>
public sealed record UndoResult(bool Success, OverrideCommand? RevertedCommand, string Message);

/// <summary>Outcome of issuing an override command.</summary>
public sealed record IssueResult(bool Success, OverrideCommand? Command, string Message);
