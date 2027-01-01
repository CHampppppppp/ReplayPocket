using System.Runtime.InteropServices;

// Match the Windows display language used by setup, independent of region and number formats.
sealed class Ui
{
    [DllImport("kernel32.dll")]
    static extern ushort GetUserDefaultUILanguage();
    public static readonly Ui Text = new Ui(GetUserDefaultUILanguage());
    public readonly bool Chinese;

    public Ui(int languageId)
    {
        Chinese = languageId == 0x0804; // zh-CN only
    }

    public string Minutes(int value)
    {
        return value + (Chinese ? " 分钟" : " min");
    }
    public string SaveHint(int value)
    {
        return Chinese ? "只保存新增画面，最长 " + Minutes(value) + "。也可双击托盘图标保存"
                       : "Save up to " + Minutes(value) + " of new footage. You can also double-click the tray icon.";
    }
    public string ShortcutStatus(string key, bool available)
    {
        if (Chinese)
            return key + (available ? " 已可用" : " 被占用");
        return key + (available ? " is available" : " is in use");
    }
    public string WithValue(string label, string value)
    {
        return label + (Chinese ? "（" + value + "）" : " (" + value + ")");
    }
    public string Recorded(string duration)
    {
        return Chinese ? "已录制 " + duration : duration;
    }

    public string TakePhoto { get { return Chinese ? "拍照" : "Take screenshot"; } }
    public string EnablePhotos { get { return Chinese ? "启用拍照" : "Enable screenshots"; } }
    public string Off { get { return Chinese ? "已关闭" : "Off"; } }
    public string PhotoSettings { get { return Chinese ? "拍照设置" : "Screenshot settings"; } }
    public string PhotoShortcut { get { return Chinese ? "拍照快捷键" : "Screenshot shortcut"; } }
    public string PhotoHint { get { return Chinese ? "截取回放所选屏幕，保存为 PNG" : "Save the replay display as a PNG."; } }
    public string PhotoFollow { get { return Chinese ? "跟随回放" : "Match replay"; } }
    public string PhotoNative { get { return Chinese ? "最高 · 屏幕原生" : "Highest · Native"; } }
    public string PhotoSaved { get { return Chinese ? "截图已保存" : "Screenshot saved"; } }
    public string PhotoFailed { get { return Chinese ? "截图保存失败" : "Screenshot failed"; } }
    public string PhotoBusy { get { return Chinese ? "截图保存中，请稍后再试" : "Saving screenshots. Try again shortly."; } }
    public string SaveReplay { get { return Chinese ? "保存回放" : "Save replay"; } }
    public string OpenFolder { get { return Chinese ? "打开文件夹" : "Open folder"; } }
    public string Video { get { return Chinese ? "视频设置" : "Video settings"; } }
    public string Audio { get { return Chinese ? "音频设置" : "Audio settings"; } }
    public string Location { get { return Chinese ? "保存位置" : "Save location"; } }
    public string Startup { get { return Chinese ? "开机自启" : "Start with Windows"; } }
    public string StartupTip
    {
        get { return Chinese ? "登录 Windows 时自动启动" : "Start automatically when you sign in to Windows"; }
    }
    public string Exit { get { return Chinese ? "退出" : "Exit"; } }
    public string ExitTip { get { return Chinese ? "退出会清空尚未保存的回放" : "Exiting clears the unsaved replay"; } }
    public string WaitForSave
    {
        get { return Chinese ? "请在保存完成后退出" : "Wait for saving to finish before you exit."; }
    }
    public string OperationFailed { get { return Chinese ? "操作未完成" : "Action failed"; } }
    public string Status { get { return Chinese ? "录制状态" : "Recording status"; } }
    public string Preparing { get { return Chinese ? "正在准备" : "Preparing"; } }
    public string Reset { get { return Chinese ? "重置录制" : "Restart recording"; } }
    public string ResetTip { get { return Chinese ? "清空未保存的回放并重新录制" : "Clear the unsaved replay and restart recording"; } }
    public string Log { get { return Chinese ? "运行日志" : "Open log"; } }
    public string Starting { get { return Chinese ? "正在启动" : "Starting"; } }
    public string DoubleClick { get { return Chinese ? "双击托盘图标也可保存回放" : "Double-click the tray icon to save a replay."; } }
    public string Interrupted { get { return Chinese ? "录制中断，稍后重试" : "Recording stopped. Retrying shortly."; } }
    public string Waiting { get { return Chinese ? "未录制 · 等待重试" : "Not recording · Waiting to retry"; } }
    public string LowSpace { get { return Chinese ? "录制空间不足" : "Low disk space"; } }
    public string ShorterReplay
    {
        get { return Chinese ? "空间不足，暂时缩短回放" : "Low disk space. Replays will be shorter for now."; }
    }
    public string RetryAudio
    {
        get { return Chinese ? "其他可用来源继续录制，正在重试" : "Retrying audio. Other sources are still recording."; }
    }
    public string MicOn { get { return Chinese ? "麦克风开" : "Mic on"; } }
    public string MicOff { get { return Chinese ? "麦克风关" : "Mic off"; } }
    public string Buffering { get { return Chinese ? "回放中" : "Buffering"; } }
    public string SaveTip { get { return Chinese ? "按下即可保存回放" : "Press to save a replay."; } }
    public string Locked { get { return Chinese ? "已锁屏" : "Screen locked"; } }
    public string Recording { get { return Chinese ? "正在录制" : "Recording"; } }
    public string Stopped { get { return Chinese ? "录制进程已停止" : "Recording process stopped"; } }
    public string Recovering { get { return Chinese ? "恢复中 · 可保存" : "Recovering · Replay available"; } }
    public string Retrying { get { return Chinese ? "正在重试" : "Retrying"; } }
    public string Saving { get { return Chinese ? "正在保存" : "Saving"; } }
    public string SavingMenu { get { return Chinese ? "正在保存…" : "Saving…"; } }
    public string NotReady { get { return Chinese ? "尚未录制" : "No replay yet"; } }
    public string CheckIcon { get { return Chinese ? "请确认托盘图标为绿色" : "Wait for the tray icon to turn green."; } }
    public string Saved { get { return Chinese ? "回放已保存" : "Replay saved"; } }
    public string SavedLocal
    {
        get {
            string drive = System.IO.Path.GetPathRoot(Engine.LocalVideos).TrimEnd('\\');
            return Chinese ? "已存至 " + drive : "Saved to " + drive;
        }
    }
    public string CannotSave { get { return Chinese ? "无法保存" : "Could not save replay"; } }
    public string MissingEncoder
    {
        get { return Chinese ? "缺少 bin\\ffmpeg.exe，请保留完整目录" : "Missing bin\\ffmpeg.exe. Keep the application folder intact."; }
    }
    public string SavingToast { get { return Chinese ? "正在保存回放…" : "Saving replay…"; } }
    public string EmptyToast { get { return Chinese ? "尚未录制回放" : "No replay yet"; } }
    public string FailedToast { get { return Chinese ? "回放保存失败" : "Save failed"; } }
    public string ToastError { get { return Chinese ? "保存提示未显示 " : "Could not show save notification: "; } }

