// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinTkaa.Contracts;

namespace WinTkaa.Studio;

public enum StudioPage { Editor, Gallery, Settings }

internal sealed record StudioMonitor(string Id, string Label);
internal sealed record StudioChoice<T>(T Value, string Label);
internal sealed class PresetCard(StudioPreset preset, string category, bool favorite, bool current)
    : ObservableObject
{
    private bool isFavorite = favorite;
    private bool isCurrent = current;

    public StudioPreset Preset => preset;
    public string Category => category;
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

internal sealed record TintChoice(string Hex, Brush Swatch);

internal sealed class ZoneEditor : ObservableObject
{
    private static readonly TintChoice[] Tints =
    [
        Choice(0x202638), Choice(0x37405C), Choice(0x59658A), Choice(0xBEC9DD),
        Choice(0xECEAF1), Choice(0x3A315C), Choice(0x705DA8), Choice(0xC1ADEF),
        Choice(0x214556), Choice(0x4D849B), Choice(0x85BECC), Choice(0x467768),
        Choice(0x77AA94), Choice(0x795062), Choice(0xAC7273), Choice(0xD2A078)
    ];

    private readonly Action changed;
    private ZoneAppearance appearance;
    private string label;

    public ZoneEditor(string key, ZoneAppearance appearance, Action changed)
    {
        Key = key;
        label = key;
        this.appearance = appearance;
        this.changed = changed;
        SelectTintCommand = new RelayCommand<TintChoice>(choice =>
        {
            if (choice is not null)
            {
                Tint = choice.Hex;
                IsTintPickerOpen = false;
            }
        });
    }

    private bool isTintPickerOpen;

    public string Key { get; }
    public TintChoice[] TintChoices => Tints;
    public IRelayCommand<TintChoice> SelectTintCommand { get; }
    public bool IsTintPickerOpen { get => isTintPickerOpen; set => SetProperty(ref isTintPickerOpen, value); }
    public string Label { get => label; set => SetProperty(ref label, value); }
    public ZoneAppearance Appearance
    {
        get => appearance;
        set
        {
            if (SetProperty(ref appearance, value))
            {
                OnPropertyChanged(nameof(Opacity));
                OnPropertyChanged(nameof(Tint));
                OnPropertyChanged(nameof(Swatch));
            }
        }
    }

    public double Opacity
    {
        get => appearance.Opacity;
        set
        {
            var updated = appearance with { Opacity = Math.Clamp(value, 0, 100) };
            if (updated != appearance)
            {
                Appearance = updated;
                changed();
            }
        }
    }

    public string Tint
    {
        get => $"#{appearance.Color.R:X2}{appearance.Color.G:X2}{appearance.Color.B:X2}";
        set
        {
            string digits = value.Trim().TrimStart('#');
            if (digits.Length != 6 || !int.TryParse(digits, NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture, out int rgb))
                throw new FormatException("#RRGGBB");
            var updated = appearance with { Color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb) };
            if (updated != appearance)
            {
                Appearance = updated;
                changed();
            }
        }
    }

    public Brush Swatch => new SolidColorBrush(appearance.Color);

    private static TintChoice Choice(int rgb)
    {
        var swatch = DesktopArt.Brush(rgb);
        swatch.Freeze();
        return new TintChoice($"#{rgb:X6}", swatch);
    }
}

internal sealed class StudioViewModel : ObservableObject
{
    private sealed record MonitorDraft(StudioPreset Preset, PreviewDesign Design);

    private readonly CoreClient client;
    private readonly CancellationToken lifetime;
    private readonly DispatcherTimer? preferenceTimer;
    private readonly List<StudioPreset> userPresets = [];
    private string? selectedMonitorId;
    private bool preferencesPending;
    private readonly Dictionary<string, MonitorDraft> drafts = new(StringComparer.Ordinal);
    private readonly HashSet<string> favorites;
    private StudioPage page;
    private StudioText text;
    private StudioLanguage language;
    private StudioTheme theme;
    private bool use3D;
    private PreviewBackdrop backdrop;
    private bool compare;
    private bool showShape;
    private bool connecting;
    private double rotation = -12;
    private CoreMonitor[] coreMonitors = [];
    private StudioMonitor[] monitors = [];
    private StudioMonitor? selectedMonitor;
    private StudioPreset preset = PreviewCatalog.Default;
    private PreviewDesign design = PreviewCatalog.Default.Design;
    private string family = "All";
    private string search = "";
    private bool favoritesOnly;
    private PresetCard[] cards = [];

