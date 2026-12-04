// SPDX-License-Identifier: GPL-3.0-only
using CommunityToolkit.Mvvm.Input;

namespace WinTkaa.Studio;

internal sealed record ProfileDisplay(StudioMonitor Monitor, SavedDraft Draft);
internal sealed record WorkspaceProfile(string Id, string Name, ProfileDisplay[] Displays,
    bool SharedPreview, SavedDraft? SharedDraft, PreviewBackdrop Backdrop, PreviewAspect Aspect);
internal sealed record ProfileDisplayCard(StudioMonitor Monitor, PreviewDesign Design, double AspectRatio, PreviewBackdrop Backdrop);

internal sealed record WorkspaceProfileCard(WorkspaceProfile Profile, string Description, ProfileDisplayCard[] Displays)
{
    public string Name => Profile.Name;
}

internal sealed partial class StudioViewModel
{
    private readonly List<WorkspaceProfile> workspaceProfiles = [];

    public IRelayCommand<WorkspaceProfileCard> OpenProfileCommand { get; }

    public WorkspaceProfileCard[] ProfileCards => workspaceProfiles.Select(profile =>
    {
        var displayCards = profile.Displays.Select(saved =>
        {
            var monitor = Monitors.FirstOrDefault(item => item.Id == saved.Monitor.Id) ?? saved.Monitor;
            var appearance = profile.SharedPreview && profile.SharedDraft is { } shared ? shared : saved.Draft;
            return new ProfileDisplayCard(monitor, appearance.Design.ToDesign(), AspectFor(monitor, profile.Aspect), profile.Backdrop);
        }).ToArray();
        return new WorkspaceProfileCard(profile, text[profile.SharedPreview ? "SharedMode" : "IndependentMode"], displayCards);
    }).ToArray();

    public bool HasNoProfiles => workspaceProfiles.Count == 0;

    public void AddProfile(string name)
    {
        if (!StudioPresetFile.IsValidName(name))
            return;

        var displays = Monitors.Select(monitor =>
            new ProfileDisplay(monitor, SaveDraft(IndependentPreviewFor(monitor)))).ToArray();
        workspaceProfiles.Add(new WorkspaceProfile("profile-" + Guid.NewGuid().ToString("N"), name.Trim(),
            displays, sharedPreview, sharedDraft is null ? null : SaveDraft(sharedDraft), backdrop, aspect));
        OnProfilesChanged();
    }

    public void RenameProfile(string id, string name)
    {
        int index = workspaceProfiles.FindIndex(profile => profile.Id == id);
        if (index < 0 || !StudioPresetFile.IsValidName(name))
            return;

        workspaceProfiles[index] = workspaceProfiles[index] with { Name = name.Trim() };
        OnProfilesChanged();
    }

    public void DeleteProfile(string id)
    {
        if (workspaceProfiles.RemoveAll(profile => profile.Id == id) > 0)
            OnProfilesChanged();
    }

    private void OnProfilesChanged()
    {
        OnPropertyChanged(nameof(ProfileCards));
        OnPropertyChanged(nameof(HasNoProfiles));
        SavePreferences();
    }

    private void RestoreProfiles(WorkspaceProfile[]? saved)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var profile in saved ?? [])
        {
            if (profile is not { Id.Length: 40, Displays.Length: > 0 } ||
                !profile.Id.StartsWith("profile-", StringComparison.Ordinal) ||
                !StudioPresetFile.IsValidName(profile.Name) ||
                !Enum.IsDefined(profile.Backdrop) || !Enum.IsDefined(profile.Aspect) ||
                (profile.SharedPreview && profile.SharedDraft is not { PresetId: not null, Design.IsValid: true }) ||
                !profile.Displays.All(display => display is
                {
                    Monitor: { Id.Length: > 0 and <= 128, Name: not null },
                    Draft: { PresetId: not null, Design.IsValid: true }
                }) ||
                profile.Displays.Select(display => display.Monitor.Id).Distinct(StringComparer.Ordinal).Count() != profile.Displays.Length ||
                !ids.Add(profile.Id))
                continue;

            workspaceProfiles.Add(profile);
        }
    }

    private void OpenProfile(WorkspaceProfileCard card)
    {
        var profile = card.Profile;
        var presets = AllPresets.ToDictionary(item => item.Id, StringComparer.Ordinal);
        var currentDisplays = Monitors.ToDictionary(monitor => monitor.Id, StringComparer.Ordinal);
        foreach (var display in profile.Displays)
        {
            if (!currentDisplays.TryGetValue(display.Monitor.Id, out var monitor) ||
                RestoreDraft(display.Draft, presets) is not { } stored)
                continue;

            var previous = IndependentPreviewFor(monitor);
            if (previous == stored)
                continue;

            HistoryFor(monitor).Record(previous, null, "HistoryProfile");
            drafts[monitor.Id] = stored;
        }

        var common = RestoreDraft(profile.SharedDraft, presets);
        if (profile.SharedPreview && common is not null)
        {
            if (!sharedPreview)
                sharedHistory.Clear();
            else if (sharedDraft is { } previous && previous != common)
                sharedHistory.Record(previous, null, "HistoryProfile");
            sharedDraft = common;
        }
        sharedPreview = profile.SharedPreview && common is not null;
        OnPropertyChanged(nameof(SharedPreview));

        Backdrop = profile.Backdrop;
        Aspect = profile.Aspect;
        if (selectedMonitor is { } selected)
        {
            var active = PreviewFor(selected);
            LoadDraft(active.Preset, active.Design);
        }

        UpdateHistoryCommands();
        OnPropertyChanged(nameof(MonitorCards));
        Page = StudioPage.Displays;
        SavePreferences();
    }

    private static SavedDraft SaveDraft(MonitorDraft draft) =>
        new(draft.Preset.Id, SavedDesign.From(draft.Design));
}
