using System;
using System.Runtime.InteropServices;
using System.Diagnostics;
// Close child processes even when the tray process terminates unexpectedly (64-bit Windows).
static class Job
{
    [DllImport("kernel32.dll")]
    static extern IntPtr CreateJobObject(IntPtr a, string name);
    [DllImport("kernel32.dll")]
    static extern bool SetInformationJobObject(IntPtr h, int type, byte[] info, int size);
    [DllImport("kernel32.dll")]
    static extern bool AssignProcessToJobObject(IntPtr h, IntPtr proc);
    static readonly IntPtr handle = CreateJobObject(IntPtr.Zero, null);
    static Job()
    {
        byte[] info = new byte[144];
        info[17] = 0x20;
        if (!SetInformationJobObject(handle, 9, info, info.Length))
            throw new Exception(Ui.Text.JobError);
    }
    public static void Attach(Process p)
    {
        if (!AssignProcessToJobObject(handle, p.Handle))
            throw new Exception(Ui.Text.ChildError);
    }
}
