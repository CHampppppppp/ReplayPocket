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
            dialog.Description = "选择保存位置（仅限新回放）";
            dialog.ShowNewFolderButton = true;
            dialog.SelectedPath = options.Folder;
            if (dialog.ShowDialog() != DialogResult.OK)
                return;
            Preferences.VerifyFolder(dialog.SelectedPath);
            Change(p => p.DirectoryPath = dialog.SelectedPath, false);
            Notify("保存位置已更新", options.Folder);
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
                    Notify("设置未更改", ex.Message, true);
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
        Option(parent, "系统默认", string.IsNullOrEmpty(key), () => select(""));
        try
        {
            var devices = Endpoint.All(input);
            foreach (var d in devices)
                Option(parent, d.Name, d.Id == key, () => select(d.Id));
            if (!string.IsNullOrEmpty(key) && !devices.Any(d => d.Id == key))
                Option(parent, "设备已断开", true, null);
            if (devices.Count == 0)
                Option(parent, "无可用设备", false, null);
        }
        catch (Exception)
        {
            Option(parent, "无法读取设备", false, null);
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
        string sizeTitle = "跟随屏幕", rateTitle = "默认";
        if (active != null)
        {
            sizeTitle += "（" + active.VideoWidth + " × " + active.VideoHeight + "）";
            rateTitle += "（" + active.WithLimits(new Preferences()).FpsText + " FPS）";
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
        Option(screens, "跟随主屏", string.IsNullOrEmpty(options.ScreenId),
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
                Option(screens, "屏幕已断开", true, null);
        }
        catch (Exception)
        {
            Option(screens, "无法读取屏幕", false, null);
        }
        screens.Hint = string.IsNullOrEmpty(options.ScreenId) ? "主屏" : active == null ? "已断开" : "已指定";
        resolutions.Hint = active == null || options.ResolutionLimit == 0 ||
                                   Math.Min(active.Width, active.Height) < options.ResolutionLimit
                               ? "跟随屏幕"
                               : options.ResolutionLimit + "p";
        frameRates.Hint = active == null ? "默认" : active.WithLimits(options).FpsText + " FPS";
        FillLimits(active);
    }

    void RefreshAudio()
    {
        outputDevices.Hint = string.IsNullOrEmpty(options.OutputId) ? "系统默认" : "已指定";
        inputDevices.Hint = string.IsNullOrEmpty(options.InputId) ? "系统默认" : "已指定";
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
        Option(location, "更改位置…", false, PickFolder);
        Option(location, "恢复默认", false,
               () =>
               {
                   Preferences.VerifyFolder(Engine.DefaultVideos);
                   Change(p => p.DirectoryPath = "", false);
               });
        location.DropDownItems[2].Enabled = !string.IsNullOrEmpty(options.DirectoryPath);
    }
    void RefreshLength()
    {
        replayLength.Hint = options.ReplayMinutes + " 分钟";
        replayLength.AccessibleName = replayLength.Text + " " + replayLength.Hint;
        save.ToolTipText = "保存最近 " + replayLength.Hint + "，也可双击托盘图标";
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

    void AddOptions()
    {
        videoMenu = Add("视频设置", symbol: Symbol.Screen);
        screens = Add("屏幕", null, videoMenu);
        resolutions = Add("分辨率", null, videoMenu);
        frameRates = Add("帧率", null, videoMenu);
        replayLength = Add("回放时长", null, videoMenu, Symbol.Duration);
        durationSlider = new DurationSlider(style);
        durationSlider.Click += (s, e) =>
        {
            try
            {
                SetLength(durationSlider.Minutes);
            }
            catch (Exception ex)
            {
                Notify("设置未更改", ex.Message, true);
            }
        };
        replayLength.DropDownItems.Add(durationSlider);
        replayLength.DropDown.MinimumSize = new System.Drawing.Size(style.Px(280), 0);
        Add("恢复默认", () => SetLength(Preferences.DefaultMinutes), replayLength);
        replayLength.DropDownOpening += (s, e) => RefreshLength();
        RefreshLength();
        videoMenu.DropDownOpening += (s, e) => RefreshVideo();

        audioMenu = Add("音频设置", symbol: Symbol.Audio);
        sound = Add("系统声音", () => Change(p => p.Playback = !p.Playback, true), audioMenu, Symbol.Toggle);
        sound.Checked = options.Playback;
        outputDevices = Add("播放设备", null, audioMenu);
        audioMenu.DropDownItems.Add(new ToolStripSeparator());
        mic = Add("麦克风输入", () => Change(p => p.Microphone = !p.Microphone, true), audioMenu, Symbol.Toggle);
        mic.ToolTipText = "录制麦克风或其他输入设备的声音";
        mic.Checked = options.Microphone;
        inputDevices = Add("输入设备", null, audioMenu);
        audioMenu.DropDownOpening += (s, e) => RefreshAudio();

        location = Add("保存位置", symbol: Symbol.Drive);
        RefreshLocation();
        location.DropDownOpening += (s, e) => RefreshLocation();
    }
}
