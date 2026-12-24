using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;

// Runs from the installer's temporary directory, never from the tray process.
static class Deploy
{
    const string App = "ReplayPocket.exe";
    const string Encoder = @"bin\ffmpeg.exe";
    static readonly string[] Files = { @"bin\COPYING.GPLv3", @"bin\FFmpeg.txt", "LICENSE", "README.md",
                                       "README.en.md", @"docs\banner.webp", @"docs\features-zh.webp",
                                       @"docs\features-en.webp", "Uninstall.exe", Encoder, App };

    static byte[] Digest(string file)
    {
        using (var sha = SHA256.Create()) using (var input = File.OpenRead(file)) return sha.ComputeHash(input);
    }

    static bool Same(string src, string dest)
    {
        var file = new FileInfo(dest);
        if (!file.Exists || file.Length != new FileInfo(src).Length)
            return false;
        return Convert.ToBase64String(Digest(src)) == Convert.ToBase64String(Digest(dest));
    }

    static bool Active(string app)
    {
        foreach (var p in Process.GetProcessesByName("ReplayPocket"))
        {
            using (p)
            {
                try
                {
                    if (string.Equals(app, p.MainModule.FileName, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                catch (InvalidOperationException)
                {
                }
                catch (System.ComponentModel.Win32Exception)
                {
                }
            }
        }
        return false;
    }

    // Preserve the old installation if a locked file, lack of disk space or another
    // I/O failure prevents an upgrade. Never rename or delete the user's data folder.
    internal static int Apply(string source, string target, bool remove)
    {
        string app = Path.Combine(target, App);
        if (remove)
            return Active(app) ? 2 : 0;
        var changed = new List<string>();
        foreach (string name in Files)
        {
            string src = Path.Combine(source, name);
            if (!File.Exists(src))
                throw new FileNotFoundException(name);
            if (!Same(src, Path.Combine(target, name)))
                changed.Add(name);
        }
        if (changed.Count == 0)
            return 0;
        if ((changed.Contains(App) || changed.Contains(Encoder)) && Active(app))
            return 2;

        Directory.CreateDirectory(Path.Combine(target, "bin"));
        Directory.CreateDirectory(Path.Combine(target, "docs"));
        string stage = Path.Combine(target, ".setup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(stage, "bin"));
        Directory.CreateDirectory(Path.Combine(stage, "docs"));
        var installed = new Stack<string>();
        bool keep = false;
        try
        {
            foreach (string name in changed)
                File.Copy(Path.Combine(source, name), Path.Combine(stage, name));
            foreach (string name in changed)
            {
                string next = Path.Combine(stage, name), dest = Path.Combine(target, name);
                if (File.Exists(dest))
                    File.Replace(next, dest, next + ".old");
                else
                    File.Move(next, dest);
                installed.Push(name);
            }
        }
        catch
        {
            while (installed.Count > 0)
            {
                string name = installed.Pop();
                string old = Path.Combine(stage, name) + ".old", dest = Path.Combine(target, name);
                try
                {
                    if (File.Exists(old))
                        File.Replace(old, dest, null);
                    else
                        File.Delete(dest);
                }
                catch
                {
                    keep = true;
                }
            }
            throw;
        }
        finally
        {
            if (!keep)
                try
                {
                    Directory.Delete(stage, true);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
        }
        return 0;
    }

    static int Main(string[] args)
    {
        try
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (args.Length != 2 || (args[0] != "install" && args[0] != "remove") ||
                !string.Equals(Path.Combine(root, @"ReplayPocket\app"), args[1], StringComparison.OrdinalIgnoreCase))
                return 1;
            return Apply(AppDomain.CurrentDomain.BaseDirectory, args[1], args[0] == "remove");
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
            return 1;
        }
    }
}
