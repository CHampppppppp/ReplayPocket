using System;
using System.Drawing;
using System.Windows.Forms;

partial class Tray
{
    int saveKeyId = 90, photoKeyId = 92;
    bool editing, photoHot;
    MenuRow editKey, editPhotoKey;
    static bool ValidKey(Keys keys)
    {
        var k = keys & Keys.KeyCode;
        if ((keys & ~(Keys.KeyCode | Keys.Control | Keys.Alt | Keys.Shift)) != 0)
            return false;
        if (k >= Keys.F1 && k <= Keys.F11 && keys != (Keys.Alt | Keys.F4))
            return true;
        return ((k >= Keys.A && k <= Keys.Z) || (k >= Keys.D0 && k <= Keys.D9) ||
                (k >= Keys.NumPad0 && k <= Keys.NumPad9) || k == Keys.PrintScreen || k == Keys.Insert ||
                k == Keys.Home || k == Keys.End || k == Keys.Space) &&
               (keys & (Keys.Control | Keys.Alt)) != 0;
    }
    Keys SaveKeys
    {
        get {
            var keys = (Keys)options.Shortcut;
            return ValidKey(keys) ? keys : (Keys)Preferences.DefaultShortcut;
        }
    }
    Keys PhotoKeys
    {
        get {
            var keys = (Keys)options.PhotoShortcut;
            return ValidKey(keys) ? keys : (Keys)Preferences.DefaultPhotoShortcut;
        }
    }
    static string FormatKeys(Keys keys)
    {
        Keys key = keys & Keys.KeyCode;
        string label = key >= Keys.D0 && key <= Keys.D9 ? ((int)key - (int)Keys.D0).ToString() : key.ToString();
        return ((keys & Keys.Control) != 0 ? "Ctrl + " : "") + ((keys & Keys.Alt) != 0 ? "Alt + " : "") +
               ((keys & Keys.Shift) != 0 ? "Shift + " : "") + label;
    }
    bool RegisterKey(int id, Keys keys)
    {
        uint flags = 0x4000; // MOD_NOREPEAT
        if ((keys & Keys.Alt) != 0)
            flags |= 1;
        if ((keys & Keys.Control) != 0)
            flags |= 2;
        if ((keys & Keys.Shift) != 0)
            flags |= 4;
        return RegisterHotKey(Handle, id, flags, (uint)(keys & Keys.KeyCode));
    }
    void KeyLabels()
    {
        if (save == null)
            return;
        string key = FormatKeys(SaveKeys);
        save.ShortcutKeyDisplayString = hot ? key : Ui.Text.ShortcutBusy;
        editKey.Hint = key;
        editKey.AccessibleName = Ui.Text.Shortcut + " " + key;
        string photoKey = FormatKeys(PhotoKeys);
        photo.Enabled = options.PhotosEnabled;
        photo.ShortcutKeyDisplayString = !options.PhotosEnabled ? Ui.Text.Off
                                        : photoHot ? photoKey : Ui.Text.ShortcutBusy;
        editPhotoKey.Hint = photoKey;
        editPhotoKey.AccessibleName = Ui.Text.PhotoShortcut + " " + photoKey;
    }
    bool TryRegisterPhotoKey()
    {
        return options.PhotosEnabled && PhotoKeys != SaveKeys && RegisterKey(photoKeyId, PhotoKeys);
    }

    void TogglePhotos()
    {
        Change(p => p.PhotosEnabled = !p.PhotosEnabled, false);
        if (!options.PhotosEnabled)
        {
            if (photoHot)
                UnregisterHotKey(Handle, photoKeyId);
            photoHot = false;
        }
        else
        {
            photoHot = TryRegisterPhotoKey();
            if (!photoHot)
                Notify(Ui.Text.ShortcutStatus(FormatKeys(PhotoKeys), false), Ui.Text.PhotoSettings, true);
        }
        KeyLabels();
        enablePhotos.Checked = options.PhotosEnabled;
    }

