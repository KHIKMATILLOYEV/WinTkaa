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
    public string[] Favorites { get; init; } = [];

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "WinTkaa", "Studio", "preferences.json");

    public static StudioPreferences Load()
    {
        try
        {
            var settings = JsonSerializer.Deserialize<StudioPreferences>(File.ReadAllText(FilePath));
            return settings is not null && Enum.IsDefined(settings.Language) && Enum.IsDefined(settings.Theme) &&
                Enum.IsDefined(settings.Backdrop) ? settings : new StudioPreferences();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new StudioPreferences();
        }
    }

    public void Save()
    {
        string temporaryPath = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(this));
            File.Move(temporaryPath, FilePath, overwrite: true);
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
