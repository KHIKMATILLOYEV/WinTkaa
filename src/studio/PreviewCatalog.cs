// SPDX-License-Identifier: GPL-3.0-only
using System.Windows.Media;

namespace WinTkaa.Studio;

public enum PreviewFinish { Matte, Glass, Gradient, Metallic, Solid, Adaptive }
public enum PreviewBackdrop { Dusk, Daylight, Slate }
public enum PreviewLayout { Balanced, WideCenter, WideLeft, WideRight }
public enum PreviewAspect { MatchDisplay, Landscape, Ultrawide, Portrait }
public enum PreviewZone { Left, Center, Right }
public enum PreviewQuality { Low, High }

public sealed record ZoneAppearance(Color Color, double Opacity)
{
    public bool ShowIcons { get; init; } = true;
}

public sealed record PreviewDesign(double Width, double Radius, double Gap,
    ZoneAppearance Left, ZoneAppearance Center, ZoneAppearance Right)
{
    public double Height { get; init; } = 56;
    public PreviewFinish Finish { get; init; } = PreviewFinish.Matte;
    public PreviewLayout Layout { get; init; }
}

internal sealed record StudioPreset(string Id, string Name, string Family, PreviewDesign Design);

internal static class PreviewCatalog
{
    public static readonly StudioPreset[] Presets =
    [
        Preset("crystal-clear", "Crystal Clear", "Glass", 96, 12, 2, 0xD8EAFF, 24, 32, 24),
        Preset("frosted-ice", "Frosted Ice", "Glass", 93, 18, 3, 0xB8DFFF, 50, 62, 46),
        Preset("arctic-glass", "Arctic Glass", "Glass", 84, 28, 4, 0x98F4F7, 40, 56, 40),
        Preset("smoked-glass", "Smoked Glass", "Glass", 98, 6, 0, 0x121D2F, 74, 81, 74),
        Preset("pearl-veil", "Pearl Veil", "Glass", 91, 20, 5, 0xEADAF2, 45, 52, 39),
        Preset("midnight-glass", "Midnight Glass", "Glass", 91, 20, 4, 0x1C2547, 54, 71, 60, 0x353561),
        Preset("pure-line", "Pure Line", "Minimal", 100, 0, 0, 0x111820, 52, 52, 52, height: 40),
        Preset("invisible", "Invisible", "Minimal", 100, 0, 0, 0x141D2C, 0, 0, 0),
        Preset("compact-mono", "Compact Mono", "Minimal", 70, 6, 2, 0x202630, 91, 95, 91),
        Preset("soft-edge", "Soft Edge", "Minimal", 92, 12, 1, 0x343D53, 47, 63, 47),
        Preset("paper-strip", "Paper Strip", "Minimal", 100, 0, 0, 0xE5E7EC, 95, 100, 95),
        Preset("bare-essentials", "Bare Essentials", "Minimal", 82, 9, 3, 0x283449, 22, 48, 22),
        Preset("float-center", "Float Center", "Dock", 81, 28, 12, 0x121A2F, 0, 85, 0, 0x232E50),
        Preset("twin-dock", "Twin Dock", "Dock", 92, 26, 13, 0x162C46, 82, 81, 0, 0x203A5B),
        Preset("capsule-dock", "Capsule Dock", "Dock", 75, 32, 1, 0x26294A, 88, 92, 88),
        Preset("split-dock", "Split Dock", "Dock", 88, 26, 16, 0x202D47, 79, 85, 81, 0x3D3A6A),
        Preset("compact-island", "Compact Island", "Dock", 68, 20, 8, 0x172638, 62, 89, 60, height: 48),
        Preset("horizon-dock", "Horizon Dock", "Dock", 97, 30, 8, 0x10394A, 48, 78, 60, 0x135C60),
        Preset("violet-wave", "Violet Wave", "Aurora", 88, 25, 8, 0x312852, 76, 88, 76, 0x504480, 0x293757),
        Preset("cyan-horizon", "Cyan Horizon", "Aurora", 94, 18, 5, 0x184354, 61, 84, 62, 0x26667A),
        Preset("emerald-mist", "Emerald Mist", "Aurora", 90, 22, 6, 0x173D3D, 72, 83, 75, 0x365A58),
        Preset("amber-dusk", "Amber Dusk", "Aurora", 90, 24, 6, 0x653750, 76, 90, 80, 0x964C51, height: 60),
        Preset("solar-bloom", "Solar Bloom", "Aurora", 87, 25, 4, 0x79474B, 66, 82, 64, 0xAA6958),
        Preset("polar-night", "Polar Night", "Aurora", 96, 14, 7, 0x16243D, 76, 86, 78, 0x2B3E68),
        Preset("graphite-office", "Graphite Office", "Professional", 100, 2, 0, 0x252C36, 96, 98, 96),
        Preset("slate-desk", "Slate Desk", "Professional", 96, 10, 2, 0x414B5C, 82, 94, 82),
        Preset("ivory-work", "Ivory Work", "Professional", 94, 12, 3, 0xE3DEDA, 94, 98, 90),
        Preset("navy-executive", "Navy Executive", "Professional", 97, 9, 2, 0x172840, 98, 100, 98),
        Preset("steel-studio", "Steel Studio", "Professional", 94, 13, 3, 0x506179, 86, 96, 89),
        Preset("focus-line", "Focus Line", "Professional", 91, 8, 7, 0x223547, 41, 93, 54),
        Preset("stealth", "Stealth", "Gaming", 97, 3, 1, 0x111319, 97, 100, 97),
        Preset("arena-cyan", "Arena Cyan", "Gaming", 89, 10, 7, 0x113F4C, 84, 94, 84, 0x126279),
        Preset("crimson-pulse", "Crimson Pulse", "Gaming", 89, 8, 7, 0x461923, 82, 95, 85, 0x802B3E),
        Preset("tactical-graphite", "Tactical Graphite", "Gaming", 92, 6, 4, 0x292F34, 89, 95, 89, 0x3C414E),
        Preset("ultra-focus", "Ultra Focus", "Gaming", 78, 9, 12, 0x212B4A, 25, 99, 38, 0x354678),
        Preset("night-match", "Night Match", "Gaming", 92, 17, 6, 0x21203D, 87, 98, 87, 0x423357),
        Preset("brushed-silver", "Brushed Silver", "Metallic", 93, 14, 3, 0xBCC6D2, 84, 99, 84),
        Preset("titanium", "Titanium", "Metallic", 91, 12, 3, 0x606C7F, 89, 98, 87),
        Preset("obsidian-metal", "Obsidian Metal", "Metallic", 95, 12, 3, 0x242732, 92, 100, 91),
        Preset("copper-edge", "Copper Edge", "Metallic", 89, 13, 5, 0x663F3C, 82, 95, 88, 0x925B48),
        Preset("platinum", "Platinum", "Metallic", 89, 17, 6, 0xD4DAE5, 93, 100, 92),
        Preset("dark-chrome", "Dark Chrome", "Metallic", 96, 11, 7, 0x374056, 82, 99, 87),
        Preset("triple-island", "Triple Island", "Segmented", 88, 31, 16, 0x282752, 80, 94, 81, 0x49417B),
        Preset("left-accent", "Left Accent", "Segmented", 95, 17, 11, 0x595192, 94, 82, 67, 0x222B4E),
        Preset("center-focus", "Center Focus", "Segmented", 92, 25, 15, 0x162A3F, 49, 97, 54, 0x404F76),
        Preset("tray-capsule", "Tray Capsule", "Segmented", 96, 28, 14, 0x2A3145, 52, 68, 94, 0x444968, 0x635694),
        Preset("asymmetric-balance", "Asymmetric Balance", "Segmented", 90, 17, 13, 0x194357, 90, 72, 42, 0x214163),
        Preset("dual-ribbon", "Dual Ribbon", "Segmented", 98, 13, 12, 0x4E355E, 91, 26, 92, 0x232D47, 0x2E596E),
        Preset("wallpaper-harmony", "Wallpaper Harmony", "Adaptive", 91, 20, 5, 0x284969, 65, 77, 66, 0x494574),
        Preset("daylight", "Daylight", "Adaptive", 95, 12, 3, 0xF0E7DA, 83, 93, 86),
        Preset("midnight-adaptive", "Midnight Adaptive", "Adaptive", 94, 14, 4, 0x1A2644, 77, 87, 77),
        Preset("cinema-dark", "Cinema Dark", "Adaptive", 100, 0, 0, 0x080C15, 83, 88, 83),
        Preset("work-play", "Work / Play", "Adaptive", 88, 24, 7, 0x283B57, 70, 86, 72, 0x553C72),
        Preset("battery-calm", "Battery Calm", "Adaptive", 98, 6, 1, 0x252E42, 89, 94, 92),
        Preset("high-contrast-dark", "High Contrast Dark", "Accessibility", 100, 0, 2, 0x060A10, 100, 100, 100),
        Preset("high-contrast-light", "High Contrast Light", "Accessibility", 100, 0, 2, 0xFCFCFF, 100, 100, 100),
        Preset("large-targets", "Large Targets", "Accessibility", 100, 15, 6, 0x293C60, 100, 100, 100, height: 74),
        Preset("clear-labels", "Clear Labels", "Accessibility", 97, 6, 3, 0x1A2540, 100, 100, 100, height: 66),
        Preset("calm-motion", "Calm Motion", "Accessibility", 95, 14, 4, 0x24394A, 90, 95, 90),
        Preset("solid-readable", "Solid Readable", "Accessibility", 100, 8, 3, 0x101F38, 100, 100, 100)
    ];

