using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

// FFmpeg writes the packets directly into the private ring directory. Only closed
// segments are announced on stdout, so the recorder keeps metadata, not video bytes.
sealed class ReplayWindow
{
    public const int SegmentSeconds = 2;
    const long MiB = 1024 * 1024;
    readonly string dir;
    readonly Func<long> freeBytes;
    readonly object gate = new object();
    readonly Queue<Part> history = new Queue<Part>();
    readonly List<Part> retired = new List<Part>();
    Part[] exporting;
    int limit;
    long sequence, exportEnd;

    public volatile bool Short;
    public long Sequence
    {
        get {
            return Interlocked.Read(ref sequence);
        }
    }
    public int Count
    {
        get {
            lock (gate) return history.Count;
        }
    }
    public long DiskBytes
    {
        get {
            lock (gate)
            {
                long total = 0;
                foreach (var part in history)
                    total += part.Length;
                return total;
            }
        }
    }

    public ReplayWindow(string directory, int minutes, Func<long> available = null)
    {
        dir = directory;
        var drive = new DriveInfo(Path.GetPathRoot(directory));
        freeBytes = available ?? (() => drive.AvailableFreeSpace);
        Resize(minutes);
    }

    public sealed class Part
    {
        public readonly string PathName;
        public readonly long Length;
        public bool Pinned;
        public Part(string path, long length)
        {
            PathName = path;
            Length = length;
        }

        public void CopyTo(Stream output, byte[] scratch)
        {
            using (var input = new FileStream(PathName, FileMode.Open, FileAccess.Read, FileShare.Read, 4096,
                                              FileOptions.SequentialScan))
            {
                if (input.Length != Length)
                    throw new IOException(Ui.Text.Incomplete);
                int n;
                while ((n = input.Read(scratch, 0, scratch.Length)) != 0)
                    output.Write(scratch, 0, n);
            }
        }
    }

    static void Remove(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    void RemoveOldest()
    {
        var oldest = history.Dequeue();
        if (oldest.Pinned)
            retired.Add(oldest);
        else
            Remove(oldest.PathName);
    }

    public void Resize(int minutes)
    {
        if (minutes < Preferences.MinMinutes || minutes > Preferences.MaxMinutes)
            throw new ArgumentOutOfRangeException("minutes");
        lock (gate)
        {
            limit = minutes * 60 / SegmentSeconds;
            while (history.Count > limit)
                RemoveOldest();
            if (history.Count == limit)
                Short = false;
        }
    }

    public Part[] Acquire(int seconds)
    {
        lock (gate)
        {
            if (exporting != null)
                throw new InvalidOperationException(Ui.Text.Saving);
            var parts = history.ToArray();
            int take = Math.Min(parts.Length, Math.Max(1, seconds / SegmentSeconds));
            exportEnd = sequence;
            exporting = new Part[take];
            Array.Copy(parts, parts.Length - take, exporting, 0, take);
            foreach (var part in exporting)
                part.Pinned = true;
            return exporting;
        }
    }
    public void Release(bool saved)
    {
        Part[] discard;
        lock (gate)
        {
            if (exporting == null)
                return;
            // Keep the tail recorded while the MP4 was being written, including any fallback attempt.
            // Rotation may already have retired some or all of the snapshot.
            if (saved)
                while (history.Count > sequence - exportEnd)
                    retired.Add(history.Dequeue());
            foreach (var part in exporting)
                part.Pinned = false;
            exporting = null;
            discard = retired.ToArray();
            retired.Clear();
        }
        // Deleting a long clip's segments must not block the recorder.
        foreach (var part in discard)
            Remove(part.PathName);
    }

    // Reclaim old segments first, without deleting a save in progress. Stop the
    // encoder before the cache consumes the system drive's last free space.
    public void CheckSpace()
    {
        long free = freeBytes();
        if (free >= 1024 * MiB)
            return;
        lock (gate)
        {
            Short = true;
            while (history.Count > 1 && free < 1024 * MiB && !history.Peek().Pinned)
            {
                RemoveOldest();
                free = freeBytes();
            }
        }
        if (free < 768 * MiB)
            throw new IOException(Ui.Text.DiskFull);
    }

    public string SegmentArgs
    {
        get {
            // On restart, resume just after the last complete segment. A previous
            // encoder may have left the next file incomplete.
            return " -segment_start_number " + (Sequence + 1).ToString(CultureInfo.InvariantCulture) +
                   " -segment_list pipe:1 -segment_list_type csv -segment_list_size 0 p%d.ts";
        }
    }

    public void Read(TextReader manifest, Action onSegment)
    {
        string line;
        while ((line = manifest.ReadLine()) != null)
        {
            string[] fields = line.Split(',');
            long next = Sequence + 1;
            string name = "p" + next.ToString(CultureInfo.InvariantCulture) + ".ts";
            double start, end;
            if (fields.Length != 3 || fields[0] != name ||
                !double.TryParse(fields[1], NumberStyles.Float, CultureInfo.InvariantCulture, out start) ||
                !double.TryParse(fields[2], NumberStyles.Float, CultureInfo.InvariantCulture, out end))
                throw new InvalidDataException(Ui.Text.BadIndex);
            // An interrupted encoder can announce an incomplete final GOP.
            if (!(end - start >= SegmentSeconds - 0.1 && end - start <= SegmentSeconds + 0.1))
                throw new InvalidDataException(Ui.Text.BadDuration);
            var file = new FileInfo(Path.Combine(dir, name));
            long length = file.Length;
            if (length <= 0 || length % 188 != 0 || length > 64 * MiB)
                throw new InvalidDataException(Ui.Text.Incomplete);
            lock (gate)
            {
                if (history.Count >= limit)
                    RemoveOldest();
                history.Enqueue(new Part(file.FullName, length));
                if (history.Count == limit)
                    Short = false;
                Interlocked.Exchange(ref sequence, next);
            }
            onSegment();
            CheckSpace();
        }
    }

    public void DiscardTail()
    {
        Remove(Path.Combine(dir, "p" + (Sequence + 1).ToString(CultureInfo.InvariantCulture) + ".ts"));
    }
}