    public StudioViewModel(CoreClient client, CancellationToken lifetime, bool savePreferences = true)
    {
        this.client = client;
        this.lifetime = lifetime;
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
        favorites = new HashSet<string>(options.Favorites ?? [], StringComparer.Ordinal);
        RestoreDesigns(options);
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
            LoadDraft(card.Preset, card.Design);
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
        ResetCommand = new RelayCommand(() => LoadDraft(preset, preset.Design));
        RefreshLocalizedLabels();
    }

    public IAsyncRelayCommand RefreshCommand { get; }
    public IRelayCommand<StudioPage> NavigateCommand { get; }
    public IRelayCommand<PresetCard> OpenPresetCommand { get; }
    public IRelayCommand<PresetCard> ToggleFavoriteCommand { get; }
    public IRelayCommand ResetCommand { get; }
    public ZoneEditor[] Zones { get; }
    public StudioText Text => text;
    public StudioMonitor[] Monitors { get => monitors; private set => SetProperty(ref monitors, value); }
    public PresetCard[] Cards { get => cards; private set => SetProperty(ref cards, value); }
    public bool HasNoCards => cards.Length == 0;
    public string GalleryCount => string.Format(CultureInfo.CurrentCulture, text["GalleryCount"], cards.Length);
    public bool Connected { get; private set; }
    public string Status => text[connecting ? "Connecting" : Connected ? "Ready" : "Offline"];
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
            OnPropertyChanged(nameof(IsSettings));
            OnPropertyChanged(nameof(PageTitle));
        }
    }

    public bool IsEditor => page == StudioPage.Editor;
    public bool IsGallery => page == StudioPage.Gallery;
    public bool IsSettings => page == StudioPage.Settings;
    public string PageTitle => text[page + "Title"];

    public StudioMonitor? SelectedMonitor
    {
        get => selectedMonitor;
        set
        {
            if (value is null || !SetProperty(ref selectedMonitor, value))
                return;
            if (drafts.TryGetValue(value.Id, out var draft))
                LoadDraft(draft.Preset, draft.Design);
            else
                LoadDraft(PreviewCatalog.Default, PreviewCatalog.Default.Design);
            if (value.Id != "local" && value.Id != selectedMonitorId)
            {
                selectedMonitorId = value.Id;
                SavePreferences();
            }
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
    public StudioChoice<PreviewBackdrop>[] Backdrops => Enum.GetValues<PreviewBackdrop>()
        .Select(value => new StudioChoice<PreviewBackdrop>(value, text[value + "Backdrop"])).ToArray();
    public StudioChoice<PreviewFinish>[] Materials => Enum.GetValues<PreviewFinish>()
        .Select(value => new StudioChoice<PreviewFinish>(value, text[value.ToString()])).ToArray();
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

    public bool ShowShape
    {
        get => showShape;
        set { if (SetProperty(ref showShape, value)) OnPropertyChanged(nameof(ShowZones)); }
    }

    public bool ShowZones { get => !showShape; set => ShowShape = !value; }

    public bool Compare
    {
        get => compare;
        set { if (SetProperty(ref compare, value)) OnPropertyChanged(nameof(SceneDesign)); }
    }

    private IEnumerable<StudioPreset> AllPresets => PreviewCatalog.Presets.Concat(userPresets);
    public PreviewDesign EditableDesign => design;
    public PreviewDesign SceneDesign => compare ? PreviewCatalog.ReferenceDesign : design;
    public double Width { get => design.Width; set => UpdateDesign(design with { Width = value }); }
    public double Radius { get => design.Radius; set => UpdateDesign(design with { Radius = value }); }
    public double Gap { get => design.Gap; set => UpdateDesign(design with { Gap = value }); }
    public double PanelHeight { get => design.Height; set => UpdateDesign(design with { Height = value }); }
    public PreviewFinish Finish { get => design.Finish; set => UpdateDesign(design with { Finish = value }); }

    public async Task RefreshAsync()
    {
        connecting = true;
        OnPropertyChanged(nameof(Status));
        try
        {
            var core = await client.GetStatusAsync(lifetime);
            if (core.Mode != "mock" || core.Phase != "ready")
                throw new CoreProtocolException(CoreError.InvalidResponse);

            await client.GetCapabilitiesAsync(lifetime);
            var snapshot = await client.ListMonitorsAsync(lifetime);
            coreMonitors = snapshot.Monitors;
            RefreshMonitorLabels();
            Connected = true;
            WriteEvent("connection_ready");
        }
        catch (CoreProtocolException exception)
        {
            Connected = false;
            coreMonitors = [];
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
            OnPropertyChanged(nameof(Status));
        }
    }

    private void RefreshMonitorLabels()
    {
        StudioMonitor[] list = coreMonitors.Select((monitor, index) =>
        {
            string label = monitor.Primary ? text["PrimaryDisplay"]
                : string.Format(CultureInfo.CurrentCulture, text["NumberedDisplay"], index + 1);
            return new StudioMonitor(monitor.Id, $"{label}  ·  {monitor.Width} × {monitor.Height}");
        }).ToArray();
        if (list.Length == 0)
            list = [new StudioMonitor("local", text["OfflineMonitor"])];
        string? previousId = selectedMonitorId ?? selectedMonitor?.Id;
        Monitors = list;
        SelectedMonitor = list.FirstOrDefault(monitor => monitor.Id == previousId) ?? list[0];
    }

    private void LoadDraft(StudioPreset source, PreviewDesign value)
    {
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

    private void UpdateZones() => UpdateDesign(design with
    {
        Left = Zones[0].Appearance,
        Center = Zones[1].Appearance,
        Right = Zones[2].Appearance
    });

    private void UpdateDesign(PreviewDesign value)
    {
        Compare = false;
        var previous = design;
        design = value;
        if (selectedMonitor is not null)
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
        if (previous.Width != value.Width) OnPropertyChanged(nameof(Width));
        if (previous.Radius != value.Radius) OnPropertyChanged(nameof(Radius));
        if (previous.Gap != value.Gap) OnPropertyChanged(nameof(Gap));
        if (previous.Height != value.Height) OnPropertyChanged(nameof(PanelHeight));
        if (previous.Finish != value.Finish) OnPropertyChanged(nameof(Finish));
    }

    private void RefreshLocalizedLabels()
    {
        foreach (var zone in Zones)
            zone.Label = text[zone.Key];
        RefreshMonitorLabels();
        OnPropertyChanged(nameof(Text));
        OnPropertyChanged(nameof(Backdrops));
        OnPropertyChanged(nameof(Backdrop));
        OnPropertyChanged(nameof(Materials));
        OnPropertyChanged(nameof(Finish));
        OnPropertyChanged(nameof(Themes));
        OnPropertyChanged(nameof(Families));
        OnPropertyChanged(nameof(Theme));
        OnPropertyChanged(nameof(Family));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(PageTitle));
        OnPropertyChanged(nameof(PresetFamily));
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
        LoadDraft(custom, appearance);
        Family = "All";
        Search = "";
        FavoritesOnly = false;
        OnPropertyChanged(nameof(Families));
        OnPropertyChanged(nameof(Family));
        RefreshCards();
        SavePreferences();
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
            if (id is { Length: > 0 and <= 128 } && saved is { PresetId: not null, Design.IsValid: true })
                drafts[id] = new MonitorDraft(presets.GetValueOrDefault(saved.PresetId) ?? PreviewCatalog.Default,
                    saved.Design.ToDesign());
        }
    }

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
            Language = language, Theme = theme, Use3D = use3D, Backdrop = backdrop, Favorites = [.. favorites],
            SelectedMonitorId = selectedMonitorId,
            Drafts = drafts.ToDictionary(item => item.Key,
                item => new SavedDraft(item.Value.Preset.Id, SavedDesign.From(item.Value.Design)), StringComparer.Ordinal),
            Presets = userPresets.Select(item => new SavedPreset(item.Id, item.Name, SavedDesign.From(item.Design))).ToArray()
        };

    private static void WriteEvent(string name, string? errorCode = null, string? cause = null) =>
        Trace.WriteLine(JsonSerializer.Serialize(new { component = "studio", @event = name, errorCode, cause }));
}
