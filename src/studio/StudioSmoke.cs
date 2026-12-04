// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using static WinTkaa.Studio.StudioPreviewImage;

namespace WinTkaa.Studio;

internal static class StudioSmoke
{
    public static async Task RunAsync(MainWindow window, StudioViewModel viewModel, string? captures)
    {
        await viewModel.RefreshAsync();
        Require(Environment.Is64BitProcess && window.IsInitialized &&
                window.Content is FrameworkElement && window.Title == "WinTkaa Studio", "window initialization");
        Require(viewModel.Connected && viewModel.Monitors.Length == 2, "mock Core exchange");

        window.ShowActivated = false;
        window.ShowInTaskbar = false;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = -10000;
        window.Top = -10000;
        window.Show();
        await LayoutAsync(window);
        var handle = new WindowInteropHelper(window).Handle;
        Require(AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(handle), -4), "per-monitor v2 DPI window");

        var surface = Descendants(window).OfType<PreviewSurface>().Single(view => view.IsVisible && !view.Detail);
        Require(surface.ActualWidth > 300 && surface.ActualHeight > 240 &&
                surface.Design == PreviewCatalog.Default.Design, "editor layout and initial preview binding");
        var monitorPicker = Descendants(window).OfType<ComboBox>().Single(box => box.IsVisible &&
            ReferenceEquals(box.SelectedItem, viewModel.SelectedMonitor));
        Require(Descendants(monitorPicker).OfType<TextBlock>().Any(block => block.Text == viewModel.SelectedMonitor?.Label),
            "monitor selector displays the monitor label");
        var firstMonitor = viewModel.Monitors[0];
        var secondMonitor = viewModel.Monitors[1];
        var detail = Descendants(window).OfType<PreviewSurface>().Single(view => view.IsVisible && view.Detail);
        SetOpacity(window, viewModel.Zones[0], 0);
        SetOpacity(window, viewModel.Zones[1], 45);
        var iconsButton = Descendants(window).OfType<ToggleButton>().Single(control =>
            control.IsVisible && control.Name == "ZoneIcons" && ReferenceEquals(control.DataContext, viewModel.Zones[0]));
        ((IToggleProvider)new ToggleButtonAutomationPeer(iconsButton).GetPattern(PatternInterface.Toggle)).Toggle();
        Require(surface.Design is { Left.ShowIcons: false, Center.ShowIcons: true, Right.ShowIcons: true },
            "individual icon visibility controls");
        viewModel.Zones[2].Opacity = 100;
        viewModel.Zones[1].Tint = "#4EA2C7";
        viewModel.Width = 73;
        viewModel.Radius = 26;
        viewModel.Gap = 13;
        viewModel.PanelHeight = 68;
        viewModel.Finish = PreviewFinish.Metallic;
        viewModel.Layout = PreviewLayout.WideLeft;
        viewModel.UndoCommand.Execute(null);
        Require(surface.Design?.Layout == PreviewLayout.Balanced, "preview undo");
        viewModel.RedoCommand.Execute(null);
        Require(surface.Design?.Layout == PreviewLayout.WideLeft, "preview redo");
        viewModel.Backdrop = PreviewBackdrop.Daylight;
        Require(surface.Backdrop == PreviewBackdrop.Daylight &&
                surface.Design is { Width: 73, Radius: 26, Gap: 13, Height: 68, Finish: PreviewFinish.Metallic,
                Left.Opacity: 0, Center.Opacity: 45, Right.Opacity: 100 } &&
                surface.Design.Center.Color == Color.FromRgb(0x4E, 0xA2, 0xC7) &&
                detail.Design == surface.Design && detail.Backdrop == surface.Backdrop, "preview updates from inspector");
        viewModel.SelectedMonitor = secondMonitor;
        Require(surface.Design == PreviewCatalog.Default.Design && !viewModel.UndoCommand.CanExecute(null),
            "independent preview and history per display");
        viewModel.SelectedMonitor = firstMonitor;
        Require(surface.Design is { Width: 73, Center.Opacity: 45 }, "display draft restored");

