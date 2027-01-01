using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Text.RegularExpressions;

sealed class Engine
{
    public static readonly string FF = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bin", "ffmpeg.exe");
    public static readonly string Root =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ReplayPocket");
    // The Windows Videos library may itself point to the disconnected drive.
    public static readonly string LocalVideos =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Videos", "ReplayPocket");
    static readonly string videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos,
                                                              Environment.SpecialFolderOption.DoNotVerify);
    public static readonly string DefaultVideos =
        string.IsNullOrEmpty(videos) ? LocalVideos : Path.Combine(videos, "ReplayPocket");
    public static void Log(string note)
    {
        try
        {
            lock (typeof(Engine))
            {
                string log = Path.Combine(Root, "status.log");
                if (File.Exists(log) && new FileInfo(log).Length > 131072)
                    File.WriteAllText(log, "");
                File.AppendAllText(log, DateTime.Now.ToString("s") + " " + note + Environment.NewLine);
            }
        }
        catch
        {
        }
    }
    public static void Clean(string path)
    {
        try
        {
            var d = new DirectoryInfo(path);
            if (!d.Exists || !Regex.IsMatch(d.Name, "^ring-[a-f0-9]{32}$") ||
                (d.Attributes & FileAttributes.ReparsePoint) != 0)
                return;
            foreach (var f in d.GetFiles())
                if (Regex.IsMatch(f.Name, @"^(s[0-9]{3}\.ts|p[0-9]+\.ts|segments\.csv(\.tmp)?)$"))
                    f.Delete();
            d.Delete();
        }
        catch
        {
        }
    }
    public readonly string dir;
    public volatile bool stopped, done;
    public volatile string error, audioWarning;
    volatile Process process;
    public int saving;

    readonly ReplayWindow window;
    readonly Thread worker;
    readonly object settingsLock = new object();
    int pendingDuration;
    readonly ManualResetEventSlim cancel = new ManualResetEventSlim(false);
    public int Count
    {
        get {
            return window.Count;
        }
    }
    public long Sequence
    {
        get {
            return window.Sequence;
        }
    }
    public long DiskBytes
    {
        get {
            return window.DiskBytes;
        }
    }
    public bool Short
    {
        get {
            return window.Short;
        }
    }
    public int EncoderId
    {
        get {
            var p = process;
            return p == null ? 0 : p.Id;
        }
    }
    long lastProgress;
    public volatile bool Recovering;

    public void SetDuration(int minutes)
    {
        lock (settingsLock)
        {
            if (Volatile.Read(ref saving) != 0)
                pendingDuration = minutes;
            else
                window.Resize(minutes);
        }
    }
    public void CheckProgress()
    {
        var p = process;
        if (!stopped && p != null &&
            Stopwatch.GetTimestamp() - Interlocked.Read(ref lastProgress) > 8L * Stopwatch.Frequency)
        {
            Log("No new frames, restarting capture");
            Recovering = true;
            if (p == process)
                Kill();
        }
    }
    static void BackgroundPriority(Process p)
    {
        try
        {
            p.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (System.ComponentModel.Win32Exception)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }
    public Engine(Display screen, string playback, string microphone, int minutes, string test = null)
    {
        dir = Path.Combine(test ?? Root, "ring-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        window = new ReplayWindow(dir, minutes);
        worker = new Thread(() => Run(screen, playback, microphone, test != null));
        worker.IsBackground = true;
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
    }
    static Process Proc(string work, string args)
    {
        var p = new Process();
        p.StartInfo = new ProcessStartInfo(FF, "-hide_banner -loglevel error -nostats -nostdin " +
                                                   args) { WorkingDirectory = work, UseShellExecute = false,
                                                           CreateNoWindow = true, RedirectStandardInput = true,
                                                           RedirectStandardError = true };
        return p;
    }
    void Run(Display screen, string playback, string microphone, bool test)
    {
        try
        {
            int failures = 0;
            while (!stopped)
            {
                long before = Sequence;
                try
                {
                    window.CheckSpace();
                    Capture(screen, playback, microphone, test);
                    if (stopped)
                        break;
                    error = Ui.Text.Stopped;
                }
                catch (Exception ex)
                {
                    if (stopped)
                        break;
                    error = ex.Message;
                }
                window.DiscardTail();
                Recovering = true;
                if (Sequence != before)
                    failures = 0;
                int delay = 1 << Math.Min(4, failures++);
                Log("capture retry in " + delay + "s: " + error);
                if (cancel.Wait(delay * 1000))
                    break;
            }
        }
        finally
        {
            done = true;
            if (stopped && Volatile.Read(ref saving) == 0)
                Clean(dir);
        }
    }

    void Capture(Display screen, string playback, string microphone, bool test)
    {
        bool audio = test || playback != null || microphone != null;
        if (test && screen == null)
            screen = new Display { Width = 2560, Height = 1440, Nvidia = true };
        string input = "";
        if (test)
            input = "-re -f lavfi -i sine=frequency=440:sample_rate=48000 ";
        else if (audio)
        {
            input = "-thread_queue_size 256 -probesize 32 -analyzeduration 0 -f f32le -ar 48000 -ac 2 -i pipe:0 ";
        }
        if (!test)
            input = screen.DeviceArgs + input;
        string video = test ? "testsrc2=size=" + screen.VideoWidth + "x" + screen.VideoHeight + ":rate=" + screen.Rate
                            : screen.Filter;
        int peak = screen.MaxMbps;
        // Keep the short GOP and independent replay segments for every preset.
        string preset = screen.Quality == Preferences.Ultra ? "p5 -tune hq" :
                        screen.Quality == Preferences.High ? "p4 -tune hq" : "p3 -tune ll";
        int cq = screen.Quality == Preferences.Ultra ? 13 : screen.Quality == Preferences.High ? 15 : 17;
        // Two surfaces cover normal recording. Keep an extra frame in flight at
        // high refresh rates, where throughput matters more than queue latency.
        int surfaces = screen.Fps > 60 ? 3 : 2;
        int gop = (int)Math.Ceiling(screen.Fps * ReplayWindow.SegmentSeconds);
        string args =
            input + "-filter_complex_threads 2 -filter_complex \"" + video + "[v]\" -map \"[v]\" " +
            (audio ? "-map 0:a -c:a aac -ac 2 -ar 48000 -b:a 192k " : "-an ") +
            "-c:v h264_nvenc -preset " + preset + " -multipass disabled -rc-lookahead 0 -surfaces " + surfaces +
            " -delay " + (surfaces - 1) + " -rc vbr -cq " + cq + " -b:v 0 -maxrate " + peak + "M -bufsize " + (peak * 2) +
            "M -g " + gop + " -bf 0 -forced-idr 1 -force_key_frames \"expr:gte(t,n_forced*" +
            ReplayWindow.SegmentSeconds + ")\" -r " + screen.Rate + " -fps_mode cfr " +
            "-f segment -segment_format mpegts -segment_format_options mpegts_flags=+initial_discontinuity " +
            "-segment_time " + ReplayWindow.SegmentSeconds + window.SegmentArgs;
        using (var p = Proc(dir, args))
        {
            p.StartInfo.RedirectStandardOutput = true;

            p.ErrorDataReceived += (s, e) =>
            {
                if (!stopped && !string.IsNullOrWhiteSpace(e.Data))
                {
                    Log(e.Data);
                    if (p == process && (e.Data.Contains("AcquireNextFrame failed") ||
                                         e.Data.Contains("Task finished with error code")))
                    {
                        Recovering = true;
                        try
                        {
                            if (!p.HasExited)
                                p.Kill();
                        }
                        catch (InvalidOperationException)
                        {
                        }
                        catch (System.ComponentModel.Win32Exception)
                        {
                        }
                    }
                }
            };
            if (stopped)
                return;
            p.Start();
            Interlocked.Exchange(ref lastProgress, Stopwatch.GetTimestamp());
            process = p;
            try
            {
                if (stopped)
                    return;
                Job.Attach(p);
                BackgroundPriority(p);
                p.BeginErrorReadLine();

                Exception audioError = null;
                bool stopAudio = false;
                Thread sound = null;
                if (!test && audio)
                {
                    sound = new Thread(() =>
                                       {
                                           try
                                           {
                                               Audio.Pump(p.StandardInput.BaseStream, playback, microphone,
                                                          () => stopped || Volatile.Read(ref stopAudio),
                                                          warning => audioWarning = warning);
                                           }
                                           catch (Exception ex)
                                           {
                                               audioError = ex;
                                               try
                                               {
                                                   if (!p.HasExited)
                                                       p.Kill();
                                               }
                                               catch
                                               {
                                               }
                                           }
                                       });
                    sound.IsBackground = true;
                    sound.SetApartmentState(ApartmentState.MTA);
                    sound.Start();
                }
                try
                {
                    window.Read(p.StandardOutput, () =>
                                                  {
                                                      Interlocked.Exchange(ref lastProgress, Stopwatch.GetTimestamp());
                                                      if (Recovering)
                                                          Log("capture recovered, retained " + Count + " segments");
                                                      error = null;
                                                      Recovering = false;
                                                  });
                }
                finally
                {
                    Volatile.Write(ref stopAudio, true);
                    Kill();
                    if (sound != null)
                        sound.Join(1500);
                }
                if (audioError != null && !stopped)
                    throw new IOException(Ui.Text.PipeError + audioError.Message, audioError);
            }
            finally
            {
                Kill();
                p.WaitForExit(2000);
                process = null;
            }
        }
    }
    void Kill()
    {
        try
        {
            var p = process;
            if (p != null && !p.HasExited)
                p.Kill();
        }
        catch
        {
        }
    }
    public void Stop(bool waitForCleanup = false)
    {
        stopped = true;
        cancel.Set();
        Kill();
        if (waitForCleanup)
            worker.Join(1800);
        if (done && saving == 0)
            Clean(dir);
    }
    public int SavedSeconds { get; private set; }
    public static bool SameFolder(string a, string b)
    {
        return string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
    }

    public static string SaveWithFallback(string folder, string fallback, Func<string, string> write)
    {
        try
        {
            return write(folder);
        }
        catch (Exception ex)
        {
            if (SameFolder(folder, fallback) ||
                !(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException ||
                  ex is NotSupportedException || ex is System.Security.SecurityException))
                throw;
            Log("save failed in " + folder + ": " + ex.Message + " Retrying in " + fallback);
            return write(fallback);
        }
    }

    public string Save(string folder, string name, int seconds, string fallback)
    {
        bool saved = false;
        try
        {
            long initial = Sequence;
            for (int i = 0; i < 28 && !done && !Recovering && Sequence == initial; ++i)
                Thread.Sleep(200);
            var list = window.Acquire(seconds);
            if (list.Length == 0)
                throw new Exception(Ui.Text.NoSegments);

            // Pin one snapshot across both attempts, even if capture advances or restarts.
            string path = SaveWithFallback(folder, fallback, target => Export(target, name, list));
            saved = true;
            SavedSeconds = list.Length * ReplayWindow.SegmentSeconds;
            return path;
        }
        finally
        {
            window.Release(saved);
            lock (settingsLock)
            {
                if (pendingDuration != 0)
                {
                    window.Resize(pendingDuration);
                    pendingDuration = 0;
                }
                Interlocked.Exchange(ref saving, 0);
            }
            if (done && stopped)
                Clean(dir);
        }
    }

    string Export(string folder, string name, ReplayWindow.Part[] list)
    {
        string path = Path.Combine(folder, name);
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".partial.mp4";
        try
        {
            Directory.CreateDirectory(folder);
            using (
                var p = Proc(
                    dir,
                    "-dts_delta_threshold 1 -f mpegts -i pipe:0 -map 0:v -map 0:a? -c copy -bsf:a aac_adtstoasc -n \"" +
                        tmp + "\""))
            {
                p.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data != null)
                        Log(e.Data);
                };
                p.Start();
                try
                {
                    Job.Attach(p);
                    BackgroundPriority(p);
                    p.BeginErrorReadLine();
                    using (var output = p.StandardInput.BaseStream)
                    {
                        var buffer = new byte[256 * 1024];
                        foreach (var item in list)
                            item.CopyTo(output, buffer);
                    }
                    if (!p.WaitForExit(60000) || p.ExitCode != 0 || new FileInfo(tmp).Length < 1024)
                        throw new IOException(Ui.Text.MuxError);
                }
                finally
                {
                    if (!p.HasExited)
                        p.Kill();
                }
            }
            File.Move(tmp, path);
            return path;
        }
        finally
        {
            try
            {
                if (File.Exists(tmp))
                    File.Delete(tmp);
            }
            catch
            {
            }
        }
    }
}
