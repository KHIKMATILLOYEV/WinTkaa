// SPDX-License-Identifier: GPL-3.0-only
using CommunityToolkit.Mvvm.ComponentModel;

namespace WinTkaa.Studio;

public enum StudioPage { Editor, Gallery, Displays, Settings }
public enum StudioInspector { Zones, Shape, History }

internal sealed record HistoryItem(string Label, int UndoDepth);

internal sealed record StudioMonitor(string Id, string Name, int Width = 0, int Height = 0)
{
    public double AspectRatio => Width > 0 && Height > 0
        ? Math.Clamp((double)Width / Height, 0.45, 3.6) : DesktopArt.DefaultAspect;
    public string Resolution => Width > 0 && Height > 0 ? $"{Width} × {Height}" : "";
    public string Label => Resolution.Length > 0 ? $"{Name}  ·  {Resolution}" : Name;
}

internal sealed record MonitorCard(StudioMonitor Monitor, string PresetName, PreviewDesign Design, bool IsActive, bool CanCopy, double AspectRatio);
internal sealed record StudioChoice<T>(T Value, string Label);
internal sealed class PresetCard(StudioPreset preset, string category, bool favorite, bool current)
    : ObservableObject
{
    private bool isFavorite = favorite;
    private bool isCurrent = current;

    public StudioPreset Preset => preset;
    public string Category => category;
    public bool IsCustom => preset.Family == "Custom";
    public string Name => preset.Name;
    public PreviewDesign Design => preset.Design;
    public string Star => isFavorite ? "★" : "☆";

    public bool IsFavorite
    {
        get => isFavorite;
        set
        {
            if (SetProperty(ref isFavorite, value))
                OnPropertyChanged(nameof(Star));
        }
    }

    public bool IsCurrent { get => isCurrent; set => SetProperty(ref isCurrent, value); }
}
