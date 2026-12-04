// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Windows.Media;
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
    private readonly bool savePreferences;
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
        this.savePreferences = savePreferences;
        var options = savePreferences ? StudioPreferences.Load() : new StudioPreferences { Theme = StudioTheme.Dark };
        language = options.Language;
        theme = options.Theme;
        use3D = options.Use3D;
        backdrop = options.Backdrop;
        favorites = new HashSet<string>(options.Favorites ?? [], StringComparer.Ordinal);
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
        SetMonitors([]);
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

    public StudioChoice<string>[] Families => PreviewCatalog.Presets.Select(item => item.Family)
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
            SetMonitors(snapshot.Monitors.Select(monitor =>
                new StudioMonitor(monitor.Id, $"{monitor.Label}  ·  {monitor.Width} × {monitor.Height}")).ToArray());
            Connected = true;
            WriteEvent("connection_ready");
        }
        catch (CoreProtocolException exception)
        {
            Connected = false;
            SetMonitors([]);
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

    private void SetMonitors(StudioMonitor[] list)
    {
        if (list.Length == 0)
            list = [new StudioMonitor("local", text["OfflineMonitor"])];
        string? previousId = selectedMonitor?.Id;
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
            drafts[selectedMonitor.Id] = new MonitorDraft(preset, design);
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
        if (monitors is [{ Id: "local" }])
            SetMonitors([]);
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
        Cards = PreviewCatalog.Presets
            .Where(item => (family == "All" || family == item.Family) &&
                           (!favoritesOnly || favorites.Contains(item.Id)) &&
                           (item.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                            text[item.Family].Contains(query, StringComparison.CurrentCultureIgnoreCase)))
            .Select(item => new PresetCard(item, text[item.Family], favorites.Contains(item.Id), item.Id == preset.Id))
            .ToArray();
        OnPropertyChanged(nameof(HasNoCards));
        OnPropertyChanged(nameof(GalleryCount));
    }

    private void SavePreferences()
    {
        if (savePreferences)
            new StudioPreferences { Language = language, Theme = theme, Use3D = use3D, Backdrop = backdrop, Favorites = [.. favorites] }.Save();
    }

    private static void WriteEvent(string name, string? errorCode = null, string? cause = null) =>
        Trace.WriteLine(JsonSerializer.Serialize(new { component = "studio", @event = name, errorCode, cause }));
}