    public string ShortcutBusy { get { return Chinese ? "快捷键被占用" : "Key in use"; } }
    public string Shortcut { get { return Chinese ? "保存快捷键" : "Save shortcut"; } }
    public string EditShortcut { get { return Chinese ? "保存快捷键…" : "Save shortcut…"; } }
    public string PhotoKeyHelp
    {
        get { return Chinese ? "直接按键，或在下方组合。回车保存。" : "Press a shortcut or choose below. Enter saves."; }
    }
    public string GlobalKeyWarning
    {
        get { return Chinese ? "全局快捷键会占用这个按键，可能影响其他应用。" : "This global key may override normal typing or app shortcuts."; }
    }
    public string InvalidPhotoKey
    {
        get { return Chinese ? "此按键不可用，请换一个按键或组合。" : "Unavailable key. Choose another key or combination."; }
    }
    public string MainKey { get { return Chinese ? "主键" : "Main key"; } }
    public string InvalidShortcut { get { return Chinese ? "请使用组合键或 F1 至 F11" : "Use a key combination or F1–F11."; } }
    public string Conflict { get { return Chinese ? "已被占用，请换一个组合键" : "Already in use. Try another shortcut."; } }
    public string ShortcutFailed { get { return Chinese ? "保存失败，已保留原快捷键" : "Save failed. Your old shortcut still works."; } }
    public string ShortcutHelp { get { return Chinese ? "按下新组合键，回车保存" : "Press a new shortcut, then Enter to save."; } }
    public string Restore { get { return Chinese ? "恢复默认" : "Reset"; } }
    public string Cancel { get { return Chinese ? "取消" : "Cancel"; } }
    public string Save { get { return Chinese ? "保存" : "Save"; } }

