using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;
using System.Linq;

// WASAPI's device position counts sample frames. Use timestamps to anchor the
// stream, not to move each packet independently (which creates clicks).
sealed class PacketClock
{
    readonly int rate;
    long nextDevice, nextOutput, remainder;
    bool started, havePosition;
    double drift;

    public PacketClock(int sampleRate)
    {
        rate = sampleRate;
    }

    public long Place(long position, int frames, int flags, long stamp, long now, out int length)
    {
        const int Discontinuity = 1, TimestampError = 4;
        bool valid = (flags & TimestampError) == 0 && Math.Abs(stamp - now) <= Mix.Rate;
        bool gap = (flags & Discontinuity) != 0 || (valid && havePosition && position != nextDevice);
        // Loopback may stop delivering packets during silence. Preserve that gap.
        if (!started || gap || (valid && Math.Abs(stamp - nextOutput) > Mix.Rate / 20))
        {
            long anchor = valid ? stamp : now - (long)frames * Mix.Rate / rate;
            nextOutput = started ? Math.Max(nextOutput, anchor) : anchor;
            remainder = rate / 2;
            drift = 0;
        }
        else if (valid)
        {
            // Follow sustained clock drift gradually. Resample a packet by one
            // frame instead of inserting silence or adding two samples together.
            drift += (stamp - nextOutput - drift) / 100;
        }

        long scaled = remainder + (long)frames * Mix.Rate;
        length = (int)(scaled / rate);
        remainder = scaled % rate;
        if (length > 1 && Math.Abs(drift) > Mix.Rate / 1000)
        {
            int correction = Math.Sign(drift);
            length += correction;
            drift -= correction;
        }
        started = true;
        havePosition = valid;
        nextDevice = position + frames;
        long start = nextOutput;
        nextOutput += length;
        return start;
    }
}

// One producer and one consumer. A blocked FFmpeg pipe must never stall
// WASAPI reads. Slots are reused and stay reserved until Write completes.
sealed class AudioWriter : IDisposable
{
    // Allow the encoder's eight-second progress watchdog to handle a stalled
    // video stream first. Allocate only the blocks actually needed by the pipe.
    internal const int Capacity = 10 * Mix.Rate / Mix.Chunk;
    readonly Queue<byte[]> pending = new Queue<byte[]>();
    readonly Stack<byte[]> spare = new Stack<byte[]>();
    readonly Stream output;
    readonly Thread worker;
    bool closed;
    Exception error;

    public AudioWriter(Stream output)
    {
        this.output = output;
        worker = new Thread(Drain) { IsBackground = true, Name = "ReplayPocket PCM" };
        worker.Start();
    }

    public void Enqueue(byte[] data)
    {
        lock (pending)
        {
            if (error != null)
                throw new IOException(Ui.Text.WriteFailed, error);
            if (closed)
                throw new ObjectDisposedException("AudioWriter");
            // A sustained stall follows Engine's normal encoder recovery path.
            if (pending.Count == Capacity)
                throw new IOException(Ui.Text.QueueFull);
            byte[] slot = spare.Count == 0 ? new byte[Mix.Chunk * 8] : spare.Pop();
            Buffer.BlockCopy(data, 0, slot, 0, slot.Length);
            pending.Enqueue(slot);
            if (pending.Count == 1)
                Monitor.Pulse(pending);
        }
    }

    void Drain()
    {
        try
        {
            while (true)
            {
                byte[] slot;
                lock (pending)
                {
                    while (!closed && pending.Count == 0)
                        Monitor.Wait(pending);
                    if (pending.Count == 0)
                        return;
                    slot = pending.Peek();
                }
                output.Write(slot, 0, slot.Length);
                lock (pending)
                {
                    spare.Push(pending.Dequeue());
                }
            }
        }
        catch (Exception ex)
        {
            lock (pending) error = ex;
        }
    }

    public void Dispose()
    {
        lock (pending)
        {
            closed = true;
            Monitor.Pulse(pending);
        }
        // Engine owns the pipe and kills the encoder on stop or failure.
        worker.Join(500);
    }
}

// Mix the two sources on a common 48 kHz timeline.
sealed class Mix
{
    public const int Rate = 48000, Chunk = 480;
    readonly float[] ring = new float[Rate * 2];
    readonly byte[] output = new byte[Chunk * 8];
    static readonly byte[] silence = new byte[Chunk * 8];
    long lastSample;
    public long Cursor { get; private set; }
    public void Add(float[] samples, int frames, int channels, int length, long start, bool mono)
    {
        if (length == frames && channels == 2 && !mono)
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
        lastSample = Math.Max(lastSample, Math.Min(Cursor + Rate, start + length));
        for (int j = 0; j < length; j++)
        {
            long frame = start + j;
            if (frame < Cursor || frame >= Cursor + Rate)
                continue;
            int dest = (int)(frame % Rate) * 2;
            double offset = (double)j * frames / length;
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
    public void Flush(Action<byte[]> write, long end)
    {
        while (Cursor + Chunk <= end)
        {
            // WASAPI loopback stops delivering packets on a silent desktop. Keep
            // timestamps advancing without mixing or clearing empty samples.
            if (Cursor >= lastSample)
                write(silence);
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
                write(output);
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
    PacketClock clock;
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
                throw new IOException(Ui.Text.Unplugged);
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
                throw new IOException(Ui.Text.DeviceParams);
            bool integer = tag == 1 && bytes == channels * 2;
            if (!integer && !(tag == 3 && bytes == channels * 4))
                throw new IOException(Ui.Text.AudioFormat);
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
        clock = new PacketClock(rate);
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
                    long stamp = (long)Math.Round((qpc / 10000000.0 - origin / (double)Stopwatch.Frequency) * Mix.Rate);
                    int length;
                    long at = clock.Place(position, n, flags, stamp, now, out length);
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
                        mix.Add(data, n, channels, length, at, mic);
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
            Warning = mic ? Ui.Text.NoMic : Ui.Text.NoSound;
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
        using (var playback = new Source(false, render)) using (var input = new Source(true, mic)) using (
            var writer = new AudioWriter(output))
        {
            var mix = new Mix();
            Action<byte[]> enqueue = writer.Enqueue;
            long origin = Stopwatch.GetTimestamp();
            while (!stop())
            {
                long now = (long)((Stopwatch.GetTimestamp() - origin) * (double)Mix.Rate / Stopwatch.Frequency);
                playback.Read(mix, now, origin);
                input.Read(mix, now, origin);
                status(playback.Warning == null ? input.Warning
                       : input.Warning == null  ? playback.Warning
                                                : Ui.Text.NoAudio);
                mix.Flush(enqueue, now - Mix.Rate / 12);
                // Poll well within the 200 ms device buffer and the 83 ms mixing delay.
                Thread.Sleep(30);
            }
        }
    }
}