    public static StudioPreset Default => Presets[18];
    public static PreviewDesign ReferenceDesign =>
        new(100, 0, 0, new ZoneAppearance(ToColor(0x263041), 94),
            new ZoneAppearance(ToColor(0x263041), 94), new ZoneAppearance(ToColor(0x263041), 94));

    private static StudioPreset Preset(string id, string name, string family, double width,
        double radius, double gap, int tint, double left, double center, double right,
        int? centerTint = null, int? rightTint = null, double height = 56) =>
        new(id, name, family, new PreviewDesign(width, radius, gap,
            new ZoneAppearance(ToColor(tint), left),
            new ZoneAppearance(ToColor(centerTint ?? tint), center),
            new ZoneAppearance(ToColor(rightTint ?? tint), right))
        {
            Height = height,
            Layout = id switch
            {
                "float-center" or "center-focus" or "compact-island" or "ultra-focus" => PreviewLayout.WideCenter,
                "left-accent" or "asymmetric-balance" => PreviewLayout.WideLeft,
                "tray-capsule" => PreviewLayout.WideRight,
                _ => PreviewLayout.Balanced
            },
            Finish = family switch
            {
                "Glass" => PreviewFinish.Glass,
                "Aurora" => PreviewFinish.Gradient,
                "Metallic" => PreviewFinish.Metallic,
                "Accessibility" => PreviewFinish.Solid,
                "Adaptive" => PreviewFinish.Adaptive,
                _ => PreviewFinish.Matte
            }
        });

    private static Color ToColor(int rgb) =>
        Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