    public string FolderPrompt { get { return Chinese ? "选择回放和截图的保存位置" : "Choose a folder for replays and screenshots"; } }
    public string LocationChanged { get { return Chinese ? "保存位置已更新" : "Save location updated"; } }
    public string Unchanged { get { return Chinese ? "设置未更改" : "Settings unchanged"; } }
    public string SystemDefault { get { return Chinese ? "系统默认" : "System default"; } }
    public string DeviceDisconnected { get { return Chinese ? "设备已断开" : "Device disconnected"; } }
    public string NoDevices { get { return Chinese ? "无可用设备" : "No devices available"; } }
    public string DeviceError { get { return Chinese ? "无法读取设备" : "Could not list devices"; } }
    public string Native { get { return Chinese ? "跟随屏幕" : "Native"; } }
    public string Default { get { return Chinese ? "默认" : "Default"; } }
    public string FollowPrimary { get { return Chinese ? "跟随主屏" : "Follow primary display"; } }
    public string ScreenDisconnected { get { return Chinese ? "屏幕已断开" : "Display disconnected"; } }
    public string ScreenError { get { return Chinese ? "无法读取屏幕" : "Could not list displays"; } }
    public string Primary { get { return Chinese ? "主屏" : "Primary"; } }
    public string Disconnected { get { return Chinese ? "已断开" : "Disconnected"; } }
    public string Selected { get { return Chinese ? "已指定" : "Custom"; } }
    public string ChangeLocation { get { return Chinese ? "更改位置…" : "Change folder…"; } }
    public string Screen { get { return Chinese ? "屏幕" : "Display"; } }
    public string Resolution { get { return Chinese ? "分辨率" : "Resolution"; } }
    public string Quality { get { return Chinese ? "画质" : "Quality"; } }
    public string QualityName(int value)
    {
        if (value == Preferences.Ultra)
            return Chinese ? "极致" : "Ultra";
        if (value == Preferences.High)
            return Chinese ? "高清" : "High";
        return Chinese ? "标准" : "Standard";
    }
    public string RateLimit(int mbps)
    {
        return Chinese ? "最高 " + mbps + " Mbps" : "Up to " + mbps + " Mbps";
    }
    public string FrameRate { get { return Chinese ? "帧率" : "Frame rate"; } }
    public string Length { get { return Chinese ? "回放时长" : "Replay length"; } }
    public string SliderHelp
    {
        get { return Chinese ? "左右方向键调整，回车确认" : "Use the arrow keys to adjust, then press Enter to confirm."; }
    }
    public string Sound { get { return Chinese ? "系统声音" : "System audio"; } }
    public string Output { get { return Chinese ? "播放设备" : "Output device"; } }
    public string Mic { get { return Chinese ? "麦克风输入" : "Microphone"; } }
    public string MicTip
    {
        get { return Chinese ? "录制麦克风或其他输入设备的声音" : "Record audio from a microphone or another input device"; }
    }
    public string Input { get { return Chinese ? "输入设备" : "Input device"; } }

    public string DisplayPrefix { get { return Chinese ? "显示器 " : "Display "; } }
    public string PrimarySuffix { get { return Chinese ? "（主屏）" : " (primary)"; } }
    public string FallbackScreen { get { return Chinese ? "备用屏幕" : "Fallback display"; } }
    public string Reconnect
    {
        get { return Chinese ? "没有可用屏幕，连接后将自动恢复录制" : "Recording will resume when a display is available."; }
    }

    public string WriteFailed { get { return Chinese ? "音频写入失败" : "Could not write audio"; } }
    public string QueueFull { get { return Chinese ? "音频写入队列已满" : "Audio queue full"; } }
    public string Unplugged { get { return Chinese ? "设备未连接" : "Device not connected"; } }
    public string DeviceParams { get { return Chinese ? "不支持的设备参数" : "Unsupported device settings"; } }
    public string AudioFormat { get { return Chinese ? "不支持的音频格式" : "Unsupported audio format"; } }
    public string NoMic { get { return Chinese ? "麦克风不可用" : "Mic unavailable"; } }
    public string NoSound { get { return Chinese ? "系统声音不可用" : "Audio unavailable"; } }
    public string NoAudio { get { return Chinese ? "声音设备不可用" : "No audio devices"; } }

    public string Incomplete { get { return Chinese ? "录制片段不完整" : "Incomplete video segment"; } }
    public string DiskFull
    {
        get { return Chinese ? "录制临时目录所在磁盘空间不足，等待重试" : "Not enough disk space for temporary files. Waiting to retry."; }
    }
    public string BadIndex { get { return Chinese ? "录制片段索引无效" : "Invalid video segment index"; } }
    public string BadDuration { get { return Chinese ? "录制片段时长异常" : "Invalid video segment duration"; } }
    public string PipeError { get { return Chinese ? "音频管道中断，" : "Audio pipe closed: "; } }
    public string NoSegments { get { return Chinese ? "尚未生成可保存片段" : "No replay segments available yet"; } }
    public string MuxError
    {
        get { return Chinese ? "封装 MP4 失败，请检查磁盘空间" : "Could not create the MP4 file. Check available disk space."; }
    }
    public string JobError { get { return Chinese ? "无法初始化进程保护" : "Could not initialize process protection"; } }
    public string ChildError { get { return Chinese ? "无法绑定子进程" : "Could not attach child process"; } }
}
