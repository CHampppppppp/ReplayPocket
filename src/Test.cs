using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Threading;
using Keys = System.Windows.Forms.Keys;

class Test
{
    static void Check(bool ok, string reason)
    {
        if (!ok)
            throw new Exception(reason);
    }
    static void CheckLanguages()
    {
        var zh = new Ui(0x0804);
        Check(zh.Chinese && zh.SaveReplay == "保存回放" && zh.Minutes(5) == "5 分钟", "zh-CN");
        // English, German, Japanese, Traditional Chinese, Chinese (Singapore), and unknown.
        foreach (int id in new[] { 0x0409, 0x0407, 0x0411, 0x0404, 0x0c04, 0x1004, 0 })
        {
            var en = new Ui(id);
            Check(!en.Chinese && en.SaveReplay == "Save replay" && en.Minutes(1) == "1 min", "English fallback");
            Check(en.WithValue(en.Default, "60 FPS") == "Default (60 FPS)", "English video label");
        }
        var english = new Ui(0x0409);
        foreach (var property in typeof(Ui).GetProperties())
        {
            string cn = (string)property.GetValue(zh, null);
            string en = (string)property.GetValue(english, null);
            Check(!string.IsNullOrWhiteSpace(cn) && !string.IsNullOrWhiteSpace(en) &&
                  !en.Any(c => c >= 0x4e00 && c <= 0x9fff), "translation: " + property.Name);
        }
    }
    static void CheckPhotoKeys()
    {
        foreach (var key in new[] { Keys.G, Keys.D3, Keys.NumPad7, Keys.F9, Keys.F15, Keys.OemPeriod, Keys.End,
                                    Keys.Space, Keys.Enter, Keys.Left, Keys.OemOpenBrackets, Keys.PrintScreen })
        {
            foreach (var modifiers in new[] { Keys.None, Keys.Shift, Keys.Alt | Keys.Shift, Keys.Control | Keys.Alt,
                                              Hotkey.Win | Keys.Control, Hotkey.Modifiers })
                Check(Hotkey.Valid(modifiers | key, true), "valid screenshot key " + key);
        }
        foreach (var key in new[] { Keys.None, Keys.Control, Keys.Menu, Keys.ShiftKey, Keys.LWin, Keys.RControlKey,
                                    Keys.Alt | Keys.F4, Keys.F12, Keys.LButton, (Keys)0xffff, (Keys)(-1) })
            Check(!Hotkey.Valid(key, true), "invalid screenshot key " + key);
        Check(Hotkey.Flags(Hotkey.Modifiers | Keys.G) == 0x400f && Hotkey.Flags(Keys.Shift | Keys.Left) == 0x4004 &&
              Hotkey.Flags(Keys.F9) == 0x4000, "Win32 hotkey modifiers");
        Check(Hotkey.Format(Keys.Control | Keys.Shift | Keys.OemPeriod) == "Ctrl + Shift + ." &&
              Hotkey.Format(Hotkey.Win | Keys.D3) == "Win + 3", "hotkey labels");
        Check(Hotkey.Valid((Keys)Preferences.DefaultShortcut, false) && !Hotkey.Valid(Keys.G, false),
              "replay shortcut rules unchanged");
    }

