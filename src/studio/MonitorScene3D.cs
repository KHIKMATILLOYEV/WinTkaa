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
