using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

// ddagrab numbers outputs separately for each DXGI adapter. DISPLAY2 need not be output 1.
sealed class Display
{
    public string Id, Label, DeviceName;
    public string NumberedName
    {
        get { return DeviceName.Replace(@"\\.\DISPLAY", Ui.Text.DisplayPrefix); }
    }
    public int Left, Top, Width, Height, Adapter, Output;
    public bool Primary, Nvidia;
    public string DeviceArgs
    {
        get {
            return "-init_hw_device d3d11va=screen:" + Adapter + " -filter_hw_device screen ";
        }
    }
    public long MonitorHandle;
    public const int DefaultFps = 60, MaxFps = 120;
    public static readonly int[] FrameRates = { MaxFps, DefaultFps, 50, 30, 24 };
    int shortEdge = 2160, maxFps = MaxFps;
    public int Quality { get; private set; }
    public Display WithLimits(Preferences prefs)
    {
        var result = (Display)MemberwiseClone();
        result.Quality = prefs.Quality;
        int size = prefs.ResolutionLimit, fps = prefs.FrameRateLimit;
        result.shortEdge =
            (size == 720 || size == 1080 || size == 1440) && size <= Math.Min(Width, Height) ? size : 2160;
        result.maxFps = FrameRates.Contains(fps) ? fps : DefaultFps;
        return result;
    }
    public int Numerator = 60, Denominator = 1;
    public double Fps
    {
        get {
            return Numerator <= 0 || Denominator <= 0 ? maxFps : Math.Min(maxFps, (double)Numerator / Denominator);
        }
    }
    public string Rate
    {
        get {
            return Fps >= maxFps ? maxFps.ToString() : Numerator + "/" + Denominator;
        }
    }
    public string FpsText
    {
        get {
            return Fps.ToString("0.##");
        }
    }
    public string FormatText
    {
        get {
            return VideoWidth + " × " + VideoHeight + " · " + FpsText + " FPS";
        }
    }
    double Ratio
    {
        get {
            if (Width <= 0 || Height <= 0)
                return 1;
            return Math.Min(1.0, Math.Min(shortEdge * 16.0 / 9.0 / Math.Max(Width, Height),
                                          (double)shortEdge / Math.Min(Width, Height)));
        }
    }
    public int VideoWidth
    {
        get {
            return Math.Max(2, Math.Min(Width / 2, (int)Math.Round(Width *Ratio / 2)) * 2);
        }
    }
    public int VideoHeight
    {
        get {
            return Math.Max(2, Math.Min(Height / 2, (int)Math.Round(Height *Ratio / 2)) * 2);
        }
    }
    // VBR ceilings at 60 fps, indexed by output pixels, then by recording quality.
    static readonly int[,] peakRates = { { 10, 16, 26 }, { 17, 30, 50 }, { 28, 50, 80 }, { 54, 90, 140 } };
    public int PeakMbps(int quality)
    {
        long pixels = (long)VideoWidth * VideoHeight;
        int size = pixels > 3686400 ? 3 : pixels > 2073600 ? 2 : pixels > 921600 ? 1 : 0;
        return (int)Math.Ceiling(peakRates[size, quality] * Math.Sqrt(Math.Max(15, Fps) / 60.0));
    }
    public int MaxMbps
    {
        get { return PeakMbps(Quality); }
    }