    string Bind(Keys keys, bool isPhoto)
    {
        if (!ValidKey(keys))
            return Ui.Text.InvalidShortcut;
        bool registered = isPhoto ? photoHot : hot;
        if (registered && keys == (isPhoto ? PhotoKeys : SaveKeys))
            return null;
        if ((isPhoto || options.PhotosEnabled) && keys == (isPhoto ? SaveKeys : PhotoKeys))
            return Ui.Text.Conflict;
        // Register the replacement first. Neither a conflict nor a failed settings write
        // should leave the current recording without its original shortcut.
        int previous = isPhoto ? photoKeyId : saveKeyId;
        int next = previous ^ 1; // Alternate between 90/91 for replays and 92/93 for screenshots.
        bool register = !isPhoto || options.PhotosEnabled;
        if (register && !RegisterKey(next, keys))
            return Ui.Text.Conflict;
        try
        {
            Change(p =>
            {
                if (isPhoto)
                    p.PhotoShortcut = (int)keys;
                else
                    p.Shortcut = (int)keys;
            }, false);
        }
        catch (Exception ex)
        {
            if (register)
                UnregisterHotKey(Handle, next);
            Engine.Log(ex.Message);
            return Ui.Text.ShortcutFailed;
        }
        if (registered)
            UnregisterHotKey(Handle, previous);
        if (isPhoto)
        {
            photoKeyId = next;
            photoHot = register;
        }
        else
        {
            saveKeyId = next;
            hot = true;
        }
        KeyLabels();
        return null;
    }
    void EditShortcut(bool isPhoto)
    {
        editing = true;
        try
        {
            using (var editor = new ShortcutForm(isPhoto ? PhotoKeys : SaveKeys, isPhoto,
                                                  keys => Bind(keys, isPhoto), style))
                editor.ShowDialog();
        }
        finally
        {
            editing = false;
        }
    }

    sealed class ShortcutForm : Form
    {
        Keys candidate;
        readonly Label preview, help;
        readonly Func<Keys, string> bind;
        readonly Button confirm;
        readonly string hint = Ui.Text.ShortcutHelp;
        public ShortcutForm(Keys initial, bool isPhoto, Func<Keys, string> apply, MenuStyle style)
        {
            candidate = initial;
            bind = apply;
            Text = isPhoto ? Ui.Text.PhotoShortcut : Ui.Text.Shortcut;
            HandleCreated += (s, e) => style.WindowChrome(this);
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = SystemFonts.MenuFont;
            bool dark = style.Dark && !SystemInformation.HighContrast;
            BackColor = dark ? Color.FromArgb(36, 37, 39) : SystemColors.Window;
            ForeColor = dark ? Color.WhiteSmoke : SystemColors.WindowText;
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 3,
                                              Padding = new Padding(style.Px(14)) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
            preview = new Label { Text = FormatKeys(initial), Dock = DockStyle.Fill,
                                  TextAlign = ContentAlignment.MiddleCenter,
                                  Font = new Font(Font.FontFamily, Font.SizeInPoints + 3, FontStyle.Bold) };
            help = new Label { Text = hint, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 36));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 29));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 35));
            grid.Controls.Add(preview, 0, 0);
            grid.SetColumnSpan(preview, 3);
            grid.Controls.Add(help, 0, 1);
            grid.SetColumnSpan(help, 3);
            var restore = ActionButton(Ui.Text.Restore, dark);
            var cancel = ActionButton(Ui.Text.Cancel, dark);
            confirm = ActionButton(Ui.Text.Save, dark);
            restore.Click += (s, e) => SetKeys((Keys)(isPhoto ? Preferences.DefaultPhotoShortcut
                                                               : Preferences.DefaultShortcut));
            cancel.Click += (s, e) => Close();
            confirm.Click += (s, e) =>
            {
                string problem = bind(candidate);
                if (problem == null)
                    Close();
                else
                    help.Text = problem;
            };
            grid.Controls.Add(restore, 0, 2);
            grid.Controls.Add(cancel, 1, 2);
            grid.Controls.Add(confirm, 2, 2);
            Controls.Add(grid);
            ClientSize = new Size(Math.Max(style.Px(350), Font.Height * 16), Math.Max(style.Px(170), Font.Height * 8));
        }
        static Button ActionButton(string title, bool dark)
        {
            var btn = new Button { Text = title, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat };
            btn.FlatAppearance.BorderColor = dark ? Color.DimGray : SystemColors.ControlLight;
            return btn;
        }
        void SetKeys(Keys keys)
        {
            candidate = keys;
            preview.Text = FormatKeys(candidate);
            help.Text = hint;
            confirm.Enabled = true;
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            Keys k = key & Keys.KeyCode;
            if (key == Keys.Escape)
            {
                Close();
                return true;
            }
            if (key == Keys.Enter)
            {
                confirm.PerformClick();
                return true;
            }
            if (key == Keys.Tab || key == (Keys.Shift | Keys.Tab) || key == (Keys.Alt | Keys.F4) || key == Keys.Space)
                return base.ProcessCmdKey(ref msg, key);
            if (k == Keys.ControlKey || k == Keys.Menu || k == Keys.ShiftKey)
                return true;
            if (ValidKey(key))
                SetKeys(key);
            else
            {
                help.Text = Ui.Text.InvalidShortcut;
                confirm.Enabled = false;
            }
            return true;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && preview != null && !preview.IsDisposed)
                preview.Font.Dispose();
            base.Dispose(disposing);
        }
    }
}