    static void CheckOptions(string folder)
    {
        Directory.CreateDirectory(folder);
        var defaults = Preferences.Load(folder);
        Check(defaults.Input == null && defaults.Output == "" && defaults.Folder == Engine.DefaultVideos, "defaults");
        Check(defaults.ReplayMinutes == 5, "default duration");
        var settings = Path.Combine(folder, "settings.xml");
        File.WriteAllText(settings, "<Preferences><Microphone>true</Microphone></Preferences>");
        var legacy = Preferences.Load(folder);
        Check(legacy.ReplayMinutes == 5 && legacy.Microphone, "settings without a duration");
        Check(legacy.PhotosEnabled && legacy.PhotoShortcut == (int)System.Windows.Forms.Keys.F9 && !legacy.NativePhotos &&
              legacy.Shortcut == Preferences.DefaultShortcut, "upgrade without screenshot settings");
        foreach (int invalid in new[] { -1, 0, 31, int.MaxValue })
        {
            legacy.ReplayMinutes = invalid;
            Check(legacy.ReplayMinutes == 5, "invalid duration");
        }
        Check(defaults.Quality == Preferences.Standard && legacy.Quality == Preferences.Standard,
              "preserve standard recording settings on upgrade");
        legacy.Quality = -1;
        Check(legacy.Quality == Preferences.Standard, "invalid quality");
        legacy.Quality = 3;
        Check(legacy.Quality == Preferences.Standard, "unknown quality");
        var p = defaults.Copy();
        p.Quality = Preferences.Ultra;
        p.ScreenId = "monitor-b";
        p.InputId = "input-2";
        p.OutputId = "output-3";
        p.DirectoryPath = Path.Combine(folder, "custom folder");
        Preferences.VerifyFolder(p.Folder);
        Check(p.Input == null, "selecting an input enabled capture");
        p.Microphone = true;
        p.Playback = false;
        p.ReplayMinutes = 17;
        p.PhotoShortcut = (int)(Hotkey.Win | Keys.Control | Keys.Shift | Keys.OemPeriod);
        p.PhotosEnabled = false;
        p.NativePhotos = true;
        p.Save(folder);
        var read = Preferences.Load(folder);
        Check(read.ReplayMinutes == 17, "persist duration");
        Check(read.Quality == Preferences.Ultra, "persist quality");
        Check(!read.PhotosEnabled && read.PhotoShortcut == p.PhotoShortcut && read.NativePhotos && read.Shortcut == p.Shortcut,
              "independent screenshot preferences");
        Check(read.Input == p.InputId && read.Output == null && read.ScreenId == p.ScreenId && read.Folder == p.Folder,
              "settings");
        read.Microphone = false;
        read.Playback = true;
        read.DirectoryPath = "";
        read.Save(folder);
        var restored = Preferences.Load(folder);
        Check(restored.Input == null && restored.Output == p.OutputId && restored.Folder == Engine.DefaultVideos,
              "restore");
        var a = new Display { Id = "monitor-a", Primary = true, Adapter = 0, Output = 1, Nvidia = true };
        var b = new Display { Id = "monitor-b", Adapter = 1, Output = 0, DeviceName = @"\\.\DISPLAY4" };
        Check(b.NumberedName == Ui.Text.DisplayPrefix + "4", "Windows display number, independent of DXGI output");
        var fast = new Display { Width = 2560, Height = 1440, Numerator = 144, Nvidia = true };
        var slow = new Display { Width = 1920, Height = 1080, Numerator = 30, Nvidia = true };
        var frac = new Display { Width = 1920, Height = 1080, Numerator = 60000, Denominator = 1001, Nvidia = true };
        var large = new Display { Width = 5120, Height = 2880, Numerator = 120, Nvidia = true };
        var wide = new Display { Width = 5120, Height = 1440, Numerator = 120, Nvidia = true };
        var portrait = new Display { Width = 2160, Height = 3840, Numerator = 60, Nvidia = true };
        Check(fast.VideoWidth == 2560 && fast.VideoHeight == 1440 && fast.Rate == "120" &&
                  !fast.Filter.Contains("hwdownload"),
              "native 1440p");
        Check(slow.Fps == 30 && slow.Filter.Contains("framerate=30/1") && slow.VideoWidth == 1920, "30 Hz");
        Check(frac.Rate == "60000/1001", "fractional refresh");
        Check(fast.WithLimits(defaults).Rate == "60" && fast.WithLimits(legacy).Rate == "60" &&
                  slow.WithLimits(defaults).Fps == 30 && frac.WithLimits(defaults).Rate == "60000/1001",
              "default 60 cap");
        Check(new Display { Numerator = 90 }.WithLimits(new Preferences { FrameRateLimit = 120 }).Fps == 90,
              "native 90Hz");
        Check(fast.WithLimits(new Preferences { FrameRateLimit = 60 }).Fps == 60, "manual 60 on 144 Hz");
        Check(fast.WithLimits(new Preferences { FrameRateLimit = 120 }).Fps == 120, "manual 120 on 144 Hz");
        Check(portrait.WithLimits(new Preferences { FrameRateLimit = 120 }).Fps == 60, "60 Hz ceiling");
        Check(new Display { Numerator = 90 }.WithLimits(new Preferences()).Fps == 60, "automatic 90 Hz");
        Check(new Display { Numerator = 120000, Denominator = 1001 }.Rate == "120000/1001", "119.88 Hz");
        Check(large.VideoWidth == 3840 && large.VideoHeight == 2160 && large.Filter.Contains("scale_cuda"),
              "5K downscale");
        Check(wide.VideoWidth == 3840 && wide.VideoHeight == 1080, "ultrawide");
        Check(portrait.VideoWidth == 2160 && portrait.VideoHeight == 3840, "portrait");
        var limit = new Preferences { ResolutionLimit = 1080, FrameRateLimit = 30 };
        fast.MonitorHandle = 42;
        var low = fast.WithLimits(limit);
        Check(low.VideoWidth == 1920 && low.VideoHeight == 1080 && low.Fps == 30 &&
                  low.Filter.Contains("gfxcapture=hmonitor=42") && low.Filter.Contains("max_framerate=30"),
              "manual limits");
        Check(low.FormatText == "1920 × 1080 · 30 FPS" &&
                  fast.WithLimits(defaults).FormatText == "2560 × 1440 · 60 FPS" &&
                  frac.FormatText == "1920 × 1080 · " + (59.94).ToString("0.##") + " FPS",
              "tray shows effective recording parameters");
        Check(Screenshot.OutputSize(fast, limit) == new Size(1920, 1080) &&
              Screenshot.OutputSize(large, defaults) == new Size(3840, 2160) &&
              Screenshot.OutputSize(portrait, limit) == new Size(1080, 1920), "match replay resolution");
        var native = limit.Copy();
        native.NativePhotos = true;
        Check(Screenshot.OutputSize(fast, native) == new Size(2560, 1440) &&
              Screenshot.OutputSize(large, native) == new Size(5120, 2880) &&
              Screenshot.OutputSize(wide, native) == new Size(5120, 1440) &&
              fast.WithLimits(native).VideoWidth == 1920, "native photo does not change video limits");
        var hd = new Preferences { Quality = Preferences.High };
        var high = fast.WithLimits(hd);
        var ultra = fast.WithLimits(new Preferences { Quality = Preferences.Ultra });
        Check(high.MaxMbps == 50 && fast.WithLimits(defaults).MaxMbps == 28 && ultra.MaxMbps == 80 &&
              high.Rate == "60" && high.VideoWidth == 2560 && !high.SameCapture(ultra) &&
              high.SameCapture(fast.WithLimits(hd.Copy())), "1440p quality and encoder restart");
        hd.ResolutionLimit = 1080;
        var reduced = fast.WithLimits(hd);
        Check(reduced.PeakMbps(Preferences.Standard) == 17 && reduced.MaxMbps == 30 &&
              reduced.PeakMbps(Preferences.Ultra) == 50 &&
              Screenshot.OutputSize(fast, hd) == new Size(1920, 1080), "1080p quality uses output size");
        hd.FrameRateLimit = 30;
        Check(fast.WithLimits(hd).MaxMbps == 22, "quality follows frame rate");
        Check(new Ui(0x0804).QualityName(Preferences.High) == "高清" &&
              new Ui(0x0409).QualityName(Preferences.Ultra) == "Ultra", "quality labels");
        Console.WriteLine("Quality presets, upgrades, limits and persistence passed");
        var onlyFps = fast.WithLimits(new Preferences { FrameRateLimit = 24 });
        Check(onlyFps.VideoWidth == 2560 && onlyFps.Rate == "24" && onlyFps.Filter.Contains("framerate=24"),
              "fps only");
        var noUpscale = slow.WithLimits(new Preferences { ResolutionLimit = 2160, FrameRateLimit = 50 });
        Check(noUpscale.VideoWidth == 1920 && noUpscale.Fps == 30, "no upscaling");
        var small = fast.WithLimits(new Preferences { ResolutionLimit = 720 });
        Check(small.VideoWidth == 1280 && small.Rate == "60", "size only");
        Check(fast.WithLimits(new Preferences()).VideoWidth == 2560, "automatic mode");
        limit.Save(folder);
        var limits = Preferences.Load(folder);
        Check(limits.ResolutionLimit == 1080 && limits.FrameRateLimit == 30, "persist limits");
        var screens = new[] { b, a };
        Check(Display.Select(screens, "") == a && Display.Select(screens, p.ScreenId) == b, "screen selection");
        Check(a.Filter.Contains("output_idx=1") && b.DeviceArgs.Contains("screen:1") && b.Filter.Contains("hwdownload"),
              "DXGI routing");
        var c = new Display { Id = "monitor-c", Adapter = 2, Output = 0 };
        var d = new Display { Id = "monitor-d", Adapter = 3, Output = 0 };
        Check(Display.Select(new[] { d, c, a }, p.ScreenId) == a, "preferred missing, use primary");
        Check(Display.Select(new[] { d, c }, p.ScreenId) == c, "primary missing, use next attached output");
        Check(Display.Select(new[] { d }, p.ScreenId) == d && Display.Select(new[] { d }, "") == d,
              "last remaining display");
        Check(Display.Select(new[] { c, a, d, b }, p.ScreenId) == b && p.ScreenId == "monitor-b",
              "reconnect without changing the saved selection");
        Check(Display.Select(new[] { a, b }, "MONITOR-B") == b, "case-insensitive monitor path");
        var profile = a.WithLimits(defaults);
        Check(profile.SameCapture(a.WithLimits(defaults)) && !profile.SameCapture(b.WithLimits(defaults)) &&
              !fast.WithLimits(defaults).SameCapture(low), "switch only for a changed source or capture format");
        bool missing = false;
        try
        {
            Display.Select(new Display[0], p.ScreenId);
        }
        catch (InvalidOperationException ex)
        {
            missing = ex.Message == Ui.Text.Reconnect;
        }
        Check(missing, "no screen available");
        Console.WriteLine("Display fallback, last output, reconnect and empty desktop passed");
        var mix = new Mix();
        float[] stereo = new float[960];
        for (int i = 0; i < 480; i++)
        {
            stereo[2 * i] = .125f;
            stereo[2 * i + 1] = -.125f;
        }
        mix.Add(stereo, 480, 2, 480, 0, false);
        mix.Add(Enumerable.Repeat(.25f, 441).ToArray(), 441, 1, 480, 0, true);
        mix.Add(Enumerable.Repeat(2f, 160).ToArray(), 160, 1, 480, 480, true);
        using (var memory = new MemoryStream())
        {
            mix.Flush(data => memory.Write(data, 0, data.Length), 1440);
            var raw = memory.ToArray();
            Check(raw.Length == 1440 * 8 && BitConverter.ToSingle(raw, 0) == .375f &&
                      BitConverter.ToSingle(raw, 4) == .125f && BitConverter.ToSingle(raw, 479 * 8) == .375f &&
                      BitConverter.ToSingle(raw, 480 * 8) == 1f && BitConverter.ToSingle(raw, 960 * 8) == 0f,
                  "mix, resample, clamp and silence");
        }
        CheckPacketClock();
        CheckAudioWriter();
        CheckAudioTimeline();
        Console.WriteLine("Settings, routing and mixing passed");
    }

