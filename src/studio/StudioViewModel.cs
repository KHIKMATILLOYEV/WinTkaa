// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinTkaa.Contracts;

namespace WinTkaa.Studio;

internal sealed partial class StudioViewModel : ObservableObject
{
    private readonly CoreClient client;
    private readonly CancellationToken lifetime;
    private readonly bool simulation;
    private readonly DispatcherTimer? preferenceTimer;
    private readonly List<StudioPreset> userPresets = [];
    private string? selectedMonitorId;
    private bool preferencesPending;
    private readonly Dictionary<string, MonitorDraft> drafts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PreviewHistory> histories = new(StringComparer.Ordinal);
    private readonly PreviewHistory sharedHistory = new();
    private readonly HashSet<string> favorites;
    private StudioPage page;
    private StudioText text;
    private StudioLanguage language;
    private StudioTheme theme;
    private bool use3D;
    private PreviewBackdrop backdrop;
    private PreviewAspect aspect;
    private PreviewQuality quality;
    private bool reduceMotion;
    private PreviewZone? focusedZone;
    private bool compare;
    private StudioInspector inspector;
    private bool sharedPreview;
    private MonitorDraft? sharedDraft;
    private bool connecting;
    private double rotation = -12;
    private CoreMonitor[] coreMonitors = [];
    private CoreTaskbar[] coreTaskbars = [];
    private bool? autoHide;
    private StudioMonitor[] monitors = [];
    private StudioMonitor? selectedMonitor;
    private StudioPreset preset = PreviewCatalog.Default;
    private PreviewDesign design = PreviewCatalog.Default.Design;
    private string family = "All";
    private string search = "";
    private bool favoritesOnly;
    private PresetCard[] cards = [];

