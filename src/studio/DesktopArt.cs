// SPDX-License-Identifier: GPL-3.0-only
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace WinTkaa.Studio;

internal readonly record struct PanelBounds(Rect Left, Rect Center, Rect Right)
{
    public Rect For(PreviewZone zone) => zone switch
    {
        PreviewZone.Left => Left,
        PreviewZone.Center => Center,
        _ => Right
    };

    public PreviewZone? At(Point point)
    {
        if (Left.Contains(point))
            return PreviewZone.Left;
        if (Center.Contains(point))
            return PreviewZone.Center;
        return Right.Contains(point) ? PreviewZone.Right : null;
    }
}

internal static class DesktopArt
{
    internal const double Width = 1120;
    internal const double Height = 630;
    internal const double DefaultAspect = Width / Height;

    internal static double CanvasWidth(double aspect) => Height * Math.Clamp(aspect, 0.45, 3.6);
    private static readonly Rect Bounds = new(0, 0, Width, Height);

    private static readonly Drawing[] Wallpapers =
    [
        CreateWallpaper(
            [0x101927, 0x25334A, 0x3D466C, 0x233046, 0x52617A, 0x7A7399, 0x1A263E, 0x313E61, 0x5A507D,
             0x26334B, 0x4B5378, 0x766391, 0x19283F, 0x303A5A, 0x4B416C, 0x111C30, 0x26344C, 0x41385B]),
        CreateWallpaper(
            [0xD7DEE9, 0xF1E9E5, 0xF9DAC6, 0xCCCDDB, 0xEEDCD7, 0xF5C1B3, 0xCFD9E4, 0xE1DCEB, 0xEFD0D2,
             0xB6BBCF, 0xD0CBDC, 0xF0DFDF, 0xC0CEE0, 0xD1D7E5, 0xE6D1D6, 0xAAB8CE, 0xBDC5D8, 0xD5D2E0]),
        CreateWallpaper(
            [0x263237, 0x3E4D4F, 0x697572, 0x2F3D41, 0x596C69, 0x839589, 0x283738, 0x425853, 0x6D8173,
             0x354343, 0x4A625C, 0x697B68, 0x263937, 0x435B55, 0x566A56, 0x1F2C2E, 0x384D48, 0x435B48])
    ];
    private static readonly Brush Pale = Brush(0xEEEBFD);
    private static readonly Brush Dark = Brush(0x192419);
    private static readonly Brush[] AppColors =
        [Brush(0xCAE3DB), Brush(0xC9CEE2), Brush(0xD7C8EA), Brush(0xE5C69F), Brush(0xBDDCDF)];