    static void CheckPacketClock()
    {
        var clock = new PacketClock(Mix.Rate);
        int length;
        for (int i = 0; i < 4000; i++)
        {
            long t = i * Mix.Chunk;
            int flags = i == 0 ? 1 : i == 9 ? 2 : i == 20 ? 4 : 0;
            long stamp = i == 0 ? 0 : i == 20 ? -100000 : t + (i % 2 == 0 ? 28 : -28);
            Check(clock.Place(t + 960, Mix.Chunk, flags, stamp, t + 1440, out length) == t && length == Mix.Chunk,
                  "timestamp jitter must not overlap packets or insert silence");
        }
        long resumed = 4000 * Mix.Chunk + 7200;
        Check(clock.Place(3000000, 960, 1, resumed, resumed + 960, out length) == resumed && length == 960,
              "preserve a real audio gap");
        Check(clock.Place(3000960, 480, 0, resumed + 960 + Mix.Rate, resumed + 960 + Mix.Rate, out length) ==
                  resumed + 960 + Mix.Rate,
              "loopback resumed after silence");

        clock = new PacketClock(44100);
        long next = 0;
        for (int i = 0; i < 441; i++)
        {
            Check(clock.Place(i * 100, 100, 0, next, next + 120, out length) == next, "resampler continuity");
            next += length;
        }
        Check(next == Mix.Rate, "fractional frames carried across packets");

        foreach (int sign in new[] { -1, 1 })
        {
            clock = new PacketClock(Mix.Rate);
            next = 0;
            for (int i = 0; i < 30000; i++)
            {
                long t = i * Mix.Chunk, stamp = t + sign * (i / 20);
                Check(clock.Place(t, Mix.Chunk, 0, stamp, stamp + 960, out length) == next &&
                          Math.Abs(length - Mix.Chunk) <= 1 && Math.Abs(next - stamp) < 100,
                      "gradual drift correction");
                next += length;
            }
        }
    }

