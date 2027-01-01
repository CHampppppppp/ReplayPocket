using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using Microsoft.Win32;

partial class Tray : Form
{
    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr window, int id);
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    [DllImport("wtsapi32.dll")]
    static extern bool WTSRegisterSessionNotification(IntPtr h, int f);
    [DllImport("wtsapi32.dll")]
    static extern bool WTSUnRegisterSessionNotification(IntPtr h);
    const string run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string app = "ReplayPocket";
    readonly System.Windows.Forms.Timer flash = new System.Windows.Forms.Timer { Interval = 1700 };
    readonly SavedToast savedToast = new SavedToast();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly TrayMenu menu = new TrayMenu();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly MenuStyle style = new MenuStyle();
    Engine engine;
    MenuRow status, statusDetail, notice, save, photo, sound, startup;
    int pendingPhotos;
    bool locked, busy, hot, closing, failed;
    long last;
    string lastStatus = "";
    string summaryText, noticeText, noticeDetail, videoFormat;
    int height, width;
    DateTime retry, nextDisplayCheck;
    bool noDisplays;
    // Render at the size the shell requests. No icon allocation on the timer's normal path.
    internal static Bitmap Mark(int size, Color color, Indicator state)
    {
        var b = new Bitmap(size, size);
        using (var g = Graphics.FromImage(b)) using (var pen = new Pen(color, 1.8f)) using (var fill =
                                                                                                new SolidBrush(color))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.ScaleTransform(size / 16f, size / 16f);
            pen.StartCap = pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            g.DrawArc(pen, 1.7f, 1.7f, 12.6f, 12.6f, -136, 305);
            g.DrawLines(pen, new[] { new PointF(1.9f, 1.7f), new PointF(1.9f, 5.35f), new PointF(5.5f, 5.35f) });
            switch (state)
            {
            case Indicator.Saved:
                g.DrawLines(pen, new[] { new PointF(5.2f, 8.2f), new PointF(7.3f, 10.1f), new PointF(11.1f, 6.1f) });
                break;
            case Indicator.Locked:
                g.DrawArc(pen, 6.4f, 5.3f, 3.2f, 3.6f, 180, 180);
                g.FillRectangle(fill, 5.5f, 7.3f, 5.0f, 3.6f);
                break;
            case Indicator.Waiting:
                g.FillEllipse(fill, 5.7f, 5.7f, 4.6f, 4.6f);
                break;
            case Indicator.Error:
                g.DrawLine(pen, 8, 4.9f, 8, 8.2f);
                g.FillEllipse(fill, 7, 10, 2, 2);
                break;
            default:
                g.FillPolygon(fill, new[] { new PointF(6.4f, 4.8f), new PointF(11.8f, 8), new PointF(6.4f, 11.2f) });
                break;
            }
        }
        return b;
    }

    void UpdateIcon()
    {
        var state = flash.Enabled && style.State == Indicator.Active ? Indicator.Saved : style.State;
        var old = tray.Icon;
        using (var b = Mark(SystemInformation.SmallIconSize.Width, style.Signal(state), state))
        {
            IntPtr h = b.GetHicon();
            try
            {
                tray.Icon = (Icon)Icon.FromHandle(h).Clone();
            }
            finally
            {
                DestroyIcon(h);
            }
        }
        if (old != null)
            old.Dispose();
        if (status != null)
            status.Invalidate();
    }

    void UpdateTheme()
    {
        if (closing || style == null || tray.Icon == null)
            return;
        bool dark = MenuStyle.SystemDark();
        if (style.Dark == dark)
            return;
        style.SetPalette(dark);
        UpdateIcon();
        menu.Invalidate(true);
    }

    static bool Auto
    {
        get {
            using (var key = Registry.CurrentUser.OpenSubKey(run)) return key != null &&
                (string)key.GetValue(app) == "\"" + Application.ExecutablePath + "\"";
        }
        set {
            using (var key = Registry.CurrentUser.CreateSubKey(run))
            {
                if (value)
                    key.SetValue(app, "\"" + Application.ExecutablePath + "\"");
                else
                    key.DeleteValue(app, false);
            }
        }
    }
    MenuRow Add(string title, Action action = null, ToolStripMenuItem parent = null, Symbol symbol = Symbol.None,
                bool keepOpen = false)
    {
        var item = new MenuRow(style, title, symbol) { KeepOpen = keepOpen || symbol == Symbol.Toggle };
        if (action != null)
            item.Click += (s, e) =>
            {
                try
                {
                    action();
                }
                catch (Exception x)
                {
                    Notify(Ui.Text.OperationFailed, x.Message, true);
                }
            };
        (parent == null ? menu.Items : parent.DropDownItems).Add(item);
        return item;
    }

    void Notify(string title, string body, bool err = false)
    {
        if (closing)
            return;
        noticeText = DateTime.Now.ToString("HH:mm:ss") + "  " + title;
        noticeDetail = body;
        RefreshNotice();
        if (err)
            Engine.Log(title + " " + body);
    }

    void RefreshNotice()
    {
        if (notice == null || noticeText == null)
            return;
        notice.Text = noticeText;
        notice.ToolTipText = noticeDetail;
        notice.Visible = true;
    }
    void RefreshStatus()
    {
        if (status == null)
            return;
        if (status.Text != videoFormat)
            status.Text = videoFormat;
        string accessible = string.IsNullOrEmpty(videoFormat) ? summaryText : summaryText + " " + videoFormat;
        if (status.AccessibleName != accessible)
            status.AccessibleName = accessible;
        if (statusDetail.Text != lastStatus)
            statusDetail.Text = lastStatus;
    }
    void State(string summary, Indicator current, string detail = null)
    {
        if (closing)
            return;
        summaryText = summary;
        if (style.State != current || tray.Icon == null)
        {
            style.State = current;
            UpdateIcon();
        }
        string description = detail ?? summary;
        if (lastStatus != description)
        {
            lastStatus = description;
            tray.Text = "ReplayPocket · " + description.Substring(0, Math.Min(46, description.Length));
        }
        RefreshStatus();
    }

    string lastSaveFolder;
    void OpenFolder()
    {
        string folder = lastSaveFolder ?? options.Folder;
        Directory.CreateDirectory(folder);
        Process.Start("explorer.exe", "\"" + folder + "\"");
    }

    void BuildMenu()
    {
        style.Configure(menu);
        menu.ShowImageMargin = true;
        menu.ShowCheckMargin = false;
        status = Add("", symbol: Symbol.Status);
        status.AccessibleName = Ui.Text.Status;
        status.Padding = new Padding(0, style.Px(1), 0, style.Px(1));
        statusDetail = Add(Ui.Text.Preparing, null, status, Symbol.Detail);
        statusDetail.Enabled = false;
        notice = Add("", null, status, Symbol.Detail);
        notice.Enabled = false;
        notice.Visible = false;
        status.DropDownItems.Add(new ToolStripSeparator());
        Add(Ui.Text.Reset, Reset, status).ToolTipText = Ui.Text.ResetTip;
        Add(Ui.Text.Log, () => Process.Start("notepad.exe", "\"" + Path.Combine(Engine.Root, "status.log") + "\""),
            status);

        menu.Items.Add(new ToolStripSeparator());
        save = Add(Ui.Text.SaveReplay, Save, symbol: Symbol.Save);
        editKey = Add(Ui.Text.EditShortcut, () => EditShortcut(false), status);
        photo = Add(Ui.Text.TakePhoto, () => BeginInvoke((Action)TakePhoto), symbol: Symbol.Camera);
        photo.ToolTipText = Ui.Text.PhotoHint;
        Add(Ui.Text.OpenFolder, OpenFolder, symbol: Symbol.Folder);

        menu.Items.Add(new ToolStripSeparator());
        AddOptions();
        KeyLabels();
        menu.Items.Add(new ToolStripSeparator());
        startup = Add(Ui.Text.Startup, () =>
                                  {
                                      Auto = !Auto;
                                      startup.Checked = Auto;
                                  });
        startup.Symbol = Symbol.Startup;
        startup.KeepOpen = true;
        startup.Checked = Auto;
        startup.ToolTipText = Ui.Text.StartupTip;
        Add(Ui.Text.Exit,
            () =>
            {
                if (busy || pendingPhotos > 0)
                {
                    Notify(Ui.Text.Saving, Ui.Text.WaitForSave);
                    return;
                }
                Shutdown();
                Application.ExitThread();
            },
            symbol: Symbol.Power)
            .ToolTipText = Ui.Text.ExitTip;
    }

    // The recording and global hotkey work without constructing any settings controls.
    void OpenMenu(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (closing)
            return;
        if (status == null)
        {
            menu.SuspendLayout();
            try
            {
                BuildMenu();
                RefreshStatus();
                RefreshNotice();
                SetSaving(busy);
            }
            finally
            {
                menu.ResumeLayout(true);
            }
        }
        UpdateTheme();
        // WinForms initially cancels Opening for a previously empty menu.
        e.Cancel = false;
    }

    Tray()
    {
        Text = "ReplayPocket.Tray";
        ShowInTaskbar = false;
        WTSRegisterSessionNotification(Handle, 0);
        hot = RegisterKey(saveKeyId, SaveKeys);
        photoHot = TryRegisterPhotoKey();
        flash.Tick += (s, e) =>
        {
            flash.Stop();
            if (!closing)
                UpdateIcon();
        };
        menu.Opening += OpenMenu;
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (s, e) => Save();
        State(Ui.Text.Starting, Indicator.Waiting);
        tray.Visible = true;
        if (!hot)
            Notify(Ui.Text.ShortcutStatus(Hotkey.Format(SaveKeys), false), Ui.Text.DoubleClick, true);
        if (options.PhotosEnabled && !photoHot)
            Notify(Ui.Text.ShortcutStatus(Hotkey.Format(PhotoKeys), false), Ui.Text.PhotoSettings, true);
        Engine.Log("tray started, " + Hotkey.Format(SaveKeys) + "=" + hot + " photo=" + Hotkey.Format(PhotoKeys) +
                   "=" + (options.PhotosEnabled ? photoHot.ToString() : "off") + " audio=" + options.Playback +
                   " auto=" + Auto);
        timer.Interval = 1500;
        timer.Tick += (s, e) => Tick();
        timer.Start();
        Tick();
    }
    void Reset()
    {
        if (engine != null)
        {
            engine.Stop();
            engine = null;
        }
        last = 0;
        videoFormat = "";
        retry = DateTime.MinValue;
        Tick();
    }
    void Fail(string error)
    {
        if (engine != null)
        {
            engine.Stop();
            engine = null;
        }
        if (!failed)
        {
            Notify(Ui.Text.Interrupted, error, true);
            Engine.Log(error);
        }
        failed = true;
        videoFormat = "";
        retry = DateTime.UtcNow.AddSeconds(3);
        State(Ui.Text.Waiting, Indicator.Error);
    }
    void CheckDisplay()
    {
        if (locked || closing)
            return;
        // WM_DISPLAYCHANGE can arrive before DXGI has settled. Recheck periodically
        // in case that event was missed, including when the preferred display returns.
        nextDisplayCheck = DateTime.UtcNow.AddSeconds(6);
        if (engine == null)
        {
            retry = DateTime.MinValue;
            Tick();
            return;
        }
        try
        {
            var displays = Display.All();
            if (displays.Count == 0)
            {
                // A mode switch may briefly report no outputs. Confirm before stopping.
                nextDisplayCheck = DateTime.UtcNow.AddSeconds(2);
                if (noDisplays)
                    Fail(Ui.Text.Reconnect);
                noDisplays = true;
                return;
            }
            noDisplays = false;
            var next = Display.Select(displays, options.ScreenId).WithLimits(options);
            if (next.SameCapture(selectedScreen))
                return;
            StartCapture(next);
        }
        catch (Exception ex)
        {
            // An enumeration error alone should not tear down a working capture.
            if (engine == null)
                Fail(ex.Message);
            nextDisplayCheck = DateTime.UtcNow.AddSeconds(2);
        }
    }

    void StartCapture(Display screen)
    {
        if (engine != null)
        {
            engine.Stop();
            engine = null;
        }
        selectedScreen = screen;
        noDisplays = false;
        nextDisplayCheck = DateTime.UtcNow.AddSeconds(6);
        Engine.Log((screen.Preferred(options.ScreenId) ? "capture display " : "fallback display ") +
                   screen.Label + " " + screen.Id);
        width = screen.VideoWidth;
        height = screen.VideoHeight;
        videoFormat = screen.FormatText;
        lastWarning = null;
        lastCount = -1;
        engine = new Engine(screen, options.Output, options.Input, options.ReplayMinutes);
        last = 0;
        State(Ui.Text.Recording, Indicator.Waiting);
    }

    int lastCount = -1;
    void UpdateCaptureStatus()
    {
        int count = engine.Count;
        bool lowSpace = engine.Short;
        string warning = lowSpace ? Ui.Text.LowSpace : engine.audioWarning;
        Indicator current = warning == null ? Indicator.Active : Indicator.Waiting;
        // Once the window is full, rotating files rarely changes anything visible.
        if (count == lastCount && warning == lastWarning && style.State == current)
            return;
        if (warning != null && warning != lastWarning)
            Notify(warning, lowSpace ? Ui.Text.ShorterReplay : Ui.Text.RetryAudio, true);
        lastCount = count;
        lastWarning = warning;
        string detail = warning ?? (options.Microphone ? Ui.Text.MicOn : Ui.Text.MicOff);
        int seconds = count * ReplayWindow.SegmentSeconds;
        string duration = seconds / 60 + ":" + (seconds % 60).ToString("00");
        string prefix = selectedScreen.Preferred(options.ScreenId) ? "" : Ui.Text.FallbackScreen + " · ";
        State(warning ?? Ui.Text.Buffering, current, prefix + width + "×" + height + " · " +
              selectedScreen.FpsText + " FPS · " + detail + " · " + Ui.Text.Recorded(duration));
    }
    void Tick()
    {
        if (closing)
            return;
        if (!hot && !locked && !editing && RegisterKey(saveKeyId, SaveKeys))
        {
            hot = true;
            KeyLabels();
            Notify(Ui.Text.ShortcutStatus(Hotkey.Format(SaveKeys), true), Ui.Text.SaveTip);
        }
        if (!photoHot && !locked && !editing && TryRegisterPhotoKey())
        {
            photoHot = true;
            KeyLabels();
            Notify(Ui.Text.ShortcutStatus(Hotkey.Format(PhotoKeys), true), Ui.Text.PhotoHint);
        }
        if (locked)
        {
            State(Ui.Text.Locked, Indicator.Locked);
            return;
        }
        var now = DateTime.UtcNow;
        if (now < retry)
            return;
        try
        {
            if (engine == null)
            {
                StartCapture(Display.Select(Display.All(), options.ScreenId).WithLimits(options));
                return;
            }
            if (now >= nextDisplayCheck)
            {
                var previous = engine;
                CheckDisplay();
                if (engine != previous)
                    return;
            }
            if (engine.done)
            {
                Fail(engine.error ?? Ui.Text.Stopped);
                return;
            }
            long seq = engine.Sequence;
            if (seq > 0 && seq != last)
            {
                if (last == 0)
                    Engine.Log("buffer ready " + width + "x" + height + " " + selectedScreen.FpsText + " fps, replay " +
                               options.ReplayMinutes + " min, " + Ui.Text.QualityName(selectedScreen.Quality) +
                               ", max " + selectedScreen.MaxMbps + " Mbps");
                last = seq;
                failed = false;
                UpdateCaptureStatus();
            }
            engine.CheckProgress();
            if (engine.Recovering)
            {
                State(engine.Count > 0 ? Ui.Text.Recovering : Ui.Text.Retrying, Indicator.Error);
            }
        }
        catch (Exception x)
        {
            Fail(x.Message);
        }
    }
    bool RememberDestination(string folder, string path)
    {
        string destination = Path.GetDirectoryName(path);
        if (Engine.SameFolder(options.Folder, folder))
            lastSaveFolder = destination;
        return !Engine.SameFolder(destination, folder);
    }

    async void TakePhoto()
    {
        if (closing || locked || editing || !options.PhotosEnabled)
            return;
        string device = selectedScreen == null ? null : selectedScreen.DeviceName;
        // Bound full-resolution bitmaps when a drive is slow or offline.
        if (pendingPhotos >= 3)
        {
            PhotoError(device, Ui.Text.PhotoBusy);
            return;
        }
        pendingPhotos++;
        try
        {
            string name = "Screenshot-" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff") + ".png";
            string folder = options.Folder;
            var display = Display.Select(Display.All(), options.ScreenId);
            device = display.DeviceName;
            var size = Screenshot.OutputSize(display, options);
            string path;
            // Grab the frame now. Only encoding and disk I/O run in the background.
            using (var frame = Screenshot.Capture(display))
                path = await Task.Run(() => Screenshot.Save(frame, size, name, folder, Engine.LocalVideos));
            if (closing)
                return;
            Engine.Log("screenshot " + size.Width + "x" + size.Height + " " + path);
            bool fallback = RememberDestination(folder, path);
            Notify(fallback ? Ui.Text.SavedLocal : Ui.Text.PhotoSaved, path);
            if (!locked)
                savedToast.Show(device, fallback ? SavedToast.State.PhotoLocal : SavedToast.State.Photo);
        }
        catch (Exception ex)
        {
            if (!closing)
                PhotoError(device, ex.Message);
        }
        finally
        {
            pendingPhotos--;
        }
    }

    void PhotoError(string device, string error)
    {
        Notify(Ui.Text.PhotoFailed, error, true);
        if (!locked)
            savedToast.Show(device, SavedToast.State.PhotoFailed);
    }

    void SetSaving(bool saving)
    {
        busy = saving;
        if (save == null)
            return;
        save.Enabled = !saving;
        save.Text = saving ? Ui.Text.SavingMenu : Ui.Text.SaveReplay;
    }
    void Save()
    {
        if (closing || locked || busy)
            return;
        string deviceName = selectedScreen == null ? null : selectedScreen.DeviceName;
        if (engine == null || engine.done)
        {
            savedToast.Show(deviceName, SavedToast.State.Empty);
            Notify(Ui.Text.NotReady, Ui.Text.CheckIcon, true);
            return;
        }
        var current = engine;
        savedToast.Show(deviceName, SavedToast.State.Saving);
        SetSaving(true);
        if (flash.Enabled)
        {
            flash.Stop();
            UpdateIcon();
        }
        current.saving = 1;
        string folder = options.Folder;
        int seconds = options.ReplayMinutes * 60;
        string name = "Replay-" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff") + ".mp4";
        ThreadPool.QueueUserWorkItem(delegate {
            string error = null, path = null;
            try
            {
                path = current.Save(folder, name, seconds, Engine.LocalVideos);
                Engine.Log("saved " + path);
            }
            catch (Exception x)
            {
                Engine.Log(x.ToString());
                error = x.Message;
            }
            if (!closing)
                try
                {
                    BeginInvoke((Action)delegate {
                        if (closing)
                            return;
                        SetSaving(false);
                        if (error == null)
                        {
                            bool fallback = RememberDestination(folder, path);
                            if (!locked)
                                savedToast.Show(deviceName, fallback ? SavedToast.State.SavedLocal : SavedToast.State.Saved,
                                                current.SavedSeconds);
                            if (current == engine && !current.Recovering && !current.done)
                                UpdateCaptureStatus();
                            Notify(fallback ? Ui.Text.SavedLocal : Ui.Text.Saved, path);
                            flash.Stop();
                            flash.Start();
                            UpdateIcon();
                        }
                        else
                        {
                            if (!locked)
                                savedToast.Show(deviceName, SavedToast.State.Failed);
                            Notify(Ui.Text.CannotSave, error, true);
                        }
                    });
                }
                catch
                {
                }
        });
    }
    void Shutdown()
    {
        if (closing)
            return;
        closing = true;
        timer.Stop();
        flash.Dispose();
        savedToast.Dispose();
        tray.Visible = false;
        var icon = tray.Icon;
        tray.Dispose();
        if (icon != null)
            icon.Dispose();
        menu.Dispose();
        style.Dispose();
        if (hot)
            UnregisterHotKey(Handle, saveKeyId);
        if (photoHot)
            UnregisterHotKey(Handle, photoKeyId);
        WTSUnRegisterSessionNotification(Handle);
        if (engine != null)
            engine.Stop(true);
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x1a || m.Msg == 0x31a)
            UpdateTheme();
        if (m.Msg == 0x7e && timer.Enabled && !closing && !locked)
            CheckDisplay();
        if (m.Msg == 0x312 && photoHot && m.WParam.ToInt32() == photoKeyId)
        {
            if (editing)
                shortcutEditor.Record(PhotoKeys);
            else
                TakePhoto();
            return;
        }
        if (m.Msg == 0x312 && m.WParam.ToInt32() == saveKeyId)
        {
            if (editing)
                shortcutEditor.Record(SaveKeys);
            else
                Save();
            return;
        }
        if (m.Msg == 0x2b1 && (m.WParam.ToInt32() == 7 || m.WParam.ToInt32() == 8))
        {
            locked = m.WParam.ToInt32() == 7;
            if (locked)
                savedToast.Dismiss();
            Reset();
        }
        if (m.Msg == 0x16 && m.WParam != IntPtr.Zero)
            Shutdown();
        if (m.Msg == 0x10)
        {
            if (busy || pendingPhotos > 0)
                return;
            Shutdown();
            Application.ExitThread();
            return;
        }
        base.WndProc(ref m);
    }
    [STAThread]
    static void Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        bool first;
        using (var gate = new Mutex(true, @"Local\ReplayPocket-5d8ec28b", out first))
        {
            if (!first)
                return;
            try
            {
                if (!File.Exists(Engine.FF))
                    throw new Exception(Ui.Text.MissingEncoder);
                Directory.CreateDirectory(Engine.Root);
                foreach (string d in Directory.GetDirectories(Engine.Root, "ring-*"))
                    Engine.Clean(d);
                if (args.Contains("--autostart"))
                    Auto = true;
                using (var ui = new Tray())
                {
                    try
                    {
                        Application.Run();
                    }
                    finally
                    {
                        ui.Shutdown();
                    }
                }
            }
            catch (Exception x)
            {
                Engine.Log(x.ToString());
                // A failed autostart must not take focus from a game.
            }
        }
    }
}