        viewModel.NavigateCommand.Execute(StudioPage.Displays);
        await LayoutAsync(window);
        var cards = viewModel.MonitorCards;
        Require(cards is [{ IsActive: true, Design.Width: 73 }, { IsActive: false, Design.Width: 88 }] &&
                Descendants(window).OfType<PreviewSurface>().Count(view => view.IsVisible) == 2,
            "display page reflects independent drafts");
        await SaveAsync(window, captures, "Displays.png");
        viewModel.CopyDisplayCommand.Execute(cards[1]);
        viewModel.SelectDisplayCommand.Execute(viewModel.MonitorCards[1]);
        Require(viewModel.IsEditor && viewModel.SelectedMonitor?.Id == secondMonitor.Id &&
                surface.Design == cards[0].Design, "copy preview to second display");
        viewModel.UndoCommand.Execute(null);
        Require(surface.Design == PreviewCatalog.Default.Design, "undo copied preview on destination");
        viewModel.SelectedMonitor = firstMonitor;
        Require(surface.Design == cards[0].Design, "copy leaves source preview intact");

        viewModel.NavigateCommand.Execute(StudioPage.Displays);
        await LayoutAsync(window);
        var syncToggle = Descendants(window).OfType<ToggleButton>().Single(control =>
            control.IsVisible && Equals(control.Content, viewModel.Text["SharedPreview"]));
        var syncPeer = new ToggleButtonAutomationPeer(syncToggle);
        var sync = (IToggleProvider)syncPeer.GetPattern(PatternInterface.Toggle);
        sync.Toggle();
        Require(viewModel.SharedPreview && viewModel.MonitorCards.All(card => card.Design.Width == 73 && !card.CanCopy),
            "synchronized previews use one draft");
        viewModel.SelectDisplayCommand.Execute(viewModel.MonitorCards[1]);
        viewModel.Width = 81;
        Require(surface.Design is { Width: 81 } && viewModel.MonitorCards.All(card => card.Design.Width == 81),
            "shared edit follows both displays");
        viewModel.UndoCommand.Execute(null);
        Require(surface.Design is { Width: 73 }, "undo shared edit");
        viewModel.NavigateCommand.Execute(StudioPage.Displays);
        await SaveAsync(window, captures, "Displays-Synchronized.png");
        sync.Toggle();
        Require(!viewModel.SharedPreview && viewModel.MonitorCards[0].Design == cards[0].Design &&
                viewModel.MonitorCards[1].Design == PreviewCatalog.Default.Design,
            "separate drafts retained after synchronized preview");
        viewModel.SelectDisplayCommand.Execute(viewModel.MonitorCards[0]);
        await VerifyWorkspaceProfilesAsync(window, viewModel, captures);

        var compareButton = Descendants(window).OfType<ToggleButton>().Single(control =>
            control.IsVisible && Equals(control.Content, viewModel.Text["Compare"]));
        var comparePeer = new ToggleButtonAutomationPeer(compareButton);
        ((IToggleProvider)comparePeer.GetPattern(PatternInterface.Toggle)).Toggle();
        await LayoutAsync(window);
        var comparison = Descendants(window).OfType<PreviewSurface>().Where(view => view.IsVisible && view.Detail).ToArray();
        Require(surface.Design == PreviewCatalog.ReferenceDesign && comparison.Length == 2 &&
                comparison.Any(view => view.Design == viewModel.EditableDesign) &&
                comparison.Any(view => view.Design == PreviewCatalog.ReferenceDesign), "side-by-side reference comparison");
        await SaveAsync(window, captures, "Compare.png");
        var tint = viewModel.Zones[1].TintChoices[6];
        await ChooseTintAsync(window, viewModel.Zones[1], tint);
        Require(!viewModel.Compare && !viewModel.Zones[1].IsTintPickerOpen && surface.Design is { Width: 73 } &&
                viewModel.Zones[1].Tint == tint.Hex, "editing a tint exits comparison and updates the preview");
        viewModel.ResetCommand.Execute(null);
        Require(surface.Design == PreviewCatalog.Default.Design, "reset to preset");