    sealed class DelayedStream : MemoryStream
    {
        public readonly ManualResetEventSlim Gate = new ManualResetEventSlim(false);
        public override void Write(byte[] bytes, int start, int count)
        {
            if (!Gate.Wait(3000))
                throw new TimeoutException();
            base.Write(bytes, start, count);
        }
    }
    static void CheckAudioWriter()
    {
        using (var stream = new DelayedStream()) using (stream.Gate)
        {
            var block = new byte[Mix.Chunk * 8];
            int limit = AudioWriter.Capacity;
            Check(limit * Mix.Chunk >= 8 * Mix.Rate, "pipe can stall until the video watchdog runs");
            using (var writer = new AudioWriter(stream))
            {
                try
                {
                    for (int i = 0; i < limit; i++)
                    {
                        block[0] = (byte)i;
                        block[1] = (byte)(i >> 8);
                        writer.Enqueue(block);
                    }
                    bool full = false;
                    try
                    {
                        writer.Enqueue(block);
                    }
                    catch (IOException)
                    {
                        full = true;
                    }
                    Check(full, "stalled writer has bounded memory");
                }
                finally
                {
                    stream.Gate.Set();
                }
            }
            Check(stream.Length == block.Length * limit, "drain all buffered audio");
            for (int i = 0; i < limit; i++)
                Check(BitConverter.ToUInt16(stream.GetBuffer(), i * block.Length) == i, "queued audio order and ownership");
        }
    }

