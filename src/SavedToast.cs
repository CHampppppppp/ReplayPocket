using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// A single click-through surface. No native window, bitmap or running timer between saves.
sealed class SavedToast : NativeWindow, IDisposable
{
    const int InMs = 210, HoldMs = 2050, OutMs = 170;
    const int NoActivate = 0x08000000, ToolWindow = 0x80, Layered = 0x80000, Transparent = 0x20;
    readonly Stopwatch clock = new Stopwatch();
    Timer timer;
    IntPtr dc, bitmap, previous;
    Rectangle target;
    int travel;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct Blend
    {
        public byte Op, Flags, Alpha, Format;
    }
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr dest, ref Point pos, ref Size size, IntPtr src,
                                           ref Point origin, int colorKey, ref Blend blend, int flags);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, int flags);
    [DllImport("user32.dll")]
    static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
    [DllImport("gdi32.dll")]
    static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")]
    static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")]
    static extern bool DeleteDC(IntPtr dc);

    internal static Bitmap Render(int seconds, float scale)
    {
        var image = new Bitmap((int)Math.Round(218 * scale), (int)Math.Round(58 * scale), PixelFormat.Format32bppPArgb);
        try
        {
            using (var g = Graphics.FromImage(image)) using (var box = MenuStyle.RoundBox(new RectangleF(1, 1, 216, 56), 11)) using (
                var paper = new SolidBrush(Color.FromArgb(
                    247, 26, 30,
                    35))) using (var edge =
                                     new Pen(
                                         Color.FromArgb(65, 215, 229, 240),
                                         1)) using (var mint =
                                                        new SolidBrush(Color.FromArgb(
                                                            86, 218,
                                                            176))) using (var tick =
                                                                              new Pen(
                                                                                  Color.FromArgb(16, 48, 41),
                                                                                  2.3f)) using (var quiet =
                                                                                                    new SolidBrush(Color.FromArgb(
                                                                                                        202, 212,
                                                                                                        219))) using (var label =
                                                                                                                          new Font(
                                                                                                                              "Microsoft YaHei UI",
                                                                                                                              15,
                                                                                                                              FontStyle
                                                                                                                                  .Bold,
                                                                                                                              GraphicsUnit
                                                                                                                                  .Pixel)) using (var time =
                                                                                                                                                      new Font(
                                                                                                                                                          "Segoe UI",
                                                                                                                                                          16,
                                                                                                                                                          FontStyle
                                                                                                                                                              .Regular,
                                                                                                                                                          GraphicsUnit
                                                                                                                                                              .Pixel)) using (var center = new StringFormat {
                Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center
            })
            {
                g.ScaleTransform(scale, scale);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.FillPath(paper, box);
                g.DrawPath(edge, box);
                g.FillEllipse(mint, 17, 17, 24, 24);
                tick.StartCap = tick.EndCap = LineCap.Round;
                tick.LineJoin = LineJoin.Round;
                g.DrawLines(tick, new[] { new PointF(23.8f, 29), new PointF(27.4f, 32.6f), new PointF(34.4f, 25.6f) });
                g.DrawString("回放已保存", label, Brushes.White, new RectangleF(46, 0, 91, 57), center);
                g.DrawLine(edge, 146, 20, 146, 38);
                string duration = (seconds / 60) + ":" + (seconds % 60).ToString("00");
                g.DrawString(duration, time, quiet, new RectangleF(148, 0, 61, 57), center);
            }
            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }

    internal static Rectangle Place(Rectangle work, Size size, int margin)
    {
        return new Rectangle(Math.Max(work.Left, work.Right - margin - size.Width),
                             Math.Max(work.Top, Math.Min(work.Bottom - size.Height, work.Top + margin)), size.Width,
                             size.Height);
    }

    public void ShowSaved(string deviceName, int seconds)
    {
        Dismiss();
        try
        {
            Screen screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == deviceName) ?? Screen.PrimaryScreen;
            float scale;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
            travel = (int)Math.Round(scale * 20);
            using (var frame = Render(seconds, scale))
            {
                target = Place(screen.WorkingArea, frame.Size, travel);
                dc = CreateCompatibleDC(IntPtr.Zero);
                bitmap = frame.GetHbitmap(Color.FromArgb(0));
                if (dc == IntPtr.Zero || bitmap == IntPtr.Zero)
                    throw new Win32Exception();
                previous = SelectObject(dc, bitmap);
                if (previous == IntPtr.Zero)
                    throw new Win32Exception();
            }
            CreateHandle(new CreateParams { Caption = "ReplayPocket.Saved", Style = unchecked((int)0x80000000),
                                            ExStyle = NoActivate | ToolWindow | Layered | Transparent, X = target.X,
                                            Y = target.Y, Width = target.Width, Height = target.Height });
            // Older Windows treats WDA_EXCLUDEFROMCAPTURE as a black rectangle.
            int build;
            if (int.TryParse(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion",
                                               "CurrentBuildNumber", "") as string,
                             out build) &&
                build >= 19041)
                SetWindowDisplayAffinity(Handle, 0x11);
            timer = new Timer();
            timer.Tick += Advance;
            clock.Restart();
            PaintFrame(0);
            // HWND_TOPMOST, SWP_SHOWWINDOW | SWP_NOACTIVATE | SWP_NOMOVE | SWP_NOSIZE
            if (!SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x53))
                throw new Win32Exception();
            timer.Interval = 15;
            timer.Start();
        }
        catch (Exception ex)
        {
            Failed(ex);
        }
    }

    void PaintFrame(double fraction)
    {
        var pos = new Point(target.X + (int)Math.Round(travel * (1 - fraction)), target.Y);
        var size = target.Size;
        var zero = Point.Empty;
        var blend = new Blend { Alpha = (byte)Math.Round(255 * fraction), Format = 1 };
        if (!UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref size, dc, ref zero, 0, ref blend, 2))
            throw new Win32Exception();
    }

    internal static double VisibilityAt(int elapsed)
    {
        if (elapsed <= 0 || elapsed >= InMs + HoldMs + OutMs)
            return 0;
        if (elapsed < InMs)
            return 1 - Math.Pow(1 - elapsed / (double)InMs, 3);
        if (elapsed < InMs + HoldMs)
            return 1;
        return 1 - Math.Pow((elapsed - InMs - HoldMs) / (double)OutMs, 2);
    }

    void Advance(object sender, EventArgs e)
    {
        if (sender != timer)
            return;
        try
        {
            int elapsed = (int)clock.ElapsedMilliseconds;
            if (elapsed >= InMs + HoldMs + OutMs)
            {
                Dismiss();
                return;
            }
            PaintFrame(VisibilityAt(elapsed));
            // No animation ticks while the confirmation is stationary.
            timer.Interval = elapsed >= InMs && elapsed < InMs + HoldMs ? InMs + HoldMs - elapsed : 15;
        }
        catch (Exception ex)
        {
            Failed(ex);
        }
    }

    void Failed(Exception ex)
    {
        Engine.Log("保存提示未显示 " + ex.Message);
        Dismiss();
    }
    public void Dismiss()
    {
        clock.Stop();
        if (timer != null)
        {
            timer.Dispose();
            timer = null;
        }
        if (Handle != IntPtr.Zero)
            DestroyHandle();
        if (previous != IntPtr.Zero)
            SelectObject(dc, previous);
        if (bitmap != IntPtr.Zero)
            DeleteObject(bitmap);
        if (dc != IntPtr.Zero)
            DeleteDC(dc);
        dc = bitmap = previous = IntPtr.Zero;
    }
    public void Dispose()
    {
        Dismiss();
    }
}