    public StudioViewModel(CoreClient client, CancellationToken lifetime, bool simulation, bool savePreferences = true)
    {
        this.client = client;
        this.lifetime = lifetime;
        this.simulation = simulation;
        if (savePreferences)
        {
            preferenceTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(450) };
            preferenceTimer.Tick += (_, _) => FlushPreferences();
        }
        var options = savePreferences ? StudioPreferences.Load() : new StudioPreferences { Theme = StudioTheme.Dark };
        language = options.Language;
        theme = options.Theme;
        use3D = options.Use3D;
        backdrop = options.Backdrop;
        aspect = options.Aspect;
        quality = options.Quality;
        reduceMotion = options.ReduceMotion;
        favorites = new HashSet<string>(options.Favorites ?? [], StringComparer.Ordinal);
        RestoreDesigns(options);
        RestoreProfiles(options.WorkspaceProfiles);
        sharedPreview = options.SharedPreview && sharedDraft is not null;
        selectedMonitorId = options.SelectedMonitorId;
        text = new StudioText(language);
        Zones =
        [
            new ZoneEditor("Left", design.Left, UpdateZones),
            new ZoneEditor("Center", design.Center, UpdateZones),
            new ZoneEditor("Right", design.Right, UpdateZones)
        ];
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        NavigateCommand = new RelayCommand<StudioPage>(value => Page = value);
        OpenPresetCommand = new RelayCommand<PresetCard>(card =>
        {
            if (card is null)
                return;
            ApplyPreset(card.Preset);
            Page = StudioPage.Editor;
        });
        ToggleFavoriteCommand = new RelayCommand<PresetCard>(card =>
        {
            if (card is null)
                return;
            card.IsFavorite = !favorites.Remove(card.Preset.Id);
            if (card.IsFavorite)
                favorites.Add(card.Preset.Id);
            if (favoritesOnly)
                RefreshCards();
            SavePreferences();
        });
        SelectDisplayCommand = new RelayCommand<MonitorCard>(card =>
        {
            if (card is null)
                return;
            SelectedMonitor = card.Monitor;
            Page = StudioPage.Editor;
        });
        CopyDisplayCommand = new RelayCommand<MonitorCard>(card =>
        {
            if (!sharedPreview && card is not null && selectedMonitor is { } monitor && card.Monitor.Id != monitor.Id)
                CopyPreviewTo(card.Monitor);
        });
        SelectZoneCommand = new RelayCommand<PreviewZone>(FocusZone, _ => !Compare);
        OpenProfileCommand = new RelayCommand<WorkspaceProfileCard>(card =>
        {
            if (card is not null)
                OpenProfile(card);
        });
        InspectCommand = new RelayCommand<StudioInspector>(OpenInspector);
        RestoreHistoryCommand = new RelayCommand<HistoryItem>(step =>
        {
            if (step is not null)
                UndoSteps(step.UndoDepth);
        });
        ResetCommand = new RelayCommand(() => ApplyPreset(preset, "HistoryReset"));
        UndoCommand = new RelayCommand(Undo, () => IsEditor && CurrentHistory?.CanUndo == true);
        RedoCommand = new RelayCommand(Redo, () => IsEditor && CurrentHistory?.CanRedo == true);
        RefreshLocalizedLabels();
    }

    public IAsyncRelayCommand RefreshCommand { get; }
    public IRelayCommand<StudioPage> NavigateCommand { get; }
    public IRelayCommand<PresetCard> OpenPresetCommand { get; }
    public IRelayCommand<PresetCard> ToggleFavoriteCommand { get; }
    public IRelayCommand<MonitorCard> SelectDisplayCommand { get; }
    public IRelayCommand<MonitorCard> CopyDisplayCommand { get; }
    public IRelayCommand<PreviewZone> SelectZoneCommand { get; }
    public IRelayCommand<StudioInspector> InspectCommand { get; }
    public IRelayCommand<HistoryItem> RestoreHistoryCommand { get; }
    public IRelayCommand ResetCommand { get; }
    public IRelayCommand UndoCommand { get; }
    public IRelayCommand RedoCommand { get; }
    public ZoneEditor[] Zones { get; }
    public StudioText Text => text;
    public StudioMonitor[] Monitors { get => monitors; private set => SetProperty(ref monitors, value); }
    public MonitorCard[] MonitorCards => Monitors.Select(monitor =>
    {
        var draft = PreviewFor(monitor);
        bool selected = monitor.Id == selectedMonitor?.Id;
        return new MonitorCard(monitor, draft.Preset.Name, draft.Design, selected, !selected && !sharedPreview,
            AspectFor(monitor, aspect), TaskbarDescription(monitor.Id));
    }).ToArray();
    public PresetCard[] Cards { get => cards; private set => SetProperty(ref cards, value); }
    public bool HasNoCards => cards.Length == 0;
    public string GalleryCount => string.Format(CultureInfo.CurrentCulture, text["GalleryCount"], cards.Length);
    public bool Connected { get; private set; }
    public bool IsLiveDesktop => Connected && !simulation;
    internal string DesktopQaSummary() => JsonSerializer.Serialize(new
    {
        monitorCount = coreMonitors.Length,
        taskbarCount = coreTaskbars.Length,
        autoHide
    });
    public string Status => text[connecting ? "Connecting" : !Connected ? "Offline" :
        simulation ? "Ready" : "DesktopReady"];
    public string AutoHideStatus => text[autoHide switch
    {
        true => "AutoHideOn",
        false => "AutoHideOff",
        null => "AutoHideUnknown"
    }];
    public string PresetName => preset.Name;
    public string PresetFamily => text[preset.Family];

    public StudioPage Page
    {
        get => page;
        private set
        {
            if (!SetProperty(ref page, value))
                return;
            OnPropertyChanged(nameof(IsEditor));
            OnPropertyChanged(nameof(IsGallery));
            OnPropertyChanged(nameof(IsDisplays));
            OnPropertyChanged(nameof(IsProfiles));
            OnPropertyChanged(nameof(IsSettings));
            OnPropertyChanged(nameof(PageTitle));
            if (IsDisplays)
                OnPropertyChanged(nameof(MonitorCards));
            if (IsProfiles)
                OnPropertyChanged(nameof(ProfileCards));
            UpdateHistoryCommands();
        }
    }

    public bool IsEditor => page == StudioPage.Editor;
    public bool IsGallery => page == StudioPage.Gallery;
    public bool IsDisplays => page == StudioPage.Displays;
    public bool IsProfiles => page == StudioPage.Profiles;
    public bool IsSettings => page == StudioPage.Settings;
    public string PageTitle => text[page + "Title"];

    public StudioMonitor? SelectedMonitor
    {
        get => selectedMonitor;
        set
        {
            if (value is null || !SetProperty(ref selectedMonitor, value))
                return;
            var draft = PreviewFor(value);
            LoadDraft(draft.Preset, draft.Design);
            UpdateHistoryCommands();
            OnPropertyChanged(nameof(RenderAspect));
            if (value.Id != "local" && value.Id != selectedMonitorId)
            {
                selectedMonitorId = value.Id;
                SavePreferences();
            }
            if (IsDisplays)
                OnPropertyChanged(nameof(MonitorCards));
        }
    }

    public StudioLanguage Language
    {
        get => language;
        set
        {
            if (!SetProperty(ref language, value))
                return;
            text = new StudioText(value);
            RefreshLocalizedLabels();
            SavePreferences();
        }
    }

    public StudioTheme Theme
    {
        get => theme;
        set { if (SetProperty(ref theme, value)) SavePreferences(); }
    }

    public bool Use3D
    {
        get => use3D;
        set
        {
            if (!SetProperty(ref use3D, value))
                return;
            OnPropertyChanged(nameof(Use2D));
            OnPropertyChanged(nameof(ShowDetail));
            SavePreferences();
        }
    }

    public bool Use2D { get => !use3D; set => Use3D = !value; }
    public double Rotation { get => rotation; set => SetProperty(ref rotation, value); }
    public PreviewBackdrop Backdrop
    {
        get => backdrop;
        set { if (SetProperty(ref backdrop, value)) SavePreferences(); }
    }
    public PreviewQuality Quality
    {
        get => quality;
        set { if (SetProperty(ref quality, value)) SavePreferences(); }
    }

    public bool ReduceMotion
    {
        get => reduceMotion;
        set { if (SetProperty(ref reduceMotion, value)) SavePreferences(); }
    }

    public StudioChoice<PreviewQuality>[] Qualities => Enum.GetValues<PreviewQuality>()
        .Select(value => new StudioChoice<PreviewQuality>(value, text["Quality" + value])).ToArray();

    public PreviewAspect Aspect
    {
        get => aspect;
        set
        {
            if (SetProperty(ref aspect, value))
            {
                OnPropertyChanged(nameof(RenderAspect));
                OnPropertyChanged(nameof(MonitorCards));
                SavePreferences();
            }
        }
    }

    public double RenderAspect => AspectFor(selectedMonitor, aspect);

    private static double AspectFor(StudioMonitor? monitor, PreviewAspect ratio) => ratio switch
    {
        PreviewAspect.Landscape => DesktopArt.DefaultAspect,
        PreviewAspect.Ultrawide => 21d / 9,
        PreviewAspect.Portrait => 9d / 16,
        _ => monitor?.AspectRatio ?? DesktopArt.DefaultAspect
    };

    public StudioChoice<PreviewAspect>[] Aspects => Enum.GetValues<PreviewAspect>()
        .Select(value => new StudioChoice<PreviewAspect>(value, text[value.ToString()])).ToArray();
    public StudioChoice<PreviewBackdrop>[] Backdrops => Enum.GetValues<PreviewBackdrop>()
        .Select(value => new StudioChoice<PreviewBackdrop>(value, text[value + "Backdrop"])).ToArray();
    public StudioChoice<PreviewLayout>[] Layouts => Enum.GetValues<PreviewLayout>()
        .Select(value => new StudioChoice<PreviewLayout>(value, text[value.ToString()])).ToArray();
    public StudioChoice<PreviewFinish>[] Materials => Enum.GetValues<PreviewFinish>()
        .Select(value => new StudioChoice<PreviewFinish>(value, text[value == PreviewFinish.Adaptive ? "AdaptiveMaterial" : value.ToString()])).ToArray();
    public StudioChoice<StudioLanguage>[] Languages { get; } =
    [
        new(StudioLanguage.Russian, "Русский"),
        new(StudioLanguage.English, "English"),
        new(StudioLanguage.Uzbek, "O‘zbekcha")
    ];

    public StudioChoice<StudioTheme>[] Themes => Enum.GetValues<StudioTheme>()
        .Select(value => new StudioChoice<StudioTheme>(value, text[value.ToString()])).ToArray();

    public StudioChoice<string>[] Families => AllPresets.Select(item => item.Family)
        .Distinct().Prepend("All").Select(value => new StudioChoice<string>(value, text[value])).ToArray();

    public string? Family
    {
        get => family;
        set { if (value is not null && SetProperty(ref family, value)) RefreshCards(); }
    }

    public string Search
    {
        get => search;
        set { if (SetProperty(ref search, value)) RefreshCards(); }
    }

    public bool FavoritesOnly
    {
        get => favoritesOnly;
        set { if (SetProperty(ref favoritesOnly, value)) RefreshCards(); }
    }

    public bool SharedPreview
    {
        get => sharedPreview;
        set
        {
            if (value == sharedPreview)
                return;
            if (value)
            {
                sharedDraft = CurrentDraft;
                sharedHistory.Clear();
            }

            sharedPreview = value;
            if (selectedMonitor is { } selected)
            {
                var draft = PreviewFor(selected);
                LoadDraft(draft.Preset, draft.Design);
            }
            OnPropertyChanged(nameof(SharedPreview));
            OnPropertyChanged(nameof(MonitorCards));
            UpdateHistoryCommands();
            SavePreferences();
        }
    }

    public bool ShowShape
    {
        get => inspector == StudioInspector.Shape;
        set { if (value) OpenInspector(StudioInspector.Shape); }
    }

    public bool ShowZones
    {
        get => inspector == StudioInspector.Zones;
        set { if (value) OpenInspector(StudioInspector.Zones); }
    }

    public bool ShowHistory => inspector == StudioInspector.History;

    public HistoryItem[] HistorySteps => CurrentHistory?.Actions
        .Select((action, index) => new HistoryItem(DescribeAction(action), index + 1)).ToArray() ?? [];

    public bool HistoryEmpty => CurrentHistory?.CanUndo != true;

    private void OpenInspector(StudioInspector panel)
    {
        if (!SetProperty(ref inspector, panel, nameof(ShowHistory)))
            return;
        OnPropertyChanged(nameof(ShowShape));
        OnPropertyChanged(nameof(ShowZones));
        if (ShowHistory)
            UpdateHistoryCommands();
    }

    private string DescribeAction(string action)
    {
        foreach (var zone in Zones)
        {
            if (!action.StartsWith(zone.Key, StringComparison.Ordinal))
                continue;

            string property = action[zone.Key.Length..] == "ShowIcons" ? "ZoneIcons" : action[zone.Key.Length..];
            return $"{zone.Label} · {text[property]}";
        }

        return text[action == nameof(Finish) ? "Material" : action];
    }

    public PreviewZone? FocusedZone => compare ? null : focusedZone;

    private void FocusZone(PreviewZone zone)
    {
        ShowZones = true;
        if (focusedZone == zone)
            return;

        focusedZone = zone;
        for (int index = 0; index < Zones.Length; index++)
            Zones[index].IsSelected = index == (int)zone;
        OnPropertyChanged(nameof(FocusedZone));
    }

    public bool Compare
    {
        get => compare;
        set
        {
            if (SetProperty(ref compare, value))
            {
                OnPropertyChanged(nameof(SceneDesign));
                OnPropertyChanged(nameof(ShowDetail));
                OnPropertyChanged(nameof(FocusedZone));
                SelectZoneCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public bool ShowDetail => Use2D && !Compare;

    private IEnumerable<StudioPreset> AllPresets => PreviewCatalog.Presets.Concat(userPresets);
    public PreviewDesign EditableDesign => design;
    public PreviewDesign SceneDesign => compare ? PreviewCatalog.ReferenceDesign : design;
    public double Width { get => design.Width; set => EditDesign(design with { Width = value }, nameof(Width)); }
    public double Radius { get => design.Radius; set => EditDesign(design with { Radius = value }, nameof(Radius)); }
    public double Gap { get => design.Gap; set => EditDesign(design with { Gap = value }, nameof(Gap)); }
    public double PanelHeight { get => design.Height; set => EditDesign(design with { Height = value }, nameof(PanelHeight)); }
    public PreviewFinish Finish { get => design.Finish; set => EditDesign(design with { Finish = value }, nameof(Finish)); }

    public PreviewLayout Layout { get => design.Layout; set => EditDesign(design with { Layout = value }, nameof(Layout)); }

    private PreviewHistory? CurrentHistory => sharedPreview
        ? sharedHistory
        : selectedMonitor is not null ? histories.GetValueOrDefault(selectedMonitor.Id) : null;

    private MonitorDraft CurrentDraft => new(preset, design);

    private void ApplyPreset(StudioPreset source, string action = "HistoryPreset")
    {
        if (CurrentDraft == new MonitorDraft(source, source.Design))
        {
            Compare = false;
            return;
        }

        RecordEdit(null, action);
        LoadDraft(source, source.Design);
    }

    private void EditDesign(PreviewDesign value, string group)
    {
        if (value == design)
            return;

        RecordEdit(group, group);
        UpdateDesign(value);
    }

    private void RecordEdit(string? group, string action)
    {
        if (selectedMonitor is not { } monitor)
            return;

        var history = sharedPreview ? sharedHistory : HistoryFor(monitor);
        history.Record(CurrentDraft, group, action);
        UpdateHistoryCommands();
    }

    private PreviewHistory HistoryFor(StudioMonitor monitor)
    {
        if (!histories.TryGetValue(monitor.Id, out var history))
        {
            history = new PreviewHistory();
            histories.Add(monitor.Id, history);
        }
        return history;
    }

    private MonitorDraft PreviewFor(StudioMonitor monitor) =>
        sharedPreview && sharedDraft is { } shared ? shared : IndependentPreviewFor(monitor);

    private MonitorDraft IndependentPreviewFor(StudioMonitor monitor) => drafts.GetValueOrDefault(monitor.Id)
        ?? new MonitorDraft(PreviewCatalog.Default, PreviewCatalog.Default.Design);

    private void CopyPreviewTo(StudioMonitor destination)
    {
        var previous = PreviewFor(destination);
        if (previous == CurrentDraft)
            return;
        HistoryFor(destination).Record(previous, group: null, "HistoryCopy");
        drafts[destination.Id] = CurrentDraft;
        OnPropertyChanged(nameof(MonitorCards));
        SavePreferences();
    }

    private void Undo() => UndoSteps(1);

    private void UndoSteps(int steps)
    {
        if (steps <= 0 || CurrentHistory is not { CanUndo: true } history)
            return;

        var restored = CurrentDraft;
        for (int index = 0; index < steps && history.CanUndo; index++)
            restored = history.Undo(restored)!;

        LoadDraft(restored.Preset, restored.Design);
        UpdateHistoryCommands();
    }

    private void Redo()
    {
        if (CurrentHistory?.Redo(CurrentDraft) is { } restored)
            LoadDraft(restored.Preset, restored.Design);
        UpdateHistoryCommands();
    }

    private void UpdateHistoryCommands()
    {
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        if (ShowHistory)
        {
            OnPropertyChanged(nameof(HistorySteps));
            OnPropertyChanged(nameof(HistoryEmpty));
        }
    }

    public async Task RefreshAsync()
    {
        connecting = true;
        OnPropertyChanged(nameof(Status));
        try
        {
            var core = await client.GetStatusAsync(lifetime);
            if (core.Mode != (simulation ? "mock" : "desktop") || core.Phase != "ready")
                throw new CoreProtocolException(CoreError.InvalidResponse);

            await client.GetCapabilitiesAsync(lifetime);
            if (simulation)
            {
                coreMonitors = (await client.ListMonitorsAsync(lifetime)).Monitors;
            }
            else
            {
                var snapshot = await client.GetDesktopSnapshotAsync(lifetime);
                coreMonitors = snapshot.Monitors;
                coreTaskbars = snapshot.Taskbars;
                autoHide = snapshot.AutoHide;
            }

            Connected = true;
            RefreshMonitorLabels();
            WriteEvent("connection_ready");
        }
        catch (CoreProtocolException exception)
        {
            Connected = false;
            coreMonitors = [];
            coreTaskbars = [];
            autoHide = null;
            RefreshMonitorLabels();
            WriteEvent("connection_failed", exception.Code.ToString(), exception.InnerException?.GetType().Name);
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
            WriteEvent("connection_cancelled");
        }
        finally
        {
            connecting = false;
            OnPropertyChanged(nameof(Connected));
            OnPropertyChanged(nameof(IsLiveDesktop));
            OnPropertyChanged(nameof(Status));
            OnPropertyChanged(nameof(AutoHideStatus));
        }
    }

    private string TaskbarDescription(string monitorId)
    {
        if (!IsLiveDesktop || monitorId == "local")
            return "";

        var panel = coreTaskbars.FirstOrDefault(value => value.MonitorId == monitorId);
        return panel is null
            ? text["TaskbarUnknown"]
            : string.Format(CultureInfo.CurrentCulture, text[panel.Role == "primary" ? "PrimaryTaskbar" : "SecondaryTaskbar"],
                panel.Dpi / 96d);
    }

    private void RefreshMonitorLabels()
    {
        StudioMonitor[] list = coreMonitors.Select((monitor, index) =>
        {
            string label = monitor.Primary ? text["PrimaryDisplay"]
                : string.Format(CultureInfo.CurrentCulture, text["NumberedDisplay"], index + 1);
            return new StudioMonitor(monitor.Id, label, monitor.Width, monitor.Height);
        }).ToArray();
        if (list.Length == 0)
            list = [new StudioMonitor("local", text["OfflineMonitor"])];
        string? previousId = selectedMonitorId ?? selectedMonitor?.Id;
        Monitors = list;
        var choice = list.FirstOrDefault(monitor => monitor.Id == previousId) ?? list[0];
        if (choice == selectedMonitor)
        {
            selectedMonitor = choice;
            OnPropertyChanged(nameof(SelectedMonitor));
        }
        else
        {
            SelectedMonitor = choice;
        }

        if (IsDisplays)
            OnPropertyChanged(nameof(MonitorCards));
        if (IsProfiles)
            OnPropertyChanged(nameof(ProfileCards));
    }

    private void LoadDraft(StudioPreset source, PreviewDesign value)
    {
        if (source.Family == "Custom")
            source = userPresets.Find(item => item.Id == source.Id) ?? PreviewCatalog.Default;
        preset = source;
        foreach (var card in cards)
            card.IsCurrent = card.Preset.Id == source.Id;
        Compare = false;
        Zones[0].Appearance = value.Left;
        Zones[1].Appearance = value.Center;
        Zones[2].Appearance = value.Right;
        UpdateDesign(value);
        OnPropertyChanged(nameof(PresetName));
        OnPropertyChanged(nameof(PresetFamily));
    }

    private void UpdateZones(string group) => EditDesign(design with
    {
        Left = Zones[0].Appearance,
        Center = Zones[1].Appearance,
        Right = Zones[2].Appearance
    }, group);

    private void UpdateDesign(PreviewDesign value)
    {
        Compare = false;
        var previous = design;
        design = value;
        if (sharedPreview)
        {
            var current = new MonitorDraft(preset, design);
            if (sharedDraft != current)
            {
                sharedDraft = current;
                SavePreferences();
            }
        }
        else if (selectedMonitor is not null)
        {
            var draft = new MonitorDraft(preset, design);
            if (!drafts.TryGetValue(selectedMonitor.Id, out var stored) || stored != draft)
            {
                drafts[selectedMonitor.Id] = draft;
                SavePreferences();
            }
        }
        if (previous == value)
            return;
        OnPropertyChanged(nameof(SceneDesign));
        OnPropertyChanged(nameof(EditableDesign));
        if (previous.Width != value.Width) OnPropertyChanged(nameof(Width));
        if (previous.Radius != value.Radius) OnPropertyChanged(nameof(Radius));
        if (previous.Gap != value.Gap) OnPropertyChanged(nameof(Gap));
        if (previous.Height != value.Height) OnPropertyChanged(nameof(PanelHeight));
        if (previous.Finish != value.Finish) OnPropertyChanged(nameof(Finish));
        if (previous.Layout != value.Layout) OnPropertyChanged(nameof(Layout));
    }

    private void RefreshLocalizedLabels()
    {
        foreach (var zone in Zones)
            zone.Label = text[zone.Key];
        RefreshMonitorLabels();
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(Qualities));
        OnPropertyChanged(nameof(Quality));
        OnPropertyChanged(nameof(Aspects));
        OnPropertyChanged(nameof(Aspect));
        OnPropertyChanged(nameof(Backdrops));
        OnPropertyChanged(nameof(Backdrop));
        OnPropertyChanged(nameof(Layouts));
        OnPropertyChanged(nameof(Layout));
        OnPropertyChanged(nameof(Materials));
        OnPropertyChanged(nameof(Finish));
        OnPropertyChanged(nameof(Themes));
        OnPropertyChanged(nameof(Families));
        OnPropertyChanged(nameof(Theme));
        OnPropertyChanged(nameof(Family));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(AutoHideStatus));
        OnPropertyChanged(nameof(PageTitle));
        OnPropertyChanged(nameof(PresetFamily));
        UpdateHistoryCommands();
        RefreshCards();
    }

    private void RefreshCards()
    {
        string query = search.Trim();
        Cards = AllPresets
            .Where(item => (family == "All" || family == item.Family) &&
                           (!favoritesOnly || favorites.Contains(item.Id)) &&
                           (item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                            text[item.Family].Contains(query, StringComparison.CurrentCultureIgnoreCase)))
            .Select(item => new PresetCard(item, text[item.Family], favorites.Contains(item.Id), item.Id == preset.Id))
            .ToArray();
        OnPropertyChanged(nameof(HasNoCards));
        OnPropertyChanged(nameof(GalleryCount));
    }

    public void AddPreset(string name, PreviewDesign appearance)
    {
        var custom = new StudioPreset("custom-" + Guid.NewGuid().ToString("N"), name.Trim(), "Custom", appearance);
        userPresets.Add(custom);
        ApplyPreset(custom);
        Family = "All";
        Search = "";
        FavoritesOnly = false;
        OnPropertyChanged(nameof(Families));
        OnPropertyChanged(nameof(Family));
        RefreshCards();
        SavePreferences();
    }

    public void RenamePreset(string id, string name)
    {
        int index = userPresets.FindIndex(item => item.Id == id);
        if (index < 0 || !StudioPresetFile.IsValidName(name))
            return;

        var renamed = userPresets[index] with { Name = name.Trim() };
        userPresets[index] = renamed;
        ReplaceDraftPreset(id, renamed);
        RefreshCards();
        SavePreferences();
    }

    public void DeletePreset(string id)
    {
        if (userPresets.RemoveAll(item => item.Id == id) == 0)
            return;

        favorites.Remove(id);
        ReplaceDraftPreset(id, PreviewCatalog.Default);
        if (family == "Custom" && userPresets.Count == 0)
            Family = "All";
        OnPropertyChanged(nameof(Families));
        OnPropertyChanged(nameof(Family));
        RefreshCards();
        SavePreferences();
    }

    private void ReplaceDraftPreset(string id, StudioPreset replacement)
    {
        foreach (var (monitorId, draft) in drafts.ToArray())
        {
            if (draft.Preset.Id == id)
                drafts[monitorId] = draft with { Preset = replacement };
        }

        if (sharedDraft?.Preset.Id == id)
            sharedDraft = sharedDraft with { Preset = replacement };

        if (preset.Id == id)
        {
            preset = replacement;
            OnPropertyChanged(nameof(PresetName));
            OnPropertyChanged(nameof(PresetFamily));
        }
    }

    private void RestoreDesigns(StudioPreferences options)
    {
        foreach (var saved in options.Presets ?? [])
        {
            if (saved is { Id.Length: 39, Design.IsValid: true } && saved.Id.StartsWith("custom-", StringComparison.Ordinal) &&
                StudioPresetFile.IsValidName(saved.Name) && userPresets.All(item => item.Id != saved.Id))
                userPresets.Add(new StudioPreset(saved.Id, saved.Name, "Custom", saved.Design.ToDesign()));
        }

        var presets = AllPresets.ToDictionary(item => item.Id, StringComparer.Ordinal);
        foreach (var (id, saved) in options.Drafts ?? [])
        {
            if (id is { Length: > 0 and <= 128 } && RestoreDraft(saved, presets) is { } restored)
                drafts[id] = restored;
        }
        sharedDraft = RestoreDraft(options.SharedDraft, presets);
    }

    private static MonitorDraft? RestoreDraft(SavedDraft? saved, Dictionary<string, StudioPreset> presets) =>
        saved is { PresetId: not null, Design.IsValid: true }
            ? new MonitorDraft(presets.GetValueOrDefault(saved.PresetId) ?? PreviewCatalog.Default, saved.Design.ToDesign())
            : null;

    private void SavePreferences()
    {
        if (preferenceTimer is null)
            return;
        preferencesPending = true;
        preferenceTimer.Stop();
        preferenceTimer.Start();
    }

    public void FlushPreferences()
    {
        preferenceTimer?.Stop();
        if (!preferencesPending)
            return;
        preferencesPending = false;
        CreatePreferencesSnapshot().Save();
    }

    internal StudioPreferences CreatePreferencesSnapshot() =>
        new()
        {
            Language = language, Theme = theme, Use3D = use3D, Backdrop = backdrop, Aspect = aspect, Quality = quality, ReduceMotion = reduceMotion, Favorites = [.. favorites],
            SelectedMonitorId = selectedMonitorId,
            SharedPreview = sharedPreview,
            SharedDraft = sharedDraft is null ? null : SaveDraft(sharedDraft),
            Drafts = drafts.ToDictionary(item => item.Key, item => SaveDraft(item.Value), StringComparer.Ordinal),
            Presets = userPresets.Select(item => new SavedPreset(item.Id, item.Name, SavedDesign.From(item.Design))).ToArray(),
            WorkspaceProfiles = workspaceProfiles.ToArray()
        };

    private static void WriteEvent(string name, string? errorCode = null, string? cause = null) =>
        Trace.WriteLine(JsonSerializer.Serialize(new { component = "studio", @event = name, errorCode, cause }));
}
