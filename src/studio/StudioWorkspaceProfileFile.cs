// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinTkaa.Studio;

internal static class StudioWorkspaceProfileFile
{
    private sealed record Document(int SchemaVersion, WorkspaceProfile Profile);

    private const int MaximumBytes = 512 * 1024;
    private static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        MaxDepth = 16,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    public static bool IsValid(WorkspaceProfile? profile) =>
        profile is { Id.Length: 40, Displays.Length: > 0 } &&
        profile.Id.StartsWith("profile-", StringComparison.Ordinal) &&
        StudioPresetFile.IsValidName(profile.Name) &&
        Enum.IsDefined(profile.Backdrop) && Enum.IsDefined(profile.Aspect) &&
        (!profile.SharedPreview || profile.SharedDraft is { PresetId: not null, Design.IsValid: true }) &&
        profile.Displays.All(display => display is
        {
            Monitor: { Id.Length: > 0 and <= 128, Name: not null },
            Draft: { PresetId: not null, Design.IsValid: true }
        }) &&
        profile.Displays.Select(display => display.Monitor.Id).Distinct(StringComparer.Ordinal).Count() == profile.Displays.Length;

    public static WorkspaceProfile Read(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length is < 1 or > MaximumBytes)
            throw new InvalidDataException("Invalid workspace profile file size.");

        Document? document;
        try { document = JsonSerializer.Deserialize<Document>(stream, Format); }
        catch (JsonException exception) { throw new InvalidDataException("Invalid workspace profile syntax.", exception); }
        if (document is not { SchemaVersion: 1 } || !IsValid(document.Profile))
            throw new InvalidDataException("Invalid workspace profile data.");

        return document.Profile;
    }

    public static void Write(string path, WorkspaceProfile profile)
    {
        if (!IsValid(profile))
            throw new InvalidDataException("Invalid workspace profile data.");

        byte[] json = JsonSerializer.SerializeToUtf8Bytes(new Document(1, profile), Format);
        if (json.Length > MaximumBytes)
            throw new InvalidDataException("Workspace profile exceeds the file format limit.");

        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temporary, json);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }
}
