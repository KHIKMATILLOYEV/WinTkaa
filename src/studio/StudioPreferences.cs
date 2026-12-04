// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Text.Json;

namespace WinTkaa.Studio;

internal enum StudioTheme { Dark, Light, Contrast }

internal sealed record StudioPreferences
{
    public StudioLanguage Language { get; init; } = StudioLanguage.Russian;
    public StudioTheme Theme { get; init; } = System.Windows.SystemParameters.HighContrast
        ? StudioTheme.Contrast : StudioTheme.Dark;
    public bool Use3D { get; init; }
    public PreviewBackdrop Backdrop { get; init; }
    public PreviewAspect Aspect { get; init; }
    public PreviewQuality Quality { get; init; } = PreviewQuality.High;
    public bool ReduceMotion { get; init; } = !System.Windows.SystemParameters.ClientAreaAnimation;
    public string[] Favorites { get; init; } = [];
    public string? SelectedMonitorId { get; init; }
    public bool SharedPreview { get; init; }
    public SavedDraft? SharedDraft { get; init; }
    public Dictionary<string, SavedDraft> Drafts { get; init; } = new(StringComparer.Ordinal);
    public SavedPreset[] Presets { get; init; } = [];
    public WorkspaceProfile[] WorkspaceProfiles { get; init; } = [];

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WinTkaa", "Studio", "preferences.json");

    public static StudioPreferences Load(string? path = null)
    {
        try
        {
            var settings = JsonSerializer.Deserialize<StudioPreferences>(File.ReadAllText(path ?? FilePath));
            return settings is not null && Enum.IsDefined(settings.Language) && Enum.IsDefined(settings.Theme) &&
                Enum.IsDefined(settings.Backdrop) && Enum.IsDefined(settings.Aspect) && Enum.IsDefined(settings.Quality) ? settings : new StudioPreferences();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new StudioPreferences();
        }
    }

    public void Save(string? path = null)
    {
        path ??= FilePath;
        string temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(this));
            File.Move(temporaryPath, path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.WriteLine($"Studio preferences could not be saved: {exception.GetType().Name}");
        }
        finally
        {
            try { File.Delete(temporaryPath); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }
}