        viewModel.InspectCommand.Execute(StudioInspector.History);
        await LayoutAsync(window);
        Require(viewModel.ShowHistory && viewModel.HistorySteps.First().Label == viewModel.Text["HistoryReset"],
            "edit history identifies the last action");
        await SaveAsync(window, captures, "History.png");
        var checkpoint = Descendants(window).OfType<Button>().Single(button => button.IsVisible &&
            ReferenceEquals(button.Command, viewModel.RestoreHistoryCommand) &&
            button.CommandParameter is HistoryItem { UndoDepth: 1 });
        await InvokeAsync(window, checkpoint);
        Require(surface.Design is { Width: 73 } && viewModel.RedoCommand.CanExecute(null),
            "restore actual preview from the history inspector");
        viewModel.RedoCommand.Execute(null);
        Require(surface.Design == PreviewCatalog.Default.Design, "redo after history restoration");

        viewModel.ShowShape = true;
        await SaveAsync(window, captures, "Editor-Daylight.png");
        viewModel.ShowZones = true;
        viewModel.Backdrop = PreviewBackdrop.Dusk;
        await SaveAsync(window, captures, "Editor-2D.png");
        var zone2D = FindCenterZone(surface, surface.ZoneAt);
        viewModel.ShowShape = true;
        surface.SelectZoneCommand?.Execute(zone2D);
        Require(viewModel.ShowZones && surface.FocusedZone == PreviewZone.Center && viewModel.Zones[1].IsSelected,
            "clicking a 2D taskbar zone opens its inspector");

        viewModel.Use3D = true;
        viewModel.Rotation = 22;
        await LayoutAsync(window);
        var scene = Descendants(window).OfType<MonitorScene3D>().Single(view => view.IsVisible);
        Require(!surface.IsVisible && scene.Design == PreviewCatalog.Default.Design &&
                scene.Angle == 22 && Descendants(scene).OfType<Viewport3D>().Any(), "3D model bindings");
        viewModel.Rotation = 0;
        await LayoutAsync(window);
        var zone3D = FindCenterZone(scene, scene.ZoneAt);
        scene.SelectZoneCommand?.Execute(zone3D);
        Require(scene.FocusedZone == PreviewZone.Center, "3D taskbar zone selection");

        var viewport = Descendants(scene).OfType<Viewport3D>().Single();
        var world = (Model3DGroup)((ModelVisual3D)viewport.Children[0]).Content;
        var monitorModel = (Model3DGroup)world.Children[^1];
        int highTriangles = ((MeshGeometry3D)((GeometryModel3D)monitorModel.Children[0]).Geometry).TriangleIndices.Count;
        viewModel.Quality = PreviewQuality.Low;
        int basicTriangles = ((MeshGeometry3D)((GeometryModel3D)monitorModel.Children[0]).Geometry).TriangleIndices.Count;
        Require(highTriangles > basicTriangles && RenderOptions.GetEdgeMode(viewport) == EdgeMode.Aliased,
            "3D quality changes mesh and edge rendering");
        viewModel.Quality = PreviewQuality.High;

        viewModel.ReduceMotion = true;
        var recenter = Descendants(window).OfType<Button>().Single(button => button.IsVisible &&
            ReferenceEquals(button.Command, scene.ResetViewCommand));
        await InvokeAsync(window, recenter);
        Require(viewModel.Rotation == -12 && scene.Angle == -12 && scene.ReduceMotion, "reset angle with reduced motion");
        viewModel.Rotation = 22;
        await SaveAsync(window, captures, "Editor-3D.png");
        viewModel.Aspect = PreviewAspect.Portrait;
        await LayoutAsync(window);
        Require(scene.AspectRatio == 9d / 16 && surface.AspectRatio == scene.AspectRatio, "portrait aspect in both renderers");
        await SaveAsync(window, captures, "Editor-Portrait.png");
        viewModel.Use3D = false;
        viewModel.Aspect = PreviewAspect.Ultrawide;
        Require(surface.AspectRatio == 21d / 9, "ultrawide aspect in 2D preview");
        viewModel.Aspect = PreviewAspect.MatchDisplay;

