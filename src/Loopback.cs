using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;

using System.Collections.Generic;
[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class MMDevices
{
}
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevices
{
    void EnumAudioEndpoints(int flow, int mask, out IDeviceList devices);
    void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
    void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice device);
}
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevice
{
    void Activate(ref Guid iid, int ctx, IntPtr options, [MarshalAs(UnmanagedType.Interface)] out IAudioClient client);
    void OpenPropertyStore(int flags, out IProps props);
    void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
}
[ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioClient
{
    void Initialize(int mode, uint flags, long duration, long period, IntPtr format, IntPtr session);
    void GetBufferSize(out int frames);
    void GetStreamLatency();
    void GetCurrentPadding();
    void IsFormatSupported();
    void GetMixFormat(out IntPtr format);
    void GetDevicePeriod();
    void Start();
    void Stop();
    void Reset();
    void SetEventHandle();
    void GetService(ref Guid guid, [MarshalAs(UnmanagedType.Interface)] out ICapture capture);
}
[ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ICapture
{
    void GetBuffer(out IntPtr ptr, out int frames, out int flags, out long position, out long qpc);
    void ReleaseBuffer(int frames);
    void GetNextPacketSize(out int count);
}

[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDeviceList
{
    void GetCount(out int count);
    void Item(int index, out IDevice device);
}
[ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IProps
{
    void GetCount();
    void GetAt();
    void GetValue(ref PropertyKey key, out PropValue value);
}
[StructLayout(LayoutKind.Sequential, Pack = 4)]
struct PropertyKey
{
    public Guid Format;
    public int Index;
}
[StructLayout(LayoutKind.Explicit, Size = 24)]
struct PropValue
{
    [FieldOffset(0)]
    public ushort Type;
    [FieldOffset(8)]
    public IntPtr Text;
}
sealed class Endpoint
{
    public string Id, Name;
    [DllImport("ole32.dll")]
    static extern int PropVariantClear(ref PropValue v);
    public static List<Endpoint> All(bool mic)
    {
        var result = new List<Endpoint>();
        IDevices manager = (IDevices) new MMDevices();
        IDeviceList list = null;
        try
        {
            manager.EnumAudioEndpoints(mic ? 1 : 0, 1, out list);
            int count;
            list.GetCount(out count);
            for (int i = 0; i < count; i++)
            {
                IDevice device = null;
                IProps store = null;
                try
                {
                    list.Item(i, out device);
                    string id;
                    device.GetId(out id);
                    device.OpenPropertyStore(0, out store);
                    var key = new PropertyKey { Format = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Index = 14 };
                    PropValue value;
                    store.GetValue(ref key, out value);
                    try
                    {
                        result.Add(new Endpoint { Id = id,
                                                  Name = value.Type == 31 ? Marshal.PtrToStringUni(value.Text) : id });
                    }
                    finally
                    {
                        PropVariantClear(ref value);
                    }
                }
                catch (COMException)
                { /* The device may disappear between enumeration and lookup. */
                }
                finally
                {
                    if (store != null)
                        Marshal.ReleaseComObject(store);
                    if (device != null)
                        Marshal.ReleaseComObject(device);
                }
            }
        }
        finally
        {
            if (list != null)
                Marshal.ReleaseComObject(list);
            Marshal.ReleaseComObject(manager);
        }
        return result;
    }
}