    // QueryDisplayConfig preserves fractional refresh rates such as 60000/1001.
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct PathInfo
    {
        public long SourceAdapter;
        public uint SourceId, SourceMode, SourceFlags;
        public long TargetAdapter;
        public uint TargetId, TargetMode, Technology, Rotation, Scaling;
        public int Num, Den;
        public uint Scan, Available, TargetFlags, Flags;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Unicode)]
    struct SourceName
    {
        public int Type, Size;
        public long Adapter;
        public uint Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Name;
    }
    [DllImport("user32.dll")]
    static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")]
    static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] PathInfo[] p, ref uint modes, [Out] byte[] m,
                                         IntPtr topology);
    [DllImport("user32.dll")]
    static extern int DisplayConfigGetDeviceInfo(ref SourceName name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string name, int mode, [In, Out] byte[] settings);
    static Dictionary<string, PathInfo> RefreshRates()
    {
        var rates = new Dictionary<string, PathInfo>(StringComparer.OrdinalIgnoreCase);
        uint n, m;
        if (GetDisplayConfigBufferSizes(2, out n, out m) != 0)
            return rates;
        var paths = new PathInfo[n];
        if (QueryDisplayConfig(2, ref n, paths, ref m, new byte[m * 64], IntPtr.Zero) != 0)
            return rates;
        for (int i = 0; i < n; i++)
        {
            var p = paths[i];
            if (p.Num <= 0 || p.Den <= 0)
                continue;
            var src = new SourceName { Type = 1, Size = Marshal.SizeOf(typeof(SourceName)), Adapter = p.SourceAdapter,
                                       Id = p.SourceId };
            if (DisplayConfigGetDeviceInfo(ref src) == 0 && !string.IsNullOrEmpty(src.Name))
                rates[src.Name] = p;
        }
        return rates;
    }
    void SetRefresh(string name, Dictionary<string, PathInfo> rates)
    {
        PathInfo info;
        if (rates.TryGetValue(name, out info))
        {
            Numerator = info.Num;
            Denominator = info.Den;
            return;
        }
        // DEVMODEW.dmSize and dmDisplayFrequency.
        var mode = new byte[220];
        mode[68] = 220;
        if (EnumDisplaySettings(name, -1, mode) && BitConverter.ToInt32(mode, 184) > 1)
            Numerator = BitConverter.ToInt32(mode, 184);
    }
    public string Filter
    {
        get {
            bool resize = Width != VideoWidth || Height != VideoHeight;
            if (resize && MonitorHandle != 0 && Nvidia)
                return "gfxcapture=hmonitor=" + MonitorHandle + ":width=" + VideoWidth + ":height=" + VideoHeight +
                       ":max_framerate=" + Rate + ":resize_mode=scale_aspect:scale_mode=bilinear";
            return "ddagrab=output_idx=" + Output + ":framerate=" + Rate + ":draw_mouse=1:dup_frames=1" +
                   (resize ? ",hwdownload,format=bgra,hwupload_cuda,scale_cuda=w=" + VideoWidth + ":h=" + VideoHeight +
                                 ":interp_algo=bilinear"
                           : "") +
                   (Nvidia || resize ? "" : ",hwdownload,format=bgra");
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct MonitorInfo
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Title;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Path;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Key;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct OutputDesc
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Name;
        public int Left, Top, Right, Bottom, Attached, Rotation;
        public IntPtr Monitor;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct AdapterDesc
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string Name;
        public uint Vendor, Device, Subsys, Rev;
        public UIntPtr Video, System, Shared;
        public long Luid;
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplayDevices(string name, int index, ref MonitorInfo info, int flags);
    [DllImport("dxgi.dll")]
    static extern int CreateDXGIFactory1(ref Guid iid, out IntPtr factory);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int Enumerate(IntPtr self, int index, out IntPtr item);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int Describe(IntPtr self, out OutputDesc desc);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int DescribeAdapter(IntPtr self, out AdapterDesc desc);
    static T Method<T>(IntPtr obj, int index)
        where T : class
    {
        IntPtr func = Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj), index * IntPtr.Size);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(func, typeof(T));
    }
    static bool Next(IntPtr obj, int slot, int index, out IntPtr child)
    {
        int hr = Method<Enumerate>(obj, slot)(obj, index, out child);
        if (hr == unchecked((int)0x887A0002))
            return false;
        Marshal.ThrowExceptionForHR(hr);
        return true;
    }
    // The tray is system-DPI aware. Only display enumeration and GDI screen capture
    // need physical desktop coordinates on monitors with different scale factors.
    [DllImport("user32.dll")]
    static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    public static T InPhysicalPixels<T>(Func<T> action)
    {
        IntPtr previous = IntPtr.Zero;
        try
        {
            // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE (Windows 10 1607+).
            previous = SetThreadDpiAwarenessContext(new IntPtr(-3));
        }
        catch (EntryPointNotFoundException)
        {
            // Earlier Windows 10 builds do not support per-thread DPI contexts.
        }
        try
        {
            return action();
        }
        finally
        {
            if (previous != IntPtr.Zero)
                SetThreadDpiAwarenessContext(previous);
        }
    }
    public static List<Display> All()
    {
        return InPhysicalPixels(EnumerateDisplays);
    }
    static List<Display> EnumerateDisplays()
    {
        var result = new List<Display>();
        var rates = RefreshRates();
        Guid iid = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        IntPtr factory, adapter, output;
        Marshal.ThrowExceptionForHR(CreateDXGIFactory1(ref iid, out factory));
        try
        {
            for (int a = 0; Next(factory, 12, a, out adapter); a++)
            {
                try
                {
                    AdapterDesc gpu;
                    Marshal.ThrowExceptionForHR(Method<DescribeAdapter>(adapter, 8)(adapter, out gpu));
                    for (int i = 0; Next(adapter, 7, i, out output); i++)
                    {
                        try
                        {
                            OutputDesc d;
                            Marshal.ThrowExceptionForHR(Method<Describe>(output, 7)(output, out d));
                            if (d.Attached == 0 || d.Right <= d.Left || d.Bottom <= d.Top)
                                continue;
                            MonitorInfo m = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
                            EnumDisplayDevices(d.Name, 0, ref m, 1);
                            var screen = new Display { DeviceName = d.Name,
                                                       Adapter = a,
                                                       Output = i,
                                                       Primary = d.Left == 0 && d.Top == 0,
                                                       Left = d.Left,
                                                       Top = d.Top,
                                                       Width = d.Right - d.Left,
                                                       Height = d.Bottom - d.Top,
                                                       Nvidia = gpu.Vendor == 0x10de,
                                                       Id = string.IsNullOrEmpty(m.Path) ? d.Name : m.Path };
                            screen.MonitorHandle = d.Monitor.ToInt64();
                            screen.SetRefresh(d.Name, rates);
                            screen.Label = screen.NumberedName + " · " + screen.Width + "×" + screen.Height +
                                           (screen.Primary ? Ui.Text.PrimarySuffix : "");
                            result.Add(screen);
                        }
                        finally
                        {
                            Marshal.Release(output);
                        }
                    }
                }
                finally
                {
                    Marshal.Release(adapter);
                }
            }
        }
        finally
        {
            Marshal.Release(factory);
        }
        return result;
    }
    public bool Preferred(string id)
    {
        return string.IsNullOrEmpty(id) ? Primary : string.Equals(Id, id, StringComparison.OrdinalIgnoreCase);
    }

    public bool SameCapture(Display other)
    {
        return other != null && Id == other.Id && MonitorHandle == other.MonitorHandle &&
               Adapter == other.Adapter && Output == other.Output && Width == other.Width &&
               Height == other.Height && Rate == other.Rate && VideoWidth == other.VideoWidth &&
               VideoHeight == other.VideoHeight && Quality == other.Quality;
    }

    public static Display Select(IEnumerable<Display> screens, string id)
    {
        // All() only includes attached desktop outputs. Never overwrite the user's choice.
        var screen = screens.OrderByDescending(d => d.Preferred(id)).ThenByDescending(d => d.Primary)
                            .ThenBy(d => d.Adapter).ThenBy(d => d.Output).FirstOrDefault();
        if (screen == null)
            throw new InvalidOperationException(Ui.Text.Reconnect);
        return screen;
    }
}
