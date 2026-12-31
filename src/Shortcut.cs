using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Runtime.InteropServices;

partial class Tray
{
    int saveKeyId = 90, photoKeyId = 92;
    bool photoHot;
    ShortcutForm shortcutEditor;
    bool editing { get { return shortcutEditor != null; } }
    MenuRow editKey, editPhotoKey;
    Keys SaveKeys
    {
        get {
            var keys = (Keys)options.Shortcut;
            return Hotkey.Valid(keys, false) ? keys : (Keys)Preferences.DefaultShortcut;
        }
    }
    Keys PhotoKeys
    {
        get {
            var keys = (Keys)options.PhotoShortcut;
            return Hotkey.Valid(keys, true) ? keys : (Keys)Preferences.DefaultPhotoShortcut;
        }
    }
    bool RegisterKey(int id, Keys keys)
    {
        return RegisterHotKey(Handle, id, Hotkey.Flags(keys), (uint)(keys & Keys.KeyCode));
    }
    void KeyLabels()
    {
        if (save == null)
            return;
        string key = Hotkey.Format(SaveKeys);
        save.ShortcutKeyDisplayString = hot ? key : Ui.Text.ShortcutBusy;
        editKey.Hint = key;
        editKey.AccessibleName = Ui.Text.Shortcut + " " + key;
        string photoKey = Hotkey.Format(PhotoKeys);
        photo.Enabled = options.PhotosEnabled;
        // Let WinForms size both menus for the shortcut, including long combinations.
        string compact = photoKey.Length > 16 ? photoKey.Replace(" + ", "+") : photoKey;
        photo.ShortcutKeyDisplayString = !options.PhotosEnabled ? Ui.Text.Off
                                        : photoHot ? compact : Ui.Text.ShortcutBusy;
        editPhotoKey.ShortcutKeyDisplayString = compact;
        editPhotoKey.ToolTipText = photoKey;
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
                Notify(Ui.Text.ShortcutStatus(Hotkey.Format(PhotoKeys), false), Ui.Text.PhotoSettings, true);
        }
        KeyLabels();
        enablePhotos.Checked = options.PhotosEnabled;
    }

    string Bind(Keys keys, bool isPhoto)
    {
        if (!Hotkey.Valid(keys, isPhoto))
            return isPhoto ? Ui.Text.InvalidPhotoKey : Ui.Text.InvalidShortcut;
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
        shortcutEditor = new ShortcutForm(isPhoto ? PhotoKeys : SaveKeys, isPhoto,
                                          keys => Bind(keys, isPhoto), style);
        try
        {
            using (shortcutEditor)
                shortcutEditor.ShowDialog();
        }
        finally
        {
            shortcutEditor = null;
        }
    }

    sealed class ShortcutForm : Form
    {
        Keys candidate;
        readonly Label preview, help;
        readonly Func<Keys, string> bind;
        readonly Button confirm;
        readonly bool photo;
        readonly string hint;
        readonly CheckBox[] modifiers = new CheckBox[4];
        ComboBox mainKey;
        static readonly Keys[] masks = { Keys.Control, Keys.Alt, Keys.Shift, Hotkey.Win };
        [DllImport("user32.dll")]
        static extern short GetKeyState(int key);
        public ShortcutForm(Keys initial, bool isPhoto, Func<Keys, string> apply, MenuStyle style)
        {
            photo = isPhoto;
            hint = photo ? Ui.Text.PhotoKeyHelp : Ui.Text.ShortcutHelp;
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
            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = photo ? 4 : 3,
                                              Padding = new Padding(style.Px(14)) };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
            preview = new Label { Dock = DockStyle.Fill, AutoEllipsis = true,
                                  TextAlign = ContentAlignment.MiddleCenter,
                                  Font = new Font(Font.FontFamily, Font.SizeInPoints + 3, FontStyle.Bold) };
            help = new Label { Text = hint, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, photo ? 26 : 36));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, photo ? 24 : 29));
            if (photo)
                grid.RowStyles.Add(new RowStyle(SizeType.Percent, 24));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, photo ? 26 : 35));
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
            if (photo)
            {
                var picker = PhotoPicker(dark);
                grid.Controls.Add(picker, 0, 2);
                grid.SetColumnSpan(picker, 3);
            }
            int row = grid.RowCount - 1;
            grid.Controls.Add(restore, 0, row);
            grid.Controls.Add(cancel, 1, row);
            grid.Controls.Add(confirm, 2, row);
            Controls.Add(grid);
            ClientSize = photo ? new Size(Math.Max(style.Px(525), Font.Height * 26), Math.Max(style.Px(230), Font.Height * 12))
                               : new Size(Math.Max(style.Px(350), Font.Height * 16), Math.Max(style.Px(170), Font.Height * 8));
            SetKeys(initial);
        }

        Control PhotoPicker(bool dark)
        {
            var picker = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1 };
            string[] names = { "Ctrl", "Alt", "Shift", "Win" };
            for (int i = 0; i < masks.Length; i++)
            {
                picker.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 15));
                var box = new CheckBox { Text = names[i], AutoSize = true, Anchor = AnchorStyles.Left };
                box.Click += (s, e) => ReadPicker();
                modifiers[i] = box;
                picker.Controls.Add(box, i, 0);
            }
            picker.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            mainKey = new ComboBox();
            mainKey.AccessibleName = Ui.Text.MainKey;
            mainKey.DropDownStyle = ComboBoxStyle.DropDownList;
            mainKey.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            mainKey.FlatStyle = FlatStyle.Flat;
            mainKey.ForeColor = ForeColor;
            mainKey.BackColor = dark ? Color.FromArgb(58, 60, 64) : SystemColors.Window;
            mainKey.DropDownWidth = Math.Max(Font.Height * 12, mainKey.Width);
            mainKey.MaxDropDownItems = 14;
            mainKey.IntegralHeight = true;
            mainKey.Format += (s, e) => e.Value = Hotkey.Label((Keys)e.ListItem);
            mainKey.FormattingEnabled = true;
            foreach (var key in Enum.GetValues(typeof(Keys)).Cast<Keys>().Distinct()
                                    .Where(k => (k & Keys.KeyCode) == k && Hotkey.Valid(k, true)))
                mainKey.Items.Add(key);
            mainKey.SelectionChangeCommitted += (s, e) => ReadPicker();
            picker.Controls.Add(mainKey, 4, 0);
            return picker;
        }

        void ReadPicker()
        {
            if (mainKey.SelectedIndex < 0)
                return;
            Keys keys = (Keys)mainKey.SelectedItem;
            for (int i = 0; i < masks.Length; i++)
                if (modifiers[i].Checked)
                    keys |= masks[i];
            Record(keys);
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
            preview.Text = Hotkey.Format(candidate);
            help.Text = hint;
            if (photo)
            {
                for (int i = 0; i < masks.Length; i++)
                    modifiers[i].Checked = (keys & masks[i]) != 0;
                mainKey.SelectedItem = keys & Keys.KeyCode;
                if ((keys & (Keys.Control | Keys.Alt | Hotkey.Win)) == 0 &&
                    ((keys & Keys.KeyCode) < Keys.F1 || (keys & Keys.KeyCode) > Keys.F24))
                    help.Text = Ui.Text.GlobalKeyWarning;
            }
            confirm.Enabled = true;
        }
        public void Record(Keys keys)
        {
            if (Hotkey.Valid(keys, photo))
                SetKeys(keys);
            else
            {
                help.Text = photo ? Ui.Text.InvalidPhotoKey : Ui.Text.InvalidShortcut;
                confirm.Enabled = false;
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys key)
        {
            if (photo && mainKey != null && mainKey.DroppedDown)
                return base.ProcessCmdKey(ref msg, key);
            Keys k = key & Keys.KeyCode;
            if (Hotkey.IsModifier(k))
                return true;
            if (photo && (GetKeyState((int)Keys.LWin) < 0 || GetKeyState((int)Keys.RWin) < 0))
                key |= Hotkey.Win;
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
            Record(key);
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
