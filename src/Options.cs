using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Tray
{
    Preferences options = Preferences.Load(Engine.Root);
    MenuRow mic, screens, inputDevices, outputDevices, location;
    MenuRow resolutions, frameRates, videoMenu, audioMenu, replayLength;
    DurationSlider durationSlider;
    Display selectedScreen;
    string lastWarning;

    void Change(Action<Preferences> apply, bool restart)
    {
        var next = options.Copy();
        apply(next);
        next.Save(Engine.Root);
        if (!Engine.SameFolder(options.Folder, next.Folder))
            lastSaveFolder = null;
        options = next;
        sound.Checked = options.Playback;
        mic.Checked = options.Microphone;
        if (restart)
            Reset();
    }

    void PickFolder()
    {
        using (var dialog = new FolderBrowserDialog())
        {
            dialog.Description = Ui.Text.FolderPrompt;
            dialog.ShowNewFolderButton = true;
            dialog.SelectedPath = options.Folder;
            if (dialog.ShowDialog() != DialogResult.OK)
                return;
            Preferences.VerifyFolder(dialog.SelectedPath);
            Change(p => p.DirectoryPath = dialog.SelectedPath, false);
            Notify(Ui.Text.LocationChanged, options.Folder);
        }
    }

    static void ClearItems(ToolStripMenuItem parent)
    {
        while (parent.DropDownItems.Count > 0)
        {
            var item = parent.DropDownItems[0];
            parent.DropDownItems.RemoveAt(0);
            item.Dispose();
        }
    }

    void Option(ToolStripMenuItem parent, string title, bool check, Action click)
    {
        var item = new MenuRow(style, title.Replace("&", "&&"),
                               click == null ? Symbol.Detail : Symbol.None) { Checked = check };
        if (click == null)
            item.Enabled = false;
        else
            item.Click += (s, e) =>
            {
                try
                {
                    click();
                }
                catch (Exception ex)
                {
                    Notify(Ui.Text.Unchanged, ex.Message, true);
                }
            };
        parent.DropDownItems.Add(item);
    }

    void FillAudio(ToolStripMenuItem parent, bool input)
    {
        ClearItems(parent);
        string key = input ? options.InputId : options.OutputId;
        Action<string> select = id =>
        {
            if (id != key)
                Change(
                    p =>
                    {
                        if (input)
                            p.InputId = id;
                        else
                            p.OutputId = id;
                    },
                    input ? options.Microphone : options.Playback);
        };
        Option(parent, Ui.Text.SystemDefault, string.IsNullOrEmpty(key), () => select(""));
        try
        {
            var devices = Endpoint.All(input);
            foreach (var d in devices)
                Option(parent, d.Name, d.Id == key, () => select(d.Id));
            if (!string.IsNullOrEmpty(key) && !devices.Any(d => d.Id == key))
                Option(parent, Ui.Text.DeviceDisconnected, true, null);
            if (devices.Count == 0)
                Option(parent, Ui.Text.NoDevices, false, null);
        }
        catch (Exception)
        {
            Option(parent, Ui.Text.DeviceError, false, null);
        }
    }

    void SetLimit(bool size, int value)
    {
        if (value == (size ? options.ResolutionLimit : options.FrameRateLimit))
            return;
        Action<Preferences> apply = p =>
        {
            if (size)
                p.ResolutionLimit = value;
            else
                p.FrameRateLimit = value;
        };
        var next = options.Copy();
        apply(next);
        var profile = selectedScreen == null ? null : selectedScreen.WithLimits(next);
        bool changed = profile != null &&
                       (profile.VideoWidth != selectedScreen.VideoWidth ||
                        profile.VideoHeight != selectedScreen.VideoHeight || profile.Rate != selectedScreen.Rate);
        Change(apply, changed);
    }
    void FillLimits(Display active)
    {
        ClearItems(resolutions);
        ClearItems(frameRates);
        string sizeTitle = Ui.Text.Native, rateTitle = Ui.Text.Default;
        if (active != null)
        {
            sizeTitle = Ui.Text.WithValue(sizeTitle, active.VideoWidth + " × " + active.VideoHeight);
            rateTitle = Ui.Text.WithValue(rateTitle, active.WithLimits(new Preferences()).FpsText + " FPS");
        }
        var sizes = new[] { 2160, 1440, 1080, 720 }
                        .Where(v => active != null && Math.Min(active.Width, active.Height) >= v)
                        .ToArray();
        Option(resolutions, sizeTitle, !sizes.Contains(options.ResolutionLimit), () => SetLimit(true, 0));
        foreach (int size in sizes)
        {
            var profile = active.WithLimits(new Preferences { ResolutionLimit = size });
            string label = profile.VideoWidth + " × " + profile.VideoHeight;
            if (size == 2160 && Math.Max(profile.VideoHeight, profile.VideoWidth) == 3840)
                label += " · 4K";
            Option(resolutions, label, options.ResolutionLimit == size, () => SetLimit(true, size));
        }
        double current = active == null ? 0 : active.WithLimits(options).Fps;
        double standard = active == null ? 0 : Math.Min(Display.DefaultFps, active.Fps);
        Option(frameRates, rateTitle, current == standard, () => SetLimit(false, 0));
        if (active != null && active.Fps > standard)
            Option(frameRates, active.FpsText + " FPS", current > standard, () => SetLimit(false, Display.MaxFps));
        foreach (int fps in Display.FrameRates.Where(v => v < standard))
            Option(frameRates, fps + " FPS", current == fps, () => SetLimit(false, fps));
    }
    void RefreshVideo()
    {
        Display active = null;
        ClearItems(screens);
        Option(screens, Ui.Text.FollowPrimary, string.IsNullOrEmpty(options.ScreenId),
               () =>
               {
                   if (options.ScreenId != "")
                       Change(p => p.ScreenId = "", true);
               });
        try
        {
            var displays = Display.All();
            active = displays.FirstOrDefault(d => string.IsNullOrEmpty(options.ScreenId) ? d.Primary
                                                                                         : d.Id == options.ScreenId);
            foreach (var d in displays)
                Option(screens, d.Label, d.Id == options.ScreenId,
                       () =>
                       {
                           if (options.ScreenId != d.Id)
                               Change(p => p.ScreenId = d.Id, true);
                       });
            if (!string.IsNullOrEmpty(options.ScreenId) && !displays.Any(d => d.Id == options.ScreenId))
                Option(screens, Ui.Text.ScreenDisconnected, true, null);
        }
        catch (Exception)
        {
            Option(screens, Ui.Text.ScreenError, false, null);
        }
        screens.Hint = string.IsNullOrEmpty(options.ScreenId) ? Ui.Text.Primary : active == null ? Ui.Text.Disconnected : Ui.Text.Selected;
        resolutions.Hint = active == null || options.ResolutionLimit == 0 ||
                                   Math.Min(active.Width, active.Height) < options.ResolutionLimit
                               ? Ui.Text.Native
                               : options.ResolutionLimit + "p";
        frameRates.Hint = active == null ? Ui.Text.Default : active.WithLimits(options).FpsText + " FPS";
        FillLimits(active);
    }

    void RefreshAudio()
    {
        outputDevices.Hint = string.IsNullOrEmpty(options.OutputId) ? Ui.Text.SystemDefault : Ui.Text.Selected;
        inputDevices.Hint = string.IsNullOrEmpty(options.InputId) ? Ui.Text.SystemDefault : Ui.Text.Selected;
        FillAudio(outputDevices, false);
        FillAudio(inputDevices, true);
    }

    void RefreshLocation()
    {
        ClearItems(location);
        string folder = options.Folder;
        string label =
            folder.Length > 42 ? folder.Substring(0, 12) + "…" + folder.Substring(folder.Length - 28) : folder;
        Option(location, label, false, null);
        location.DropDownItems[0].ToolTipText = folder;
        Option(location, Ui.Text.ChangeLocation, false, PickFolder);
        Option(location, Ui.Text.Restore, false,
               () =>
               {
                   Preferences.VerifyFolder(Engine.DefaultVideos);
                   Change(p => p.DirectoryPath = "", false);
               });
        location.DropDownItems[2].Enabled = !string.IsNullOrEmpty(options.DirectoryPath);
    }
    void RefreshLength()
    {
        replayLength.Hint = Ui.Text.Minutes(options.ReplayMinutes);
        replayLength.AccessibleName = replayLength.Text + " " + replayLength.Hint;
        save.ToolTipText = Ui.Text.SaveHint(options.ReplayMinutes);
        durationSlider.Minutes = options.ReplayMinutes;
    }

    void SetLength(int minutes)
    {
        if (options.ReplayMinutes == minutes)
            return;
        Change(p => p.ReplayMinutes = minutes, false);
        if (engine != null)
            engine.SetDuration(minutes);
        RefreshLength();
    }

    MenuRow photoMenu, enablePhotos, matchReplay, nativePhoto;
    void RefreshPhotoOptions()
    {
        enablePhotos.Checked = options.PhotosEnabled;
        photoMenu.ToolTipText = Ui.Text.PhotoHint;
        string follow = Ui.Text.PhotoFollow, native = Ui.Text.PhotoNative;
        try
        {
            var display = Display.Select(Display.All(), options.ScreenId);
            var video = display.WithLimits(options);
            follow = Ui.Text.WithValue(follow, video.VideoWidth + " × " + video.VideoHeight);
            native = Ui.Text.WithValue(native, display.Width + " × " + display.Height);
        }
        catch (Exception)
        {
            photoMenu.ToolTipText = Ui.Text.Reconnect;
        }
        matchReplay.Text = follow;
        nativePhoto.Text = native;
        nativePhoto.Checked = options.NativePhotos;
        matchReplay.Checked = !options.NativePhotos;
    }

    void AddOptions()
    {
        videoMenu = Add(Ui.Text.Video, symbol: Symbol.Screen);
        screens = Add(Ui.Text.Screen, null, videoMenu);
        resolutions = Add(Ui.Text.Resolution, null, videoMenu);
        frameRates = Add(Ui.Text.FrameRate, null, videoMenu);
        replayLength = Add(Ui.Text.Length, null, videoMenu, Symbol.Duration);
        durationSlider = new DurationSlider(style);
        durationSlider.Click += (s, e) =>
        {
            try
            {
                SetLength(durationSlider.Minutes);
            }
            catch (Exception ex)
            {
                Notify(Ui.Text.Unchanged, ex.Message, true);
            }
        };
        replayLength.DropDownItems.Add(durationSlider);
        replayLength.DropDown.MinimumSize = new System.Drawing.Size(style.Px(280), 0);
        Add(Ui.Text.Restore, () => SetLength(Preferences.DefaultMinutes), replayLength);
        replayLength.DropDownOpening += (s, e) => RefreshLength();
        RefreshLength();
        videoMenu.DropDownOpening += (s, e) => RefreshVideo();

        photoMenu = Add(Ui.Text.PhotoSettings, symbol: Symbol.PhotoSettings);
        enablePhotos = Add(Ui.Text.EnablePhotos, TogglePhotos, photoMenu, Symbol.Toggle);
        enablePhotos.Checked = options.PhotosEnabled;
        editPhotoKey = Add(Ui.Text.PhotoShortcut + "…", () => EditShortcut(true), photoMenu);
        photoMenu.DropDownItems.Add(new ToolStripSeparator());
        matchReplay = Add(Ui.Text.PhotoFollow, () => Change(p => p.NativePhotos = false, false), photoMenu);
        nativePhoto = Add(Ui.Text.PhotoNative, () => Change(p => p.NativePhotos = true, false), photoMenu);
        photoMenu.DropDownOpening += (s, e) => RefreshPhotoOptions();

        audioMenu = Add(Ui.Text.Audio, symbol: Symbol.Audio);
        sound = Add(Ui.Text.Sound, () => Change(p => p.Playback = !p.Playback, true), audioMenu, Symbol.Toggle);
        sound.Checked = options.Playback;
        outputDevices = Add(Ui.Text.Output, null, audioMenu);
        audioMenu.DropDownItems.Add(new ToolStripSeparator());
        mic = Add(Ui.Text.Mic, () => Change(p => p.Microphone = !p.Microphone, true), audioMenu, Symbol.Toggle);
        mic.ToolTipText = Ui.Text.MicTip;
        mic.Checked = options.Microphone;
        inputDevices = Add(Ui.Text.Input, null, audioMenu);
        audioMenu.DropDownOpening += (s, e) => RefreshAudio();

        location = Add(Ui.Text.Location, symbol: Symbol.Drive);
        RefreshLocation();
        location.DropDownOpening += (s, e) => RefreshLocation();
    }
}
