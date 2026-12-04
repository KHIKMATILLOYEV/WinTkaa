// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;

namespace WinTkaa.Studio;

internal sealed record MonitorDraft(StudioPreset Preset, PreviewDesign Design);

internal sealed class PreviewHistory
{
    private const int Limit = 36;
    private static readonly TimeSpan EditGrouping = TimeSpan.FromMilliseconds(400);

    private readonly List<MonitorDraft> undo = [];
    private readonly Stack<MonitorDraft> redo = new();
    private string? editGroup;
    private long lastEdit;

    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;

    public void Clear()
    {
        undo.Clear();
        redo.Clear();
        editGroup = null;
    }

    public void Record(MonitorDraft state, string? group)
    {
        if (group is null || group != editGroup || Stopwatch.GetElapsedTime(lastEdit) > EditGrouping)
        {
            if (undo.Count == Limit)
                undo.RemoveAt(0);
            undo.Add(state);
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
        redo.Push(current);
        var target = undo[^1];
        undo.RemoveAt(undo.Count - 1);
        return target;
    }

    public MonitorDraft? Redo(MonitorDraft current)
    {
        if (!redo.TryPop(out var target))
            return null;

        editGroup = null;
        undo.Add(current);
        return target;
    }
}
