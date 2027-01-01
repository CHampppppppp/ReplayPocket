using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// A still uses the selected output directly. No video frames or replay segments are consumed.
static class Screenshot
{
    public static Size OutputSize(Display display, Preferences options)
    {
        if (options.NativePhotos)
            return new Size(display.Width, display.Height);
        var video = display.WithLimits(options);
        return new Size(video.VideoWidth, video.VideoHeight);
    }

    public static Bitmap Capture(Display display)
    {
        return Display.InPhysicalPixels(() => CapturePixels(display));
    }

    static Bitmap CapturePixels(Display display)
    {
        var frame = new Bitmap(display.Width, display.Height, PixelFormat.Format32bppRgb);
        try
        {
            using (var g = Graphics.FromImage(frame))
                g.CopyFromScreen(display.Left, display.Top, 0, 0, frame.Size, CopyPixelOperation.SourceCopy);
            return frame;
        }
        catch
        {
            frame.Dispose();
            throw;
        }
    }

    static void Encode(Bitmap frame, Size size, Stream output)
    {
        if (frame.Size == size)
        {
            frame.Save(output, ImageFormat.Png);
            return;
        }
        using (var scaled = new Bitmap(size.Width, size.Height, PixelFormat.Format24bppRgb))
        using (var edges = new ImageAttributes())
        {
            edges.SetWrapMode(WrapMode.TileFlipXY);
            using (var g = Graphics.FromImage(scaled))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(frame, new Rectangle(Point.Empty, size), 0, 0, frame.Width, frame.Height,
                            GraphicsUnit.Pixel, edges);
            }
            scaled.Save(output, ImageFormat.Png);
        }
    }

    public static string Save(Bitmap frame, Size size, string name, string folder, string fallback)
    {
        // Encode once so a retry saves the exact same instant, even on a slow drive.
        using (var png = new MemoryStream())
        {
            Encode(frame, size, png);
            return Engine.SaveWithFallback(folder, fallback, target =>
            {
                Directory.CreateDirectory(target);
                string path = Path.Combine(target, name);
                string tmp = Path.Combine(target, Guid.NewGuid().ToString("N") + ".partial.png");
                try
                {
                    using (var file = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        png.WriteTo(file);
                    File.Move(tmp, path);
                    return path;
                }
                finally
                {
                    try { File.Delete(tmp); }
                    catch (IOException) {}
                    catch (UnauthorizedAccessException) {}
                }
            });
        }
    }
}
