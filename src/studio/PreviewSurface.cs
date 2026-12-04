// SPDX-License-Identifier: GPL-3.0-only
using System.Windows;
using System.Windows.Media;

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

    public static readonly DependencyProperty AspectRatioProperty = DependencyProperty.Register(
        nameof(AspectRatio), typeof(double), typeof(PreviewSurface),
        new FrameworkPropertyMetadata(DesktopArt.DefaultAspect, FrameworkPropertyMetadataOptions.AffectsRender));

    public double AspectRatio
    {
        get => (double)GetValue(AspectRatioProperty);
        set => SetValue(AspectRatioProperty, value);
    }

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
        double canvasWidth = DesktopArt.CanvasWidth(AspectRatio);
        double scale = Math.Min(RenderSize.Width / canvasWidth, RenderSize.Height / visibleHeight);
        double width = canvasWidth * scale;
        double height = visibleHeight * scale;
        context.PushTransform(new TranslateTransform((RenderSize.Width - width) / 2, (RenderSize.Height - height) / 2));
        context.PushTransform(new ScaleTransform(scale, scale));
        var bounds = new Rect(0, 0, canvasWidth, visibleHeight);
        context.PushClip(new RectangleGeometry(bounds, 20, 20));
        if (Detail)
            context.PushTransform(new TranslateTransform(0, visibleHeight - DesktopArt.Height));
        DesktopArt.Draw(context, Design, Backdrop, Thumbnail, AspectRatio);
        if (Detail)
            context.Pop();
        context.Pop();
        context.DrawRoundedRectangle(null, new Pen(DesktopArt.Brush(0x65718B), 2), bounds, 20, 20);
        context.Pop();
        context.Pop();
    }
}
