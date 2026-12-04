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

    public void ImportProfile(WorkspaceProfile profile)
    {
        if (!StudioWorkspaceProfileFile.IsValid(profile))
            return;

        workspaceProfiles.Add(profile with { Id = "profile-" + Guid.NewGuid().ToString("N") });
        OnProfilesChanged();
    }

    private void RestoreProfiles(WorkspaceProfile[]? saved)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var profile in saved ?? [])
        {
            if (StudioWorkspaceProfileFile.IsValid(profile) && ids.Add(profile.Id))
                workspaceProfiles.Add(profile);
        }
    }

    private void OpenProfile(WorkspaceProfileCard card)
    {
        var profile = card.Profile;
        var presets = AllPresets.ToDictionary(item => item.Id, StringComparer.Ordinal);
        foreach (var (display, monitor) in MapProfileDisplays(profile.Displays, Monitors))
        {
            if (RestoreDraft(display.Draft, presets) is not { } stored)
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

    private static IEnumerable<(ProfileDisplay Source, StudioMonitor Target)> MapProfileDisplays(
        ProfileDisplay[] sources, StudioMonitor[] targets)
    {
        var available = targets.ToList();
        var unmatched = new List<ProfileDisplay>();
        foreach (var source in sources)
        {
            var match = available.Find(monitor => monitor.Id == source.Monitor.Id);
            if (match is null)
            {
                unmatched.Add(source);
                continue;
            }

            available.Remove(match);
            yield return (source, match);
        }

        var remaining = new List<ProfileDisplay>();
        foreach (var source in unmatched)
        {
            var match = available.Find(monitor =>
                monitor.Width == source.Monitor.Width && monitor.Height == source.Monitor.Height);
            if (match is null)
            {
                remaining.Add(source);
                continue;
            }

            available.Remove(match);
            yield return (source, match);
        }

        for (int index = 0; index < remaining.Count && index < available.Count; index++)
            yield return (remaining[index], available[index]);
    }

    private static SavedDraft SaveDraft(MonitorDraft draft) =>
        new(draft.Preset.Id, SavedDesign.From(draft.Design));
}
