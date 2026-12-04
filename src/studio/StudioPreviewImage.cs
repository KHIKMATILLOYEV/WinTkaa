// SPDX-License-Identifier: GPL-3.0-only
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WinTkaa.Studio;

internal static class StudioPreviewImage
{
    public static void WriteDesktop(string path, PreviewDesign design, PreviewBackdrop backdrop,
        double aspect = DesktopArt.DefaultAspect)
    {
        int height = aspect < 1 ? 1920 : 1080;
        int width = (int)Math.Round(aspect * height);
        WritePng(path, RenderDesktop(design, backdrop, width, height));
    }

    public static BitmapSource RenderDesktop(PreviewDesign design, PreviewBackdrop backdrop, int width, int height)
    {
        var art = new DrawingVisual();
        double aspect = (double)width / height;
        using (var context = art.RenderOpen())
        {
            context.PushTransform(new ScaleTransform(width / DesktopArt.CanvasWidth(aspect), height / DesktopArt.Height));
            DesktopArt.Draw(context, design, backdrop, thumbnail: false, aspect);
            context.Pop();
        }
        return Render(art, width, height, 96);
    }

    public static void WriteView(string path, FrameworkElement root, double scale = 1)
    {
        if (root.ActualWidth <= 0 || root.ActualHeight <= 0)
            throw new InvalidOperationException("Studio preview has not been arranged.");

        var bitmap = Render(root, (int)Math.Ceiling(root.ActualWidth * scale),
            (int)Math.Ceiling(root.ActualHeight * scale), 96 * scale);
        WritePng(path, bitmap);
    }

    private static BitmapSource Render(Visual visual, int width, int height, double dpi)
    {
        var bitmap = new RenderTargetBitmap(width, height, dpi, dpi, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static void WritePng(string path, BitmapSource bitmap)
    {
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));

        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = File.Create(temporary))
                png.Save(file);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }

    public static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (var descendant in Descendants(child))
                yield return descendant;
        }
    }
}
