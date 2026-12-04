// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Media;

namespace WinTkaa.Studio;

internal sealed record SavedZone(int Rgb, double Opacity, bool ShowIcons = true)
{
    [JsonIgnore]
    public bool IsValid => Rgb is >= 0 and <= 0xFFFFFF && Opacity is >= 0 and <= 100;

    public static SavedZone From(ZoneAppearance zone) => new(
        zone.Color.R << 16 | zone.Color.G << 8 | zone.Color.B, zone.Opacity, zone.ShowIcons);

    public ZoneAppearance ToAppearance() =>
        new(Color.FromRgb((byte)(Rgb >> 16), (byte)(Rgb >> 8), (byte)Rgb), Opacity) { ShowIcons = ShowIcons };
}

internal sealed record SavedDesign(double Width, double Height, double Radius, double Gap,
    PreviewFinish Finish, SavedZone Left, SavedZone Center, SavedZone Right,
    PreviewLayout Layout = PreviewLayout.Balanced)
{
    [JsonIgnore]
    public bool IsValid => Width is >= 64 and <= 100 && Height is >= 40 and <= 76 &&
        Radius is >= 0 and <= 32 && Gap is >= 0 and <= 18 && Enum.IsDefined(Finish) && Enum.IsDefined(Layout) &&
        Left is { IsValid: true } && Center is { IsValid: true } && Right is { IsValid: true };

    public static SavedDesign From(PreviewDesign design) => new(design.Width, design.Height, design.Radius,
        design.Gap, design.Finish, SavedZone.From(design.Left), SavedZone.From(design.Center), SavedZone.From(design.Right), design.Layout);

    public PreviewDesign ToDesign() => new(Width, Radius, Gap,
        Left.ToAppearance(), Center.ToAppearance(), Right.ToAppearance()) { Height = Height, Finish = Finish, Layout = Layout };
}

internal sealed record SavedDraft(string PresetId, SavedDesign Design);
internal sealed record SavedPreset(string Id, string Name, SavedDesign Design);

internal static class StudioPresetFile
{
    private sealed record FilePreset(int SchemaVersion, string Name, SavedDesign Design);

    internal const int NameLimit = 64;
    private const int MaxFileLength = 16 * 1024;
    private static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        MaxDepth = 8,
        Converters =
        {
            new JsonStringEnumConverter<PreviewFinish>(allowIntegerValues: false),
            new JsonStringEnumConverter<PreviewLayout>(allowIntegerValues: false)
        }
    };

    public static bool IsValidName(string? name) =>
        name is { Length: > 0 and <= NameLimit } && name.Trim().Length > 0 && !name.Any(char.IsControl);

    public static (string Name, PreviewDesign Design) Read(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length is < 1 or > MaxFileLength)
            throw new InvalidDataException("Invalid Studio preset file size.");

        FilePreset? preset;
        try { preset = JsonSerializer.Deserialize<FilePreset>(stream, Format); }
        catch (JsonException exception) { throw new InvalidDataException("Invalid Studio preset syntax.", exception); }
        if (preset is not { SchemaVersion: 1, Design.IsValid: true } || !IsValidName(preset.Name))
            throw new InvalidDataException("Invalid Studio preset data.");

        return (preset.Name.Trim(), preset.Design.ToDesign());
    }

    public static void Write(string path, string name, PreviewDesign design)
    {
        var saved = SavedDesign.From(design);
        if (!IsValidName(name) || !saved.IsValid)
            throw new InvalidDataException("Invalid Studio preset data.");

        string temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(new FilePreset(1, name, saved), Format));
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            try { File.Delete(temporaryPath); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }
}
