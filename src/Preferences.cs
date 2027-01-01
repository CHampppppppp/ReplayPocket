using System;
using System.IO;
using System.Xml.Serialization;
public sealed class Preferences
{
    public const int DefaultShortcut = (int)(System.Windows.Forms.Keys.Alt | System.Windows.Forms.Keys.F10);
    public const int DefaultPhotoShortcut = (int)System.Windows.Forms.Keys.F9;
    public int Shortcut = DefaultShortcut, PhotoShortcut = DefaultPhotoShortcut;
    public bool PhotosEnabled = true, NativePhotos;
    public const int DefaultMinutes = 5, MinMinutes = 1, MaxMinutes = 30;
    int replayMinutes = DefaultMinutes;
    public int ReplayMinutes
    {
        get {
            return replayMinutes;
        }
        set {
            replayMinutes = value >= MinMinutes && value <= MaxMinutes ? value : DefaultMinutes;
        }
    }

    // Zero uses the native resolution (up to 4K) and caps capture at 60 fps.
    public int ResolutionLimit = 0, FrameRateLimit = 0;
    public const int Standard = 0, High = 1, Ultra = 2;
    int quality = Standard;
    public int Quality
    {
        get { return quality; }
        set { quality = value >= Standard && value <= Ultra ? value : Standard; }
    }
    public bool Playback = true, Microphone = false;
    public string ScreenId = "", InputId = "", OutputId = "", DirectoryPath = "";
    public string Folder
    {
        get {
            return string.IsNullOrEmpty(DirectoryPath) ? Engine.DefaultVideos : DirectoryPath;
        }
    }
    public string Input
    {
        get {
            return Microphone ? (InputId ?? "") : null;
        }
    }
    public string Output
    {
        get {
            return Playback ? (OutputId ?? "") : null;
        }
    }
    public Preferences Copy()
    {
        return (Preferences)MemberwiseClone();
    }
    public static Preferences Load(string root)
    {
        string path = Path.Combine(root, "settings.xml");
        if (File.Exists(path))
        {
            using (var input = File.OpenRead(path)) return (Preferences) new XmlSerializer(typeof(Preferences))
                .Deserialize(input);
        }
        return new Preferences { Playback = !File.Exists(Path.Combine(root, "silent.flag")) };
    }
    public void Save(string root)
    {
        string path = Path.Combine(root, "settings.xml");
        string temp = path + "." + Guid.NewGuid().ToString("N");
        try
        {
            using (var file = File.Create(temp)) new XmlSerializer(typeof(Preferences)).Serialize(file, this);
            if (File.Exists(path))
                File.Replace(temp, path, null);
            else
                File.Move(temp, path);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }
    public static void VerifyFolder(string path)
    {
        Directory.CreateDirectory(path);
        using (File.Create(Path.Combine(path, ".replay-write-" + Guid.NewGuid().ToString("N")), 4096,
                           FileOptions.DeleteOnClose))
        {
        }
    }
}
