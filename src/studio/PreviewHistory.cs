// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;

namespace WinTkaa.Studio;

internal sealed record MonitorDraft(StudioPreset Preset, PreviewDesign Design);

internal sealed class PreviewHistory
{
    private const int Limit = 36;
    private static readonly TimeSpan EditGrouping = TimeSpan.FromMilliseconds(400);

    private sealed record Checkpoint(MonitorDraft State, string Action);

    private readonly List<Checkpoint> undo = [];
    private readonly Stack<Checkpoint> redo = new();
    private string? editGroup;
    private long lastEdit;

    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    public IEnumerable<string> Actions => undo.AsEnumerable().Reverse().Select(item => item.Action);

    public void Clear()
    {
        undo.Clear();
        redo.Clear();
        editGroup = null;
    }

    public void Record(MonitorDraft state, string? group, string action)
    {
        if (group is null || group != editGroup || Stopwatch.GetElapsedTime(lastEdit) > EditGrouping)
        {
            if (undo.Count == Limit)
                undo.RemoveAt(0);
            undo.Add(new Checkpoint(state, action));
        }
        redo.Clear();
        editGroup = group;
        lastEdit = Stopwatch.GetTimestamp();
    }

    public MonitorDraft? Undo(MonitorDraft current)
    {
        if (!CanUndo)
            return null;

        editGroup = null;
        var target = undo[^1];
        redo.Push(new Checkpoint(current, target.Action));
        undo.RemoveAt(undo.Count - 1);
        return target.State;
    }

    public MonitorDraft? Redo(MonitorDraft current)
    {
        if (!redo.TryPop(out var target))
            return null;

        editGroup = null;
        undo.Add(new Checkpoint(current, target.Action));
        return target.State;
    }
}