        viewModel.NavigateCommand.Execute(StudioPage.Gallery);
        await LayoutAsync(window);
        Require(viewModel.Cards.Length == 60 && viewModel.Cards.Select(card => card.Preset.Id)
                    .Distinct().Count() == 60 &&
                Descendants(window).OfType<PreviewSurface>().Any(view => view.Thumbnail && view.IsVisible),
            "unique catalog and gallery visuals");
        await SaveAsync(window, captures, "Gallery.png");
        viewModel.Family = "Dock";
        Require(viewModel.Cards.Length == 6, "category filter");
        viewModel.Search = "split";
        Require(viewModel.Cards is [{ Preset.Id: "split-dock" }], "combined preset search");
        var favorite = viewModel.Cards[0];
        viewModel.ToggleFavoriteCommand.Execute(favorite);
        viewModel.Search = "";
        viewModel.FavoritesOnly = true;
        Require(viewModel.Cards is [{ IsFavorite: true }], "favorites filter");
        viewModel.Search = "missing preset";
        Require(viewModel.HasNoCards, "empty search");
        viewModel.Search = "";
        await LayoutAsync(window);
        var openButton = Descendants(window).OfType<Button>().Single(button => button.IsVisible &&
            button.Command == viewModel.OpenPresetCommand &&
            button.CommandParameter is PresetCard card && card.Preset.Id == favorite.Preset.Id);
        await InvokeAsync(window, openButton);
        Require(viewModel.IsEditor && surface.Design == favorite.Design, "open preset in editor");

        viewModel.NavigateCommand.Execute(StudioPage.Settings);
        viewModel.Language = StudioLanguage.Uzbek;
        viewModel.Theme = StudioTheme.Light;
        await LayoutAsync(window);
        var settingPickers = Descendants(window).OfType<ComboBox>().Where(control => control.IsVisible).ToArray();
        Require(viewModel.PageTitle == "Studio sozlamalari" &&
                window.TryFindResource("StudioPalette") is StudioTheme.Light &&
                settingPickers.Length == 4 && settingPickers.All(box =>
                    Descendants(box).OfType<TextBlock>().Any(block => block.Text is "Yorug‘" or "O‘zbekcha" or "Displeyga mos" or "Yuqori")),
            "settings, language and theme");
        await SaveAsync(window, captures, "Settings-Light-UZ.png");
        viewModel.Theme = StudioTheme.Contrast;
        viewModel.Language = StudioLanguage.English;
        viewModel.NavigateCommand.Execute(StudioPage.Editor);
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        await LayoutAsync(window);
        Require(viewModel.PageTitle == "Taskbar editor" && surface.IsVisible && surface.ActualHeight > 140 &&
                window.CompactNavigation && window.CompactHeight && !detail.IsVisible &&
                Descendants(window).OfType<TextBlock>().Any(block => block.Text == "Workspace" && !block.IsVisible) &&
                Descendants(window).OfType<Grid>().Any(grid => grid.Name == "WorkspaceGrid" &&
                    grid.ColumnDefinitions[0].ActualWidth == 72) &&
                window.TryFindResource("StudioPalette") is StudioTheme.Contrast,
            "compact high contrast editor");
        await SaveAsync(window, captures, "Editor-Compact-Contrast.png");

