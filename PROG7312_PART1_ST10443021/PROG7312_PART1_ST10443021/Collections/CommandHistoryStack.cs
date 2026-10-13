using System.Diagnostics.CodeAnalysis;
using PROG7312_PART1_ST10443021.Models;

namespace PROG7312_PART1_ST10443021.Collections;

/// <summary>
/// Wraps a <see cref="Stack{T}"/> of <see cref="OverrideCommand"/> to give
/// operators an "Undo" over manual device overrides.
///
/// A Stack is the correct structure here because override commands must be
/// reverted in the exact reverse order they were applied (Last-In-First-Out),
/// which is precisely what Stack&lt;T&gt;.Push/Pop provide (Microsoft, 2026g).
/// Reverting a "shut down all valves" command, for example, must always undo
/// the most recent shutdown first, not an arbitrary earlier one.
///
/// Each stored command carries the per-device snapshots needed to restore the
/// previous state (see <see cref="OverrideCommand.Snapshots"/>), so popping a
/// command is only half of an undo: the caller then restores those snapshots.
/// All operations take a private lock because several HTTP requests can push
/// and pop at once (Microsoft, 2026m).
/// </summary>
public sealed class CommandHistoryStack
{
    private readonly object _sync = new();
    private readonly Stack<OverrideCommand> _history = new();

    public int Count
    {
        get { lock (_sync) { return _history.Count; } }
    }

    /// <summary>Records a newly issued command at the top of the history stack. O(1).</summary>
    public void Push(OverrideCommand command)
    {
        lock (_sync) { _history.Push(command); }
    }

    /// <summary>Pops the most recently issued command. O(1). Returns false when nothing is left to undo.</summary>
    public bool TryPop([MaybeNullWhen(false)] out OverrideCommand command)
    {
        lock (_sync)
        {
            if (_history.Count > 0)
            {
                command = _history.Pop();
                return true;
            }
            command = null;
            return false;
        }
    }

    /// <summary>
    /// Non-destructive snapshot of the history, most recent command first.
    /// Stack&lt;T&gt;.ToArray() already enumerates top-to-bottom, which matches
    /// the order the UI displays (Microsoft, 2026g).
    /// </summary>
    public IReadOnlyList<OverrideCommand> Snapshot()
    {
        lock (_sync) { return _history.ToArray(); }
    }
}