    static void CheckAudioTimeline()
    {
        // Ten minutes of silence with a short stereo signal straddling each
        // one-second ring boundary. Check both sides and the silent chunk after it.
        var mixer = new Mix();
        var tone = new float[8] { .5f, -.5f, .25f, -.25f, .125f, -.125f, 2f, -2f };
        using (var packet = new MemoryStream())
        {
            for (int second = 1; second <= 600; second++)
            {
                long boundary = second * (long)Mix.Rate;
                mixer.Flush(bytes =>
                            {},
                            boundary - Mix.Chunk);
                mixer.Add(tone, 4, 2, 4, boundary - 2, false);
                packet.SetLength(0);
                mixer.Flush(bytes => packet.Write(bytes, 0, bytes.Length), boundary + 2 * Mix.Chunk);
                byte[] data = packet.GetBuffer();
                int edge = Mix.Chunk * 8;
                Check(packet.Length == 3 * edge && BitConverter.ToSingle(data, edge - 16) == .5f &&
                          BitConverter.ToSingle(data, edge - 4) == -.25f &&
                          BitConverter.ToSingle(data, edge) == .125f && BitConverter.ToSingle(data, edge + 12) == -1f &&
                          BitConverter.ToSingle(data, 2 * edge + 12) == 0f && mixer.Cursor == boundary + Mix.Chunk * 2L,
                      "audio timeline, silence and ring wrap");
            }
        }
    }
    static void CheckPhotos(string folder)
    {
        string target = Path.Combine(folder, "photos");
        string local = Path.Combine(folder, "backup");
        const string name = "Screenshot-test.png";
        using (var frame = new Bitmap(160, 90, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
        {
            using (var g = Graphics.FromImage(frame))
                g.Clear(Color.Navy);
            frame.SetPixel(0, 0, Color.Red);
            frame.SetPixel(159, 89, Color.Lime);
            string original = Screenshot.Save(frame, frame.Size, name, target, local);
            Check(original == Path.Combine(target, name) && !Directory.Exists(local), "photo in preferred folder");
            string small = Screenshot.Save(frame, new Size(80, 45), name, target, local);
            Check(small == Path.Combine(local, name), "photo fallback on name collision");
            using (var photo = new Bitmap(original))
            using (var resized = new Bitmap(small))
            {
                Check(photo.RawFormat.Guid == System.Drawing.Imaging.ImageFormat.Png.Guid &&
                      photo.Size == frame.Size && photo.GetPixel(0, 0).ToArgb() == Color.Red.ToArgb() &&
                      photo.GetPixel(159, 89).ToArgb() == Color.Lime.ToArgb(), "lossless screenshot");
                Check(resized.Size == new Size(80, 45) && resized.GetPixel(30, 30).ToArgb() == Color.Navy.ToArgb(),
                      "scaled PNG");
            }
            string retry = Screenshot.Save(frame, frame.Size, "retry.png", original, local);
            Check(File.ReadAllBytes(original).SequenceEqual(File.ReadAllBytes(retry)), "identical local retry");
            bool failed = false;
            try { Screenshot.Save(frame, frame.Size, name, original, small); }
            catch (IOException) { failed = true; }
            Check(failed && !Directory.GetFiles(folder, "*.partial.png", SearchOption.AllDirectories).Any(),
                  "photo failure cleanup");
        }
        Console.WriteLine("PNG pixels, scaling, name collision, fallback and cleanup passed");
    }
    static void CheckWindow(string folder)
    {
        string dir = Path.Combine(folder, "expiry-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        long free = 2048L * 1024 * 1024;
        var w = new ReplayWindow(dir, 30, () => free);
        Action<int> add = i =>
        {
            string name = "p" + i + ".ts";
            byte[] packet = new byte[188];
            Buffer.BlockCopy(BitConverter.GetBytes(i), 0, packet, 32, 4);
            File.WriteAllBytes(Path.Combine(dir, name), packet);
            w.Read(new StringReader(name + ",0.000000,2.000000\n"), delegate {});
        };
        for (int i = 1; i <= 931; ++i)
            add(i);
        Check(w.Count == 900 && w.Sequence == 931 && w.DiskBytes == 900 * 188 && Directory.GetFiles(dir).Length == 900,
              "rolling files");
        var parts = w.Acquire(1800);
        for (int m = 30; m >= 1; m--)
        {
            w.Resize(m);
            Check(w.Count * ReplayWindow.SegmentSeconds == m * 60, "minute increments");
        }
        add(932);
        using (var copy = new MemoryStream())
        {
            var scratch = new byte[512];
            foreach (var item in parts)
                item.CopyTo(copy, scratch);
            byte[] bytes = copy.ToArray();
            for (int i = 0; i < 900; i++)
                Check(BitConverter.ToInt32(bytes, i * 188 + 32) == i + 32, "snapshot order");
        }
        w.Release(false);
        Check(Directory.GetFiles(dir).Length == 30, "clean expired files");
        w.Resize(30);
        Check(w.Count == 30, "do not resurrect expired parts");
        bool rejected = false;
        File.WriteAllBytes(Path.Combine(dir, "p933.ts"), new byte[188]);
        try
        {
            w.Read(new StringReader("p933.ts,0.000000,0.670000\n"), delegate {});
        }
        catch (InvalidDataException)
        {
            rejected = true;
        }
        w.DiscardTail();
        Check(rejected && w.Sequence == 932 && Directory.GetFiles(dir).Length == 30, "ignore partial tail");
        add(933);
        var pinned = w.Acquire(1800);
        free = 500L * 1024 * 1024;
        bool halted = false;
        try
        {
            w.CheckSpace();
        }
        catch (IOException)
        {
            halted = true;
        }
        Check(halted && w.Short && pinned.All(p => File.Exists(p.PathName)), "low disk protects in-progress save");
        w.Release(false);
        free = 950L * 1024 * 1024;
        w.CheckSpace();
        Check(w.Short && w.Count == 1 && Directory.GetFiles(dir).Length == 1, "shorten on low disk");
        free = 2048L * 1024 * 1024;
        w.Resize(1);
        for (int i = 934; i < 964; ++i)
            add(i);
        Check(!w.Short && w.Count == 30, "resume full window");
        // Start with a full five-minute replay. Complete the save after three more
        // segments have arrived, so some pinned files have already rotated out.
        w.Resize(5);
        for (int i = 964; i <= 1083; i++)
            add(i);
        var first = w.Acquire(300);
        Check(first.Length == 150 && first.Last().PathName == Path.Combine(dir, "p1083.ts"), "full five minutes");
        for (int i = 1084; i <= 1086; i++)
            add(i);
        w.Release(true);
        Check(w.Count == 3 && w.Sequence == 1086 && Directory.GetFiles(dir).Length == 3 &&
              first.All(part => !File.Exists(part.PathName)), "keep footage captured during export");

        for (int i = 1087; i <= 1173; i++)
            add(i);
        var second = w.Acquire(300);
        Check(second.Length == 90 && second.Select(p => Path.GetFileName(p.PathName)).SequenceEqual(
                  Enumerable.Range(1084, 90).Select(i => "p" + i + ".ts")), "three new minutes, no overlap or gap");
        w.Release(false);
        Check(w.Acquire(300).SequenceEqual(second), "failed save keeps the same footage");
        w.Release(true);
        Check(w.Count == 0 && w.Acquire(300).Length == 0, "no duplicate on immediate retry");
        w.Release(false);

        for (int i = 1174; i <= 1353; i++)
            add(i);
        var capped = w.Acquire(300);
        Check(capped.Length == 150 && capped.First().PathName == Path.Combine(dir, "p1204.ts"), "six minutes capped at five");
        w.Resize(1);
        for (int i = 1354; i <= 1385; i++)
            add(i);
        w.Release(true);
        Check(w.Count == 30 && w.Acquire(60).First().PathName == Path.Combine(dir, "p1356.ts"),
              "entire snapshot expired during export");
        w.Release(true);
        Check(Directory.GetFiles(dir).Length == 0, "all saved files reclaimed");
        Console.WriteLine("5 min then 3 min, retry, no overlap, duration cap and concurrent rotation passed");
        Directory.Delete(dir);
        Console.WriteLine("All durations, pinned save, expiry, incomplete tail and low disk passed");
    }
    static void CheckRecovery(Engine e)
    {
        int previous = e.EncoderId;
        long seq = e.Sequence;
        using (var child = System.Diagnostics.Process.GetProcessById(previous))
        {
            Check(child.MainModule.FileName.Equals(Engine.FF, StringComparison.OrdinalIgnoreCase) &&
                      previous == e.EncoderId,
                  "only stop the test encoder");
            child.Kill();
        }
        for (int i = 0; i < 150 && (e.EncoderId == previous || e.Sequence <= seq || e.Recovering); i++)
            Thread.Sleep(100);
        Check(e.EncoderId != previous && e.EncoderId != 0 && e.Sequence > seq && !e.Recovering && e.Count >= seq + 1,
              "encoder restart and history retention");
        Console.WriteLine("Encoder restarted with previous segments intact");
    }
    static long SavedThrough(Engine e)
    {
        // A new segment can arrive between the two reads.
        long sequence;
        int count;
        do
        {
            sequence = e.Sequence;
            count = e.Count;
        } while (sequence != e.Sequence);
        return sequence - count;
    }
    static void CheckSave(Engine e, string folder)
    {
        string custom = Path.Combine(folder, "custom folder");
        string local = Path.Combine(folder, "local");
        string blocked = Path.Combine(folder, "blocked");
        File.WriteAllText(blocked, "not a directory");
        Check(Engine.SameFolder(local, local.ToUpperInvariant() + "\\"), "same location");

        e.saving = 1;
        string first = e.Save(blocked, "test1.mp4", 6, local);
        Check(first == Path.Combine(local, "test1.mp4") && File.Exists(first) && e.SavedSeconds == 6 &&
              e.saving == 0, "fallback when directory creation fails");

        long firstEnd = SavedThrough(e);
        // Fail the final rename after FFmpeg has finished. Never overwrite the existing clip.
        string existing = Path.Combine(custom, "test2.mp4");
        File.WriteAllText(existing, "original");
        e.saving = 1;
        string second = e.Save(custom, "test2.mp4", 6, local);
        Check(second == Path.Combine(local, "test2.mp4") && File.Exists(second) &&
              File.ReadAllText(existing) == "original", "fallback on rename failure");
        long secondEnd = SavedThrough(e);
        Check(e.SavedSeconds > 0 && e.SavedSeconds == Math.Min(6L, (secondEnd - firstEnd) * ReplayWindow.SegmentSeconds),
              "successful fallback skips the previous clip");
        Check(!Directory.GetFiles(folder, "*.partial.mp4", SearchOption.AllDirectories).Any(), "partial cleanup");

        e.saving = 1;
        bool failed = false;
        try
        {
            e.Save(blocked, "error.mp4", 6, existing);
        }
        catch (IOException)
        {
            failed = true;
        }
        Check(failed && e.saving == 0 && File.ReadAllText(existing) == "original" &&
              SavedThrough(e) == secondEnd, "both locations unavailable, keep unsaved footage");

        File.Delete(blocked);
        e.saving = 1;
        string normal = e.Save(blocked, "test3.mp4", 6, local);
        Check(normal == Path.Combine(blocked, "test3.mp4") && File.Exists(normal) &&
              !File.Exists(Path.Combine(local, "test3.mp4")) && e.SavedSeconds > 0 &&
              e.SavedSeconds == Math.Min(6L, (SavedThrough(e) - secondEnd) * ReplayWindow.SegmentSeconds),
              "preferred folder recovered with unsaved footage");
        Console.WriteLine("Save fallback, rename conflict, double failure and recovery passed");
    }
    static int Main(string[] a)
    {
        string folder = Path.GetFullPath(a[0]);
        CheckLanguages();
        CheckPhotoKeys();
        CheckOptions(folder);
        CheckPhotos(folder);
        CheckWindow(folder);
        var display =
            a.Length > 1 && a[1] == "4k"   ? new Display { Width = 3840, Height = 2160, Numerator = 144, Nvidia = true }
            : a.Length > 1 && a[1] == "30" ? new Display { Width = 1920, Height = 1080, Numerator = 30, Nvidia = true }
            : a.Length > 1 && a[1] == "59"
                ? new Display { Width = 1920, Height = 1080, Numerator = 60000, Denominator = 1001, Nvidia = true }
                : null;
        var e = new Engine(display, null, null, Preferences.DefaultMinutes, folder);
        try
        {
            for (int i = 0; i < 140 && e.Count < 4 && !e.done; i++)
                Thread.Sleep(100);
            Console.WriteLine("Ready " + e.Count + " " + e.error);
            if (e.Count < 4)
                return 1;
            CheckRecovery(e);
            CheckSave(e, folder);
        }
        finally
        {
            e.Stop(true);
        }
        return Directory.Exists(e.dir) ? 2 : 0;
    }
}
