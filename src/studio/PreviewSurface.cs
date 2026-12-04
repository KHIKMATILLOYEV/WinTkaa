// SPDX-License-Identifier: GPL-3.0-only
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace WinTkaa.Studio;

public sealed class PreviewSurface : FrameworkElement
{
    public static readonly DependencyProperty DesignProperty = DependencyProperty.Register(
        nameof(Design), typeof(PreviewDesign), typeof(PreviewSurface),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ThumbnailProperty = DependencyProperty.Register(
        nameof(Thumbnail), typeof(bool), typeof(PreviewSurface),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BackdropProperty = DependencyProperty.Register(
        nameof(Backdrop), typeof(PreviewBackdrop), typeof(PreviewSurface),
        new FrameworkPropertyMetadata(PreviewBackdrop.Dusk, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DetailProperty = DependencyProperty.Register(
        nameof(Detail), typeof(bool), typeof(PreviewSurface),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public bool Detail
    {
        get => (bool)GetValue(DetailProperty);
        set => SetValue(DetailProperty, value);
    }

    public PreviewBackdrop Backdrop
    {
        get => (PreviewBackdrop)GetValue(BackdropProperty);
        set => SetValue(BackdropProperty, value);
    }

    public PreviewDesign? Design
    {
        get => (PreviewDesign?)GetValue(DesignProperty);
        set => SetValue(DesignProperty, value);
    }

    public bool Thumbnail
    {
        get => (bool)GetValue(ThumbnailProperty);
        set => SetValue(ThumbnailProperty, value);
    }

    protected override void OnRender(DrawingContext context)
    {
        if (Design is null || RenderSize.Width <= 0 || RenderSize.Height <= 0)
            return;

        double visibleHeight = Detail ? 112 : DesktopArt.Height;
        double scale = Math.Min(RenderSize.Width / DesktopArt.Width, RenderSize.Height / visibleHeight);
        double width = DesktopArt.Width * scale;
        double height = visibleHeight * scale;
        context.PushTransform(new TranslateTransform((RenderSize.Width - width) / 2, (RenderSize.Height - height) / 2));
        context.PushTransform(new ScaleTransform(scale, scale));
        var bounds = new Rect(0, 0, DesktopArt.Width, visibleHeight);
        context.PushClip(new RectangleGeometry(bounds, 20, 20));
        if (Detail)
            context.PushTransform(new TranslateTransform(0, visibleHeight - DesktopArt.Height));
        DesktopArt.Draw(context, Design, Backdrop, Thumbnail);
        if (Detail)
            context.Pop();
        context.Pop();
        context.DrawRoundedRectangle(null, new Pen(DesktopArt.Brush(0x65718B), 2), bounds, 20, 20);
        context.Pop();
        context.Pop();
    }
}

internal static class DesktopArt
{
    internal const double Width = 1120;
    internal const double Height = 630;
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

    internal static DrawingBrush Texture(PreviewDesign design, PreviewBackdrop backdrop)
    {
        var art = new DrawingGroup();
        using (DrawingContext context = art.Open())
            Draw(context, design, backdrop, thumbnail: false);
        var texture = new DrawingBrush(art)
        {
            ViewboxUnits = BrushMappingMode.Absolute,
            Viewbox = Bounds,
            Stretch = Stretch.Fill
        };
        texture.Freeze();
        return texture;
    }

    internal static void Draw(DrawingContext context, PreviewDesign design, PreviewBackdrop backdrop, bool thumbnail)
    {
        context.DrawDrawing(Wallpapers[(int)backdrop]);

        if (!thumbnail)
        {
            var icon = new Rect(34, 32, 38, 40);
            context.DrawRoundedRectangle(Brush(0xA5B4D6), null, icon, 8, 8);
            context.DrawRoundedRectangle(Brush(0xDBE4FA), null, new Rect(43, 43, 20, 15), 3, 3);
            context.DrawLine(new Pen(Brush(0x7589B0), 2), new Point(43, 49), new Point(63, 49));
        }

        double panelWidth = Width * design.Width / 100;
        double leftEdge = (Width - panelWidth) / 2;
        double useGap = design.Gap * (thumbnail ? 1.3 : 1.8);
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
        double panelHeight = design.Height * (thumbnail ? 2.1 : 1);
        double bottom = thumbnail ? 122 : design.Width >= 99 && design.Radius < 3 ? 0 : 16;
        double y = Height - bottom - panelHeight;

        var left = new Rect(leftEdge, y, leftWidth, panelHeight);
        var center = new Rect(left.Right + useGap, y, centerWidth, panelHeight);
        var right = new Rect(center.Right + useGap, y, rightWidth, panelHeight);

        DrawZone(context, left, design.Left, design.Radius, design.Finish);
        DrawZone(context, center, design.Center, design.Radius, design.Finish);
        DrawZone(context, right, design.Right, design.Radius, design.Finish);

        double cy = center.Top + center.Height / 2;
        var leftInk = Ink(design.Left, backdrop);
        var centerInk = Ink(design.Center, backdrop);
        var rightInk = Ink(design.Right, backdrop);
        context.DrawRoundedRectangle(leftInk, null, new Rect(left.Left + 19, cy - 8, 16, 16), 5, 5);
        if (!thumbnail)
        {
            context.DrawEllipse(null, new Pen(leftInk, 2), new Point(left.Left + 53, cy - 2), 6, 6);
            context.DrawLine(new Pen(leftInk, 2), new Point(left.Left + 58, cy + 3), new Point(left.Left + 62, cy + 7));
        }

        for (int index = 0; index < AppColors.Length; index++)
        {
            double x = center.Left + center.Width / 2 + (index - 2) * 37;
            double iconSize = thumbnail ? 30 : 22;
            context.DrawRoundedRectangle(AppColors[index], null,
                new Rect(x - iconSize / 2, cy - iconSize / 2 - 2, iconSize, iconSize), 6, 6);
            context.DrawEllipse(Dark, null, new Point(x, cy - 2), 3, 3);
            if (index == 2)
                context.DrawRoundedRectangle(centerInk, null, new Rect(x - 5, cy + 14, 10, 2), 1, 1);
        }

        if (thumbnail)
        {
            context.DrawRoundedRectangle(rightInk, null, new Rect(right.Right - 43, cy - 6, 23, 12), 4, 4);
        }
        else
        {
            var clock = new FormattedText("09:41", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 17, rightInk, 1);
            context.DrawText(clock, new Point(right.Right - clock.Width - 18, cy - clock.Height / 2));
            var signal = new Pen(rightInk, 2);
            for (int bar = 0; bar < 3; bar++)
            {
                double x = right.Right - 78 + bar * 5;
                context.DrawLine(signal, new Point(x, cy + 5), new Point(x, cy - 1 - bar * 3));
            }
        }
    }

    private static void DrawZone(DrawingContext context, Rect bounds, ZoneAppearance zone, double radius, PreviewFinish finish)
    {
        byte alpha = (byte)Math.Round(255 * zone.Opacity / 100);
        if (alpha == 0)
            return;

        double rounding = Math.Min(radius, bounds.Height / 2);
        Color baseColor = Color.FromArgb(alpha, zone.Color.R, zone.Color.G, zone.Color.B);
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

    private static Brush Ink(ZoneAppearance zone, PreviewBackdrop backdrop)
    {
        double tint = 0.2126 * zone.Color.R + 0.7152 * zone.Color.G + 0.0722 * zone.Color.B;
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

public sealed class MonitorScene3D : ContentControl
{
    public static readonly DependencyProperty DesignProperty = DependencyProperty.Register(
        nameof(Design), typeof(PreviewDesign), typeof(MonitorScene3D),
        new PropertyMetadata(null, (target, _) => ((MonitorScene3D)target).UpdateTexture()));

    public static readonly DependencyProperty AngleProperty = DependencyProperty.Register(
        nameof(Angle), typeof(double), typeof(MonitorScene3D),
        new PropertyMetadata(-12d, (target, _) => ((MonitorScene3D)target).UpdateRotation()));

    public static readonly DependencyProperty BackdropProperty = DependencyProperty.Register(
        nameof(Backdrop), typeof(PreviewBackdrop), typeof(MonitorScene3D),
        new PropertyMetadata(PreviewBackdrop.Dusk, (target, _) => ((MonitorScene3D)target).UpdateTexture()));

    public PreviewBackdrop Backdrop
    {
        get => (PreviewBackdrop)GetValue(BackdropProperty);
        set => SetValue(BackdropProperty, value);
    }

    private readonly AxisAngleRotation3D rotation = new(new Vector3D(0, 1, 0), -12);
    private readonly GeometryModel3D display;
    private Point dragOrigin;
    private double dragAngle;

    public MonitorScene3D()
    {
        var monitor = new Model3DGroup
        {
            Transform = new RotateTransform3D(rotation, new Point3D(0, 0.25, 0))
        };
        var frame = new DiffuseMaterial(DesktopArt.Brush(0x42485A));
        var baseMaterial = new DiffuseMaterial(DesktopArt.Brush(0x677185));
        monitor.Children.Add(Box(-3.45, -1.73, -0.23, 6.9, 3.95, 0.27, frame));
        monitor.Children.Add(Box(-0.17, -2.48, -0.12, 0.34, 0.77, 0.29, frame));
        monitor.Children.Add(Box(-1.14, -2.54, -0.56, 2.28, 0.11, 1.3, baseMaterial));
        display = new GeometryModel3D(Plane(-3.3, -1.62, 0.042, 6.6, 3.72), null);
        monitor.Children.Add(display);

        var viewport = new Viewport3D
        {
            Camera = new PerspectiveCamera(
                new Point3D(0, 0.65, 11.6), new Vector3D(0, -0.98, -11.6), new Vector3D(0, 1, 0), 42),
            ClipToBounds = true,
            IsHitTestVisible = false
        };
        var scene = new Model3DGroup();
        scene.Children.Add(new AmbientLight(Color.FromRgb(137, 143, 163)));
        scene.Children.Add(new DirectionalLight(Color.FromRgb(200, 210, 239), new Vector3D(-1, -2, -3)));
        scene.Children.Add(monitor);
        viewport.Children.Add(new ModelVisual3D { Content = scene });
        Content = new Grid { Background = Brushes.Transparent, Children = { viewport } };
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        IsVisibleChanged += (_, _) => UpdateTexture();
        Cursor = Cursors.Hand;
    }

    public PreviewDesign? Design
    {
        get => (PreviewDesign?)GetValue(DesignProperty);
        set => SetValue(DesignProperty, value);
    }

    public double Angle
    {
        get => (double)GetValue(AngleProperty);
        set => SetValue(AngleProperty, value);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs args)
    {
        base.OnMouseLeftButtonDown(args);
        if (CaptureMouse())
        {
            dragOrigin = args.GetPosition(this);
            dragAngle = Angle;
            Cursor = Cursors.SizeWE;
            args.Handled = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs args)
    {
        base.OnMouseMove(args);
        if (IsMouseCaptured && args.LeftButton == MouseButtonState.Pressed)
        {
            double offset = args.GetPosition(this).X - dragOrigin.X;
            SetCurrentValue(AngleProperty, Math.Clamp(Math.Round(dragAngle + offset * 0.24), -40, 40));
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs args)
    {
        base.OnMouseLeftButtonUp(args);
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
            args.Handled = true;
        }
    }

    protected override void OnLostMouseCapture(MouseEventArgs args)
    {
        base.OnLostMouseCapture(args);
        Cursor = Cursors.Hand;
    }

    private void UpdateTexture()
    {
        if (Design is not { } design || !IsVisible)
            return;

        var screen = new MaterialGroup();
        screen.Children.Add(new DiffuseMaterial(Brushes.Black));
        screen.Children.Add(new EmissiveMaterial(DesktopArt.Texture(design, Backdrop)));
        screen.Freeze();
        display.Material = screen;
    }

    private void UpdateRotation() => rotation.Angle = Angle;

    private static MeshGeometry3D Plane(double x, double y, double z, double width, double height) => new()
    {
        Positions =
        [
            new Point3D(x, y, z), new Point3D(x + width, y, z),
            new Point3D(x + width, y + height, z), new Point3D(x, y + height, z)
        ],
        TriangleIndices = [0, 1, 2, 0, 2, 3],
        TextureCoordinates = [new Point(0, 1), new Point(1, 1), new Point(1, 0), new Point(0, 0)]
    };

    private static GeometryModel3D Box(double x, double y, double z,
        double width, double height, double depth, Material material)
    {
        var mesh = new MeshGeometry3D
        {
            Positions =
            [
                new Point3D(x, y, z + depth), new Point3D(x + width, y, z + depth),
                new Point3D(x + width, y + height, z + depth), new Point3D(x, y + height, z + depth),
                new Point3D(x, y, z), new Point3D(x + width, y, z),
                new Point3D(x + width, y + height, z), new Point3D(x, y + height, z)
            ],
            TriangleIndices =
            [
                0, 1, 2, 0, 2, 3, 5, 4, 7, 5, 7, 6, 4, 0, 3, 4, 3, 7,
                1, 5, 6, 1, 6, 2, 3, 2, 6, 3, 6, 7, 4, 5, 1, 4, 1, 0
            ]
        };
        mesh.Freeze();
        return new GeometryModel3D(mesh, material);
    }
}
