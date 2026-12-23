using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;
using System.Linq;

// Align the two devices by their WASAPI packet timestamps, even when the render device is silent.
sealed class Mix
{
    public const int Rate = 48000, Chunk = 480;
    readonly float[] ring = new float[Rate * 2];
    readonly byte[] output = new byte[Chunk * 8];
    static readonly byte[] silence = new byte[Chunk * 8];
    long lastSample;
    public long Cursor { get; private set; }
    public void Add(float[] samples, int frames, int channels, int rate, long start, bool mono)
    {
        if (rate == Rate && channels == 2 && !mono)
        {
            int startIndex = (int)Math.Min(frames, Math.Max(0, Cursor - start));
            int endIndex = (int)Math.Min(frames, Cursor + Rate - start);
            if (startIndex >= endIndex)
                return;
            lastSample = Math.Max(lastSample, start + endIndex);
            int pos = (int)((start + startIndex) % Rate) * 2;
            for (int i = startIndex * 2; i < endIndex * 2; i++)
            {
                ring[pos++] += samples[i];
                if (pos == ring.Length)
                    pos = 0;
            }
            return;
        }
        int length = (int)Math.Round((double)frames * Rate / rate);
        lastSample = Math.Max(lastSample, Math.Min(Cursor + Rate, start + length));
        for (int j = 0; j < length; j++)
        {
            long frame = start + j;
            if (frame < Cursor || frame >= Cursor + Rate)
                continue;
            int dest = (int)(frame % Rate) * 2;
            double offset = (double)j * rate / Rate;
            int first = Math.Min(frames - 1, (int)offset), second = Math.Min(first + 1, frames - 1);
            float t = (float)(offset - first);
            int a = first * channels, b = second * channels;
            float left = samples[a] + (samples[b] - samples[a]) * t;
            float right = channels == 1 ? left : samples[a + 1] + (samples[b + 1] - samples[a + 1]) * t;
            if (mono)
                left = right = (left + right) * .5f;
            ring[dest] += left;
            ring[dest + 1] += right;
        }
    }
    public void Flush(Stream stream, long end)
    {
        while (Cursor + Chunk <= end)
        {
            // WASAPI loopback stops delivering packets on a silent desktop. Keep
            // timestamps advancing without mixing or clearing empty samples.
            if (Cursor >= lastSample)
                stream.Write(silence, 0, silence.Length);
            else
            {
                int pos = (int)(Cursor % Rate) * 2;
                for (int i = pos; i < pos + Chunk * 2; i++)
                {
                    float sample = ring[i];
                    if (sample > 1f)
                        ring[i] = 1f;
                    else if (sample < -1f)
                        ring[i] = -1f;
                }
                Buffer.BlockCopy(ring, pos * sizeof(float), output, 0, output.Length);
                Array.Clear(ring, pos, Chunk * 2);
                stream.Write(output, 0, output.Length);
            }
            Cursor += Chunk;
        }
    }
}
sealed class Source : IDisposable
{
    readonly bool mic;
    readonly string selected;
    IDevices manager;
    IDevice device;
    IAudioClient client;
    ICapture capture;
    int rate, channels;
    float[] data;
    short[] pcm;
    string id;
    long retry, check;
    public string Warning;
    public Source(bool microphone, string selection)
    {
        mic = microphone;
        selected = selection;
    }
    void Open()
    {
        manager = (IDevices) new MMDevices();
        if (selected == "")
            manager.GetDefaultAudioEndpoint(mic ? 1 : 0, 0, out device);
        else
        {
            if (!Endpoint.All(mic).Any(x => x.Id == selected))
                throw new IOException("设备未连接");
            manager.GetDevice(selected, out device);
        }
        device.GetId(out id);
        Guid iid = typeof(IAudioClient).GUID;
        device.Activate(ref iid, 23, IntPtr.Zero, out client);
        IntPtr fmt;
        client.GetMixFormat(out fmt);
        try
        {
            int tag = (ushort)Marshal.ReadInt16(fmt);
            channels = Marshal.ReadInt16(fmt, 2);
            rate = Marshal.ReadInt32(fmt, 4);
            int bytes = Marshal.ReadInt16(fmt, 12);
            if (tag == 65534)
                tag = Marshal.ReadInt32(fmt, 24);
            if (rate < 8000 || rate > 384000 || channels < 1 || channels > 32)
                throw new IOException("不支持的设备参数");
            bool integer = tag == 1 && bytes == channels * 2;
            if (!integer && !(tag == 3 && bytes == channels * 4))
                throw new IOException("不支持的音频格式");
            client.Initialize(0, mic ? 0u : 0x20000u, 2000000, 0, fmt, IntPtr.Zero);
            int capacity;
            client.GetBufferSize(out capacity);
            data = new float[checked(capacity * channels)];
            pcm = integer ? new short[data.Length] : null;
        }
        finally
        {
            Marshal.FreeCoTaskMem(fmt);
        }
        iid = typeof(ICapture).GUID;
        client.GetService(ref iid, out capture);
        client.Start();
    }
    public void Read(Mix mix, long now, long origin)
    {
        if (selected == null || now < retry)
            return;
        try
        {
            if (capture == null)
            {
                Open();
                Warning = null;
                check = now + Mix.Rate * 3;
            }
            if (now >= check)
            {
                check = now + Mix.Rate * 3;
                if (selected == "")
                {
                    IDevice current;
                    manager.GetDefaultAudioEndpoint(mic ? 1 : 0, 0, out current);
                    string active;
                    try
                    {
                        current.GetId(out active);
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(current);
                    }
                    if (active != id)
                    {
                        Dispose();
                        Open();
                    }
                }
            }
            int count;
            capture.GetNextPacketSize(out count);
            while (count > 0)
            {
                IntPtr ptr;
                int n, flags;
                long position, qpc;
                capture.GetBuffer(out ptr, out n, out flags, out position, out qpc);
                try
                {
                    if ((flags & 2) == 0 && n > 0)
                    {
                        if (pcm == null)
                            Marshal.Copy(ptr, data, 0, n * channels);
                        else
                        {
                            Marshal.Copy(ptr, pcm, 0, n * channels);
                            for (int i = 0; i < n * channels; i++)
                                data[i] = pcm[i] / 32768f;
                        }
                        long at =
                            (long)Math.Round((qpc / 10000000.0 - origin / (double)Stopwatch.Frequency) * Mix.Rate);
                        if ((flags & 4) != 0 || Math.Abs(at - now) > Mix.Rate)
                            at = now - (long)n * Mix.Rate / rate;
                        mix.Add(data, n, channels, rate, at, mic);
                    }
                }
                finally
                {
                    capture.ReleaseBuffer(n);
                }
                capture.GetNextPacketSize(out count);
            }
        }
        catch (Exception ex)
        {
            if (Warning == null)
                Engine.Log((mic ? "mic: " : "render: ") + ex.Message);
            Warning = mic ? "麦克风不可用" : "系统声音不可用";
            Dispose();
            retry = now + Mix.Rate * 5;
        }
    }
    public void Dispose()
    {
        if (client != null)
            try
            {
                client.Stop();
            }
            catch (COMException)
            {
            }
        foreach (object obj in new object[] { capture, client, device, manager })
            if (obj != null)
                Marshal.ReleaseComObject(obj);
        capture = null;
        client = null;
        device = null;
        manager = null;
    }
}
static class Audio
{
    public static void Pump(Stream output, string render, string mic, Func<bool> stop, Action<string> status)
    {
        using (var playback = new Source(false, render)) using (var input = new Source(true, mic))
        {
            var mix = new Mix();
            long origin = Stopwatch.GetTimestamp();
            while (!stop())
            {
                long now = (long)((Stopwatch.GetTimestamp() - origin) * (double)Mix.Rate / Stopwatch.Frequency);
                playback.Read(mix, now, origin);
                input.Read(mix, now, origin);
                status(playback.Warning == null ? input.Warning
                       : input.Warning == null  ? playback.Warning
                                                : "声音设备不可用");
                mix.Flush(output, now - Mix.Rate / 12);
                // Poll well within the 200 ms device buffer and the 83 ms mixing delay.
                Thread.Sleep(30);
            }
        }
    }
}