    internal static DrawingBrush Texture(PreviewDesign design, PreviewBackdrop backdrop, double aspect,
        PreviewZone? focusedZone, Brush outline)
    {
        var art = new DrawingGroup();
        using (DrawingContext context = art.Open())
        {
            Draw(context, design, backdrop, thumbnail: false, aspect);
            if (focusedZone is { } zone)
                DrawFocus(context, design, zone, aspect, outline, 6);
        }
        var texture = new DrawingBrush(art)
        {
            ViewboxUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, CanvasWidth(aspect), Height),
            Stretch = Stretch.Fill
        };
        texture.Freeze();
        return texture;
    }

    internal static void Draw(DrawingContext context, PreviewDesign design, PreviewBackdrop backdrop,
        bool thumbnail, double aspect = DefaultAspect)
    {
        double width = CanvasWidth(aspect);
        double iconScale = Math.Min(1, width / Width);
        context.PushTransform(new ScaleTransform(width / Width, 1));
        context.DrawDrawing(Wallpapers[(int)backdrop]);
        context.Pop();

        if (!thumbnail)
        {
            context.PushTransform(new ScaleTransform(iconScale, iconScale));
            var icon = new Rect(34, 32, 38, 40);
            context.DrawRoundedRectangle(Brush(0xA5B4D6), null, icon, 8, 8);
            context.DrawRoundedRectangle(Brush(0xDBE4FA), null, new Rect(43, 43, 20, 15), 3, 3);
            context.DrawLine(new Pen(Brush(0x7589B0), 2), new Point(43, 49), new Point(63, 49));
            context.Pop();
        }

        var (left, center, right) = Layout(design, thumbnail, aspect);
        DrawZone(context, left, design.Left, design.Radius * iconScale, design.Finish, backdrop);
        DrawZone(context, center, design.Center, design.Radius * iconScale, design.Finish, backdrop);
        DrawZone(context, right, design.Right, design.Radius * iconScale, design.Finish, backdrop);

        double cy = center.Top + center.Height / 2;
        var leftInk = Ink(design.Left, backdrop, design.Finish);
        var centerInk = Ink(design.Center, backdrop, design.Finish);
        var rightInk = Ink(design.Right, backdrop, design.Finish);
        if (design.Left.ShowIcons)
        {
            context.PushTransform(new TranslateTransform(left.Left, cy));
            context.PushTransform(new ScaleTransform(iconScale, iconScale));
            context.DrawRoundedRectangle(leftInk, null, new Rect(19, -8, 16, 16), 5, 5);
            if (!thumbnail)
            {
                context.DrawEllipse(null, new Pen(leftInk, 2), new Point(53, -2), 6, 6);
                context.DrawLine(new Pen(leftInk, 2), new Point(58, 3), new Point(62, 7));
            }
            context.Pop();
            context.Pop();
        }

        if (design.Center.ShowIcons)
        {
            context.PushTransform(new TranslateTransform(center.Left + center.Width / 2, cy));
            context.PushTransform(new ScaleTransform(iconScale, iconScale));
            for (int index = 0; index < AppColors.Length; index++)
            {
                double x = (index - 2) * 37;
                double iconSize = thumbnail ? 30 : 22;
                context.DrawRoundedRectangle(AppColors[index], null,
                    new Rect(x - iconSize / 2, -iconSize / 2 - 2, iconSize, iconSize), 6, 6);
                context.DrawEllipse(Dark, null, new Point(x, -2), 3, 3);
                if (index == 2)
                    context.DrawRoundedRectangle(centerInk, null, new Rect(x - 5, 14, 10, 2), 1, 1);
            }
            context.Pop();
            context.Pop();
        }

        if (design.Right.ShowIcons)
        {
            context.PushTransform(new TranslateTransform(right.Right, cy));
            context.PushTransform(new ScaleTransform(iconScale, iconScale));
            if (thumbnail)
            {
                context.DrawRoundedRectangle(rightInk, null, new Rect(-43, -6, 23, 12), 4, 4);
            }
            else
            {
                var clock = new FormattedText("09:41", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"), 17, rightInk, 1);
                context.DrawText(clock, new Point(-clock.Width - 18, -clock.Height / 2));
                var signal = new Pen(rightInk, 2);
                for (int bar = 0; bar < 3; bar++)
                {
                    double x = -78 + bar * 5;
                    context.DrawLine(signal, new Point(x, 5), new Point(x, -1 - bar * 3));
                }
            }
            context.Pop();
            context.Pop();
        }
    }

    internal static PanelBounds Layout(PreviewDesign design, bool thumbnail, double aspect)
    {
        double width = CanvasWidth(aspect);
        double iconScale = Math.Min(1, width / Width);
        double panelWidth = width * design.Width / 100;
        double leftEdge = (width - panelWidth) / 2;
        double useGap = design.Gap * iconScale * (thumbnail ? 1.3 : 1.8);
        (double leftWeight, double centerWeight) = design.Layout switch
        {
            PreviewLayout.WideCenter => (0.16, 0.68),
            PreviewLayout.WideLeft => (0.42, 0.40),
            PreviewLayout.WideRight => (0.18, 0.40),
            _ => (0.27, 0.46)
        };
        double zonedWidth = panelWidth - 2 * useGap;
        double leftWidth = zonedWidth * leftWeight;
        double centerWidth = zonedWidth * centerWeight;
        double rightWidth = zonedWidth - leftWidth - centerWidth;
        double panelHeight = design.Height * Math.Max(0.52, iconScale) * (thumbnail ? 2.1 : 1);
        double bottom = thumbnail ? 122 : design.Width >= 99 && design.Radius < 3 ? 0 : 16;
        double y = Height - bottom - panelHeight;

        var left = new Rect(leftEdge, y, leftWidth, panelHeight);
        var center = new Rect(left.Right + useGap, y, centerWidth, panelHeight);
        var right = new Rect(center.Right + useGap, y, rightWidth, panelHeight);
        return new PanelBounds(left, center, right);

    }

    internal static void DrawFocus(DrawingContext context, PreviewDesign design,
        PreviewZone zone, double aspect, Brush outline, double stroke)
    {
        var bounds = Layout(design, thumbnail: false, aspect).For(zone);
        double radius = Math.Min(design.Radius * Math.Min(1, CanvasWidth(aspect) / Width), bounds.Height / 2);
        context.DrawRoundedRectangle(null, new Pen(outline, stroke), bounds, radius, radius);
    }

    private static void DrawZone(DrawingContext context, Rect bounds, ZoneAppearance zone, double radius,
        PreviewFinish finish, PreviewBackdrop backdrop)
    {
        byte alpha = (byte)Math.Round(255 * zone.Opacity / 100);
        if (alpha == 0)
            return;

        double rounding = Math.Min(radius, bounds.Height / 2);
        Color tone = MaterialTint(zone.Color, backdrop, finish);
        Color baseColor = Color.FromArgb(alpha, tone.R, tone.G, tone.B);
        Brush fill = finish switch
        {
            PreviewFinish.Glass => new LinearGradientBrush(Mix(baseColor, Colors.White, 0.26), baseColor, 95),
            PreviewFinish.Gradient => new LinearGradientBrush(Mix(baseColor, Color.FromRgb(188, 148, 242), 0.32),
                Mix(baseColor, Color.FromRgb(56, 166, 184), 0.27), 25),
            PreviewFinish.Metallic => new LinearGradientBrush(new GradientStopCollection
            {
                new(Mix(baseColor, Colors.White, 0.38), 0),
                new(baseColor, 0.46),
                new(Mix(baseColor, Colors.White, 0.18), 0.52),
                new(Mix(baseColor, Colors.Black, 0.18), 1)
            }, new Point(0, 0), new Point(0, 1)),
            _ => new SolidColorBrush(baseColor)
        };
        byte edgeAlpha = finish switch
        {
            PreviewFinish.Glass or PreviewFinish.Metallic => (byte)(alpha * 0.53),
            PreviewFinish.Solid => (byte)(alpha * 0.75),
            _ => (byte)(alpha / 3)
        };
        var edge = new SolidColorBrush(Color.FromArgb(edgeAlpha, 224, 220, 250));
        context.DrawRoundedRectangle(fill, new Pen(edge, 1.6), bounds, rounding, rounding);
    }

    private static Color Mix(Color source, Color other, double weight) => Color.FromArgb(source.A,
        (byte)Math.Round(source.R + (other.R - source.R) * weight),
        (byte)Math.Round(source.G + (other.G - source.G) * weight),
        (byte)Math.Round(source.B + (other.B - source.B) * weight));

    private static Color MaterialTint(Color color, PreviewBackdrop backdrop, PreviewFinish finish)
    {
        if (finish != PreviewFinish.Adaptive)
            return color;

        Color sample = backdrop switch
        {
            PreviewBackdrop.Daylight => Color.FromRgb(216, 186, 208),
            PreviewBackdrop.Slate => Color.FromRgb(95, 138, 113),
            _ => Color.FromRgb(87, 85, 151)
        };
        return Mix(color, sample, 0.37);
    }

    private static Brush Ink(ZoneAppearance zone, PreviewBackdrop backdrop, PreviewFinish finish)
    {
        Color tone = MaterialTint(zone.Color, backdrop, finish);
        double tint = 0.2126 * tone.R + 0.7152 * tone.G + 0.0722 * tone.B;
        double background = backdrop == PreviewBackdrop.Daylight ? 188 : 53;
        return background + (tint - background) * zone.Opacity / 100 > 125 ? Dark : Pale;
    }

    private static Drawing CreateWallpaper(int[] shades)
    {
        var drawing = new DrawingGroup();
        using (DrawingContext context = drawing.Open())
        {
            context.PushClip(new RectangleGeometry(Bounds));
            context.DrawRectangle(Gradient(shades[0], shades[1], shades[2]), null, Bounds);
            context.DrawGeometry(Gradient(shades[3], shades[4], shades[5]), null, Geometry.Parse(
                "M -90,432 C 157,260 339,92 521,49 C 710,3 793,147 923,138 C 1006,132 1091,52 1190,22 L 1190,680 L -90,680 Z"));
            context.DrawGeometry(Gradient(shades[6], shades[7], shades[8]), null, Geometry.Parse(
                "M -62,470 C 148,383 238,206 438,169 C 662,125 735,298 911,245 C 1000,215 1095,131 1184,106 L 1184,680 L -62,680 Z"));
            context.DrawGeometry(Gradient(shades[9], shades[10], shades[11]), null, Geometry.Parse(
                "M -78,514 C 156,476 315,274 519,259 C 682,247 767,345 925,306 C 1013,284 1111,208 1191,180 L 1191,680 L -78,680 Z"));
            context.DrawGeometry(Gradient(shades[12], shades[13], shades[14]), null, Geometry.Parse(
                "M -68,590 C 179,554 302,423 515,387 C 708,349 801,443 974,368 C 1059,331 1135,300 1191,273 L 1191,680 L -68,680 Z"));
            context.DrawGeometry(Gradient(shades[15], shades[16], shades[17]), null, Geometry.Parse(
                "M -74,663 C 236,611 346,535 573,503 C 759,477 854,524 1035,444 C 1104,416 1146,399 1200,371 L 1200,680 L -74,680 Z"));
            var glint = new Pen(new SolidColorBrush(Color.FromArgb(57, 226, 218, 253)), 1.6);
            context.DrawGeometry(null, glint, Geometry.Parse(
                "M 0,490 C 186,426 314,274 519,259 C 682,247 767,345 925,306 C 1009,285 1073,226 1120,213"));
            context.Pop();
        }
        drawing.Freeze();
        return drawing;
    }

    private static LinearGradientBrush Gradient(int start, int middle, int end) => new(
        new GradientStopCollection
        {
            new(Brush(start).Color, 0),
            new(Brush(middle).Color, 0.57),
            new(Brush(end).Color, 1)
        }, new Point(0.1, 0.8), new Point(0.74, 0.1));

    internal static SolidColorBrush Brush(int rgb) =>
        new(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
}
