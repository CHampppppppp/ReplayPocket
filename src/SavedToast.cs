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
    const int InMs = 135, HoldMs = 2050, OutMs = 170, CheckMs = 150, PendingMs = 10000;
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
    static extern IntPtr GetWindow(IntPtr hwnd, int command);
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

    internal enum State
    {
        Saving,
        Saved,
        SavedLocal,
        Failed,
        Photo,
        PhotoLocal,
        PhotoFailed,
        Empty
    }

    internal State Current { get; private set; }
    bool entering, settled;

    internal static Bitmap Render(State state, int seconds, float scale)
    {
        var image = new Bitmap((int)Math.Round(218 * scale), (int)Math.Round(58 * scale), PixelFormat.Format32bppPArgb);
        try
        {
            bool saved = state == State.Saved || state == State.SavedLocal;
            bool photo = state == State.Photo || state == State.PhotoLocal;
            Color accent = state == State.Saving ? Color.FromArgb(146, 199, 255)
                         : saved || photo ? Color.FromArgb(86, 218, 176)
                                 : Color.FromArgb(255, 178, 126);
            using (var g = Graphics.FromImage(image))
            using (var box = MenuStyle.RoundBox(new RectangleF(1, 1, 216, 56), 11))
            using (var paper = new SolidBrush(Color.FromArgb(247, 26, 30, 35)))
            using (var edge = new Pen(Color.FromArgb(65, 215, 229, 240), 1))
            using (var badge = new SolidBrush(accent))
            using (var mark = new Pen(Color.FromArgb(20, 37, 45), 2.2f))
            using (var label = new Font(Ui.Text.Chinese ? "Microsoft YaHei UI" : "Segoe UI",
                                        Ui.Text.Chinese ? 15 : 13, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var center = new StringFormat {
                Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center
            })
            {
                g.ScaleTransform(scale, scale);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.FillPath(paper, box);
                g.DrawPath(edge, box);
                g.FillEllipse(badge, 17, 17, 24, 24);
                mark.StartCap = mark.EndCap = LineCap.Round;
                mark.LineJoin = LineJoin.Round;
                if (saved || photo)
                    g.DrawLines(mark, new[] { new PointF(23.8f, 29), new PointF(27.4f, 32.6f), new PointF(34.4f, 25.6f) });
                if (photo)
                {
                    string title = state == State.PhotoLocal ? Ui.Text.SavedLocal : Ui.Text.PhotoSaved;
                    g.DrawString(title, label, Brushes.White, new RectangleF(44, 0, 154, 57), center);
                }
                else if (saved)
                {
                    string title = state == State.SavedLocal ? Ui.Text.SavedLocal : Ui.Text.Saved;
                    g.DrawString(title, label, Brushes.White, new RectangleF(46, 0, 91, 57), center);
                    g.DrawLine(edge, 146, 20, 146, 38);
                    string duration = (seconds / 60) + ":" + (seconds % 60).ToString("00");
                    using (var time = new Font("Segoe UI", 16, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (var quiet = new SolidBrush(Color.FromArgb(202, 212, 219)))
                        g.DrawString(duration, time, quiet, new RectangleF(148, 0, 61, 57), center);
                }
                else
                {
                    string text;
                    if (state == State.Saving)
                    {
                        text = Ui.Text.SavingToast;
                        g.DrawLine(mark, 29, 23, 29, 31);
                        g.DrawLines(mark, new[] { new PointF(25, 28), new PointF(29, 32), new PointF(33, 28) });
                        g.DrawLine(mark, 24, 35, 34, 35);
                    }
                    else
                    {
                        text = state == State.PhotoFailed ? Ui.Text.PhotoFailed
                             : state == State.Empty ? Ui.Text.EmptyToast : Ui.Text.FailedToast;
                        g.DrawLine(mark, 29, 23, 29, 30);
                        g.DrawLine(mark, 29, 34, 29, 34.4f);
                    }
                    g.DrawString(text, label, Brushes.White, new RectangleF(44, 0, 154, 57), center);
                }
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

    // Keep a single HWND while the save is pending and when its result arrives.
    public void Show(string deviceName, State state, int seconds = 0)
    {
        try
        {
            var screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == deviceName) ?? Screen.PrimaryScreen;
            float scale;
            using (var g = Graphics.FromHwnd(IntPtr.Zero))
                scale = g.DpiX / 96f;
            travel = (int)Math.Round(scale * 20);
            using (var frame = Render(state, seconds, scale))
            {
                target = Place(screen.WorkingArea, frame.Size, travel);
                SetImage(frame);
            }

            entering = Handle == IntPtr.Zero;
            if (entering)
            {
                CreateHandle(new CreateParams {
                    Caption = "ReplayPocket.Saved", Style = unchecked((int)0x80000000),
                    ExStyle = NoActivate | ToolWindow | Layered | Transparent, X = target.X,
                    Y = target.Y, Width = target.Width, Height = target.Height
                });
                // Older Windows treats WDA_EXCLUDEFROMCAPTURE as a black rectangle.
                int build;
                if (int.TryParse(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion",
                                                   "CurrentBuildNumber", "") as string, out build) && build >= 19041)
                    SetWindowDisplayAffinity(Handle, 0x11);
                timer = new Timer();
                timer.Tick += Advance;
            }
            Current = state;
            settled = !entering;
            // Present a readable first frame synchronously, even before the first timer tick.
            PaintFrame(entering ? 0.65 : 1);
            Raise(true);
            clock.Restart();
            timer.Interval = entering ? 15 : CheckMs;
            timer.Start();
        }
        catch (Exception ex)
        {
            Failed(ex);
        }
    }

    void SetImage(Bitmap frame)
    {
        if (dc == IntPtr.Zero)
            dc = CreateCompatibleDC(IntPtr.Zero);
        if (dc == IntPtr.Zero)
            throw new Win32Exception();
        IntPtr next = frame.GetHbitmap(Color.FromArgb(0));
        IntPtr old = SelectObject(dc, next);
        if (old == IntPtr.Zero)
        {
            DeleteObject(next);
            throw new Win32Exception();
        }
        if (bitmap == IntPtr.Zero)
            previous = old;
        else
            DeleteObject(old);
        bitmap = next;
    }

    void Raise(bool show)
    {
        // Only check while a toast is visible. Never activate it or take keyboard focus.
        const int GW_HWNDPREV = 3, SWP_SHOWWINDOW = 0x40, SWP_NOACTIVATE = 0x10, SWP_NOMOVE = 2, SWP_NOSIZE = 1;
        if (!show && GetWindow(Handle, GW_HWNDPREV) == IntPtr.Zero)
            return;
        int flags = SWP_NOACTIVATE | SWP_NOMOVE | SWP_NOSIZE | (show ? SWP_SHOWWINDOW : 0);
        if (!SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, flags))
            throw new Win32Exception();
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

    void Advance(object sender, EventArgs e)
    {
        if (sender != timer)
            return;
        try
        {
            int elapsed = (int)clock.ElapsedMilliseconds;
            int hold = Current == State.Saving ? PendingMs : HoldMs;
            int fade = hold + (entering ? InMs : 0);
            if (elapsed >= fade + OutMs)
            {
                Dismiss();
                return;
            }
            if (entering && elapsed < InMs)
            {
                PaintFrame(1 - 0.35 * Math.Pow(1 - elapsed / (double)InMs, 3));
                return;
            }
            if (elapsed >= fade)
            {
                PaintFrame(1 - Math.Pow((elapsed - fade) / (double)OutMs, 2));
                timer.Interval = 15;
                return;
            }
            // The stationary bitmap is already on screen. Only its Z order can change.
            if (!settled)
            {
                PaintFrame(1);
                settled = true;
            }
            Raise(false);
            timer.Interval = Math.Min(CheckMs, fade - elapsed);
        }
        catch (Exception ex)
        {
            Failed(ex);
        }
    }

    void Failed(Exception ex)
    {
        Engine.Log(Ui.Text.ToastError + ex.Message);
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
