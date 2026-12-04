// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace WinTkaa.Studio;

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

    public static readonly DependencyProperty AspectRatioProperty = DependencyProperty.Register(
        nameof(AspectRatio), typeof(double), typeof(MonitorScene3D),
        new PropertyMetadata(DesktopArt.DefaultAspect, (target, _) =>
        {
            var scene = (MonitorScene3D)target;
            scene.UpdateGeometry();
            scene.UpdateTexture();
        }));

    public static readonly DependencyProperty FocusedZoneProperty = DependencyProperty.Register(
        nameof(FocusedZone), typeof(PreviewZone?), typeof(MonitorScene3D),
        new PropertyMetadata(null, (target, _) => ((MonitorScene3D)target).UpdateTexture()));

    public static readonly DependencyProperty SelectZoneCommandProperty = DependencyProperty.Register(
        nameof(SelectZoneCommand), typeof(ICommand), typeof(MonitorScene3D));

    public PreviewZone? FocusedZone
    {
        get => (PreviewZone?)GetValue(FocusedZoneProperty);
        set => SetValue(FocusedZoneProperty, value);
    }

    public ICommand? SelectZoneCommand
    {
        get => (ICommand?)GetValue(SelectZoneCommandProperty);
        set => SetValue(SelectZoneCommandProperty, value);
    }

    public double AspectRatio
    {
        get => (double)GetValue(AspectRatioProperty);
        set => SetValue(AspectRatioProperty, value);
    }

    public PreviewBackdrop Backdrop
    {
        get => (PreviewBackdrop)GetValue(BackdropProperty);
        set => SetValue(BackdropProperty, value);
    }

    private readonly AxisAngleRotation3D rotation = new(new Vector3D(0, 1, 0), -12);
    private readonly GeometryModel3D display = new();
    private readonly Model3DGroup monitor = new();
    private readonly Viewport3D viewport;
    private readonly DiffuseMaterial frame = new(DesktopArt.Brush(0x42485A));
    private readonly DiffuseMaterial baseMaterial = new(DesktopArt.Brush(0x677185));
    private Point dragOrigin;
    private double dragAngle;
    private bool dragging;

    public MonitorScene3D()
    {
        monitor.Transform = new RotateTransform3D(rotation, new Point3D(0, 0.25, 0));
        UpdateGeometry();

        viewport = new Viewport3D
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
            dragging = false;
            args.Handled = true;
        }
    }

    protected override void OnMouseMove(MouseEventArgs args)
    {
        base.OnMouseMove(args);
        if (IsMouseCaptured && args.LeftButton == MouseButtonState.Pressed)
        {
            var delta = args.GetPosition(this) - dragOrigin;
            if (!dragging && delta.Length < 4)
                return;
            dragging = true;
            Cursor = Cursors.SizeWE;
            SetCurrentValue(AngleProperty, Math.Clamp(Math.Round(dragAngle + delta.X * 0.24), -40, 40));
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs args)
    {
        base.OnMouseLeftButtonUp(args);
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
            if (!dragging && SelectZoneCommand is { } select && ZoneAt(args.GetPosition(this)) is { } zone &&
                select.CanExecute(zone))
                select.Execute(zone);
            args.Handled = true;
        }
    }

    protected override void OnLostMouseCapture(MouseEventArgs args)
    {
        base.OnLostMouseCapture(args);
        Cursor = Cursors.Hand;
    }

    internal PreviewZone? ZoneAt(Point point)
    {
        if (Design is not { } design || !IsVisible)
            return null;

        PreviewZone? zone = null;
        VisualTreeHelper.HitTest(viewport, null, hit =>
        {
            if (hit is not RayMeshGeometry3DHitTestResult mesh || !ReferenceEquals(mesh.ModelHit, display))
                return HitTestResultBehavior.Continue;

            var texture = mesh.MeshHit.TextureCoordinates;
            Point first = texture[mesh.VertexIndex1];
            Point second = texture[mesh.VertexIndex2];
            Point third = texture[mesh.VertexIndex3];
            double u = first.X * mesh.VertexWeight1 + second.X * mesh.VertexWeight2 + third.X * mesh.VertexWeight3;
            double v = first.Y * mesh.VertexWeight1 + second.Y * mesh.VertexWeight2 + third.Y * mesh.VertexWeight3;
            zone = DesktopArt.Layout(design, thumbnail: false, AspectRatio)
                .At(new Point(u * DesktopArt.CanvasWidth(AspectRatio), v * DesktopArt.Height));
            return HitTestResultBehavior.Stop;
        }, new PointHitTestParameters(TranslatePoint(point, viewport)));
        return zone;
    }

    private void UpdateGeometry()
    {
        const double heightLimit = 3.72;
        const double widthLimit = 6.6;
        double width = Math.Min(widthLimit, heightLimit * AspectRatio);
        double height = width / AspectRatio;
        double x = -width / 2;
        double y = 0.24 - height / 2;
        double baseWidth = Math.Min(2.28, width * 0.70);
        monitor.Children.Clear();
        monitor.Children.Add(Box(x - 0.15, y - 0.11, -0.23, width + 0.30, height + 0.23, 0.27, frame));
        monitor.Children.Add(Box(-0.17, y - 0.86, -0.12, 0.34, 0.77, 0.29, frame));
        monitor.Children.Add(Box(-baseWidth / 2, y - 0.92, -0.56, baseWidth, 0.11, 1.3, baseMaterial));
        display.Geometry = Plane(x, y, 0.042, width, height);
        monitor.Children.Add(display);
    }

    private void UpdateTexture()
    {
        if (Design is not { } design || !IsVisible)
            return;

        var screen = new MaterialGroup();
        screen.Children.Add(new DiffuseMaterial(Brushes.Black));
        var outline = TryFindResource("AccentBrush") as Brush ?? Brushes.White;
        screen.Children.Add(new EmissiveMaterial(DesktopArt.Texture(design, Backdrop, AspectRatio, FocusedZone, outline)));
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