        VerifyCatalogRenders();
        VerifyZonePixels();
        VerifyPresetFiles(viewModel);
        Trace.WriteLine("PASS Studio editor, display drafts, 2D and 3D, preset gallery, comparison and preferences");
    }

    private static async Task VerifyWorkspaceProfilesAsync(MainWindow window, StudioViewModel viewModel, string? captures)
    {
        Require(viewModel.HasNoProfiles, "empty profile gallery");
        viewModel.AddProfile("Работа");
        viewModel.SelectDisplayCommand.Execute(viewModel.MonitorCards[1]);
        viewModel.Width = 79;
        viewModel.AddProfile("Вечер");
        viewModel.NavigateCommand.Execute(StudioPage.Profiles);
        await LayoutAsync(window);
        Require(viewModel.ProfileCards is [{ Name: "Работа" }, { Name: "Вечер" }] &&
                Descendants(window).OfType<PreviewSurface>().Count(view => view.IsVisible) == 4,
            "named profile cards include independent monitor previews");
        await SaveAsync(window, captures, "Profiles.png");

        var load = Descendants(window).OfType<Button>().Single(button => button.IsVisible &&
            ReferenceEquals(button.Command, viewModel.OpenProfileCommand) &&
            button.CommandParameter is WorkspaceProfileCard { Name: "Работа" });
        await InvokeAsync(window, load);
        Require(viewModel.IsDisplays && viewModel.MonitorCards[0].Design.Width == 73 &&
                viewModel.MonitorCards[1].Design == PreviewCatalog.Default.Design,
            "load restores each display design");
        viewModel.SelectDisplayCommand.Execute(viewModel.MonitorCards[1]);
        viewModel.UndoCommand.Execute(null);
        Require(viewModel.EditableDesign.Width == 79, "profile load preserves target history");
        viewModel.RedoCommand.Execute(null);

        var otherComputer = viewModel.ProfileCards[1].Profile;
        var reversedDisplays = otherComputer.Displays.Reverse().Select((display, index) =>
            display with { Monitor = display.Monitor with { Id = $"external-{index}" } }).ToArray();
        otherComputer = otherComputer with { Name = "Перенесённый", Displays = reversedDisplays };
        var imported = RoundTripProfile(otherComputer);
        viewModel.ImportProfile(imported);
        var importedCard = viewModel.ProfileCards[^1];
        Require(importedCard.Name == "Перенесённый" && importedCard.Profile.Id != imported.Id,
            "import preserves named profile without replacing existing profiles");
        viewModel.OpenProfileCommand.Execute(importedCard);
        Require(viewModel.MonitorCards[0].Design.Width == 73 && viewModel.MonitorCards[1].Design.Width == 79,
            "imported display settings map to matching display resolutions");
        viewModel.OpenProfileCommand.Execute(viewModel.ProfileCards[0]);
        viewModel.DeleteProfile(importedCard.Profile.Id);
        viewModel.SelectDisplayCommand.Execute(viewModel.MonitorCards[0]);
        await LayoutAsync(window);
    }

    private static WorkspaceProfile RoundTripProfile(WorkspaceProfile profile)
    {
        var temporary = Directory.CreateTempSubdirectory("WinTkaa-Profile-");
        try
        {
            string path = Path.Combine(temporary.FullName, "profile.wintkaa-profile.json");
            StudioWorkspaceProfileFile.Write(path, profile);
            var imported = StudioWorkspaceProfileFile.Read(path);
            Require(imported.Name == profile.Name && imported.Displays.SequenceEqual(profile.Displays),
                "portable profile JSON round trip");
            return imported;
        }
        finally
        {
            temporary.Delete(recursive: true);
        }
    }

    private static PreviewZone FindCenterZone(FrameworkElement preview, Func<Point, PreviewZone?> locate)
    {
        double x = preview.ActualWidth / 2;
        for (int y = 0; y < preview.ActualHeight; y += 2)
        {
            if (locate(new Point(x, y)) is PreviewZone.Center)
                return PreviewZone.Center;
        }
        throw new InvalidOperationException("Central zone is not reachable in preview.");
    }

    private static void SetOpacity(Window window, ZoneEditor zone, double opacity)
    {
        var slider = Descendants(window).OfType<Slider>().Single(control => control.IsVisible &&
            ReferenceEquals(control.DataContext, zone));
        var peer = new SliderAutomationPeer(slider);
        var range = (IRangeValueProvider)peer.GetPattern(PatternInterface.RangeValue);
        range.SetValue(opacity);
    }

    private static async Task ChooseTintAsync(Window window, ZoneEditor zone, TintChoice tint)
    {
        var toggle = Descendants(window).OfType<ToggleButton>().Single(control => control.IsVisible &&
            control.Name == "TintPicker" && ReferenceEquals(control.DataContext, zone));
        var peer = new ToggleButtonAutomationPeer(toggle);
        ((IToggleProvider)peer.GetPattern(PatternInterface.Toggle)).Toggle();
        await LayoutAsync(window);

        var popup = Descendants(window).OfType<Popup>().Single(control => control.IsOpen &&
            ReferenceEquals(control.DataContext, zone));
        var choice = Descendants(popup.Child).OfType<Button>().Single(button => Equals(button.CommandParameter, tint));
        await InvokeAsync(window, choice);
    }

    private static async Task InvokeAsync(Window window, Button button)
    {
        var peer = new ButtonAutomationPeer(button);
        ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ApplicationIdle);
    }

    private static void VerifyCatalogRenders()
    {
        (int Width, int Height, PreviewBackdrop Backdrop)[] examples =
        [
            (160, 90, PreviewBackdrop.Dusk),
            (210, 90, PreviewBackdrop.Daylight),
            (90, 160, PreviewBackdrop.Slate)
        ];

        foreach (var preset in PreviewCatalog.Presets)
        {
            Require(SavedDesign.From(preset.Design).IsValid, $"valid preset geometry: {preset.Id}");
            foreach (var (width, height, backdrop) in examples)
            {
                var image = RenderDesktop(preset.Design, backdrop, width, height);
                Require(ReadPixel(image, width / 2, height - 2).A == 255,
                    $"rendered catalog preset: {preset.Id} ({width} × {height})");
            }
        }

        Trace.WriteLine("PASS 60 visual presets rendered across standard, ultrawide and portrait canvases");
    }

    private static void VerifyZonePixels()
    {
        var zones = new PreviewDesign(100, 0, 0, new ZoneAppearance(Colors.Red, 100),
            new ZoneAppearance(Colors.Lime, 50), new ZoneAppearance(Colors.Blue, 0))
        { Finish = PreviewFinish.Solid };

        var baseline = zones with { Left = zones.Left with { Opacity = 0 }, Center = zones.Center with { Opacity = 0 } };
        var mixed = RenderDesktop(zones, PreviewBackdrop.Slate, (int)DesktopArt.Width, (int)DesktopArt.Height);
        var clear = RenderDesktop(baseline, PreviewBackdrop.Slate, (int)DesktopArt.Width, (int)DesktopArt.Height);
        Color background = ReadPixel(clear, 410, 600);
        Color middle = ReadPixel(mixed, 410, 600);
        Require(ReadPixel(mixed, 160, 600) == Colors.Red &&
                middle.G > background.G && middle.R < background.R &&
                ReadPixel(mixed, 900, 600) == ReadPixel(clear, 900, 600),
            "rendered pixels reflect independent 100%, 50% and 0% zone opacity");
        var withoutIcons = zones with { Left = zones.Left with { ShowIcons = false } };
        var hidden = RenderDesktop(withoutIcons, PreviewBackdrop.Slate, 1120, 630);
        Require(ReadPixel(hidden, 25, 600) == Colors.Red && ReadPixel(mixed, 25, 600) != Colors.Red,
            "zone icons can be hidden separately from the material");

        var adaptive = zones with { Finish = PreviewFinish.Adaptive };
        var dusk = RenderDesktop(adaptive, PreviewBackdrop.Dusk, 1120, 630);
        var day = RenderDesktop(adaptive, PreviewBackdrop.Daylight, 1120, 630);
        Require(ReadPixel(dusk, 160, 600) != ReadPixel(day, 160, 600), "adaptive material responds to backdrop");
    }

    private static Color ReadPixel(BitmapSource source, int x, int y)
    {
        byte[] pixel = new byte[4];
        source.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
        return Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]);
    }

    private static void VerifyPresetFiles(StudioViewModel viewModel)
    {
        var temporary = Directory.CreateTempSubdirectory("WinTkaa-Studio-");
        try
        {
            string image = Path.Combine(temporary.FullName, "style.png");
            WriteDesktop(image, viewModel.EditableDesign, PreviewBackdrop.Slate);
            using (var file = File.OpenRead(image))
            {
                var png = new PngBitmapDecoder(file, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                Require(png.Frames is [{ PixelWidth: 1920, PixelHeight: 1080 }], "full HD preview export");
            }
            WriteDesktop(image, viewModel.EditableDesign, PreviewBackdrop.Slate, 9d / 16);
            using (var file = File.OpenRead(image))
            {
                var png = new PngBitmapDecoder(file, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                Require(png.Frames is [{ PixelWidth: 1080, PixelHeight: 1920 }], "portrait preview export");
            }

            var sample = viewModel.EditableDesign with
            {
                Finish = PreviewFinish.Glass,
                Height = 68,
                Layout = PreviewLayout.WideRight,
                Left = viewModel.EditableDesign.Left with { ShowIcons = false }
            };
            const string name = "Вечер / Oqshom";
            string path = Path.Combine(temporary.FullName, "edited.wintkaa.json");
            StudioPresetFile.Write(path, name, sample);
            var parsed = StudioPresetFile.Read(path);
            Require(parsed == (name, sample), "preset import/export round trip");
            viewModel.AddPreset(parsed.Name, parsed.Design);
            viewModel.Family = "Custom";
            Require(viewModel.Cards is [{ IsCurrent: true }] && viewModel.PresetName == name &&
                    viewModel.EditableDesign == sample, "custom preset added to gallery");

            string preferencesPath = Path.Combine(temporary.FullName, "preferences.json");
            viewModel.CreatePreferencesSnapshot().Save(preferencesPath);
            var restored = StudioPreferences.Load(preferencesPath);
            var current = viewModel.SelectedMonitor!;
            Require(restored.SelectedMonitorId == current.Id && restored.Drafts.Count >= 2 &&
                    restored.Drafts[current.Id].Design.ToDesign() == sample &&
                    restored.Presets is [{ Name: name }] && restored.Presets[0].Design.ToDesign() == sample &&
                    restored.WorkspaceProfiles is [{ Name: "Работа" }, { Name: "Вечер" }] &&
                    restored.WorkspaceProfiles[1].Displays[1].Draft.Design.Width == 79,
                "persistent previews and user presets");

            File.WriteAllText(path, "{\"schemaVersion\":2}");
            bool rejected = false;
            try { StudioPresetFile.Read(path); }
            catch (InvalidDataException) { rejected = true; }
            Require(rejected, "invalid preset rejected");

            string presetId = viewModel.Cards[0].Preset.Id;
            viewModel.RenamePreset(presetId, "Новый вечер");
            Require(viewModel.Cards is [{ Name: "Новый вечер" }] &&
                    viewModel.PresetName == "Новый вечер" && viewModel.EditableDesign == sample,
                "rename custom preset and keep draft");
            viewModel.DeletePreset(presetId);
            Require(viewModel.Cards.Length == 60 && viewModel.EditableDesign == sample &&
                    viewModel.CreatePreferencesSnapshot().Presets.Length == 0,
                "delete custom preset and retain its current preview");
        }
        finally
        {
            temporary.Delete(recursive: true);
        }
    }

    private static async Task LayoutAsync(Window window)
    {
        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.Loaded);
    }

    private static async Task SaveAsync(Window window, string? directory, string name)
    {
        if (string.IsNullOrWhiteSpace(directory))
            return;

        await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ApplicationIdle);
        Directory.CreateDirectory(directory);
        WriteView(Path.Combine(directory, name), (FrameworkElement)window.Content);
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetWindowDpiAwarenessContext(nint window);

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AreDpiAwarenessContextsEqual(nint first, nint second);

    private static void Require(bool condition, string check)
    {
        if (!condition)
            throw new InvalidOperationException($"Studio smoke failed: {check}.");
    }
}
