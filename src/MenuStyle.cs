using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

enum Symbol
{
    None,
    Status,
    Save,
    Camera,
    PhotoSettings,
    Folder,
    Screen,
    Audio,
    Duration,
    Drive,
    Startup,
    Power,
    Toggle,
    Detail
}
enum Indicator
{
    Active,
    Saved,
    Waiting,
    Error,
    Locked
}

// The framework dismisses the whole menu chain in OnItemClicked, before the
// individual row's Click handler runs. Keep normal dismissal for commands,
// outside clicks and Escape. Settings still receive the native Click event.
sealed class TrayMenu : ContextMenuStrip
{
    protected override void OnItemClicked(ToolStripItemClickedEventArgs e)
    {
        if (!MenuRow.StaysOpen(e.ClickedItem))
            base.OnItemClicked(e);
    }
}

sealed class TraySubmenu : ToolStripDropDownMenu
{
    protected override void OnItemClicked(ToolStripItemClickedEventArgs e)
    {
        if (!MenuRow.StaysOpen(e.ClickedItem))
            base.OnItemClicked(e);
    }
}

// Keep WinForms' existing keyboard handling, accessibility tree, and submenu positioning.
class MenuRow : ToolStripMenuItem
{
    readonly MenuStyle style;
    public Symbol Symbol;
    public bool KeepOpen;
    public static bool StaysOpen(ToolStripItem item)
    {
        var row = item as MenuRow;
        return row != null && row.KeepOpen;
    }

    string hint;
    public string Hint
    {
        get { return hint; }
        set
        {
            if (hint == value)
                return;
            hint = value;
            Invalidate();
        }
    }
    public MenuRow(MenuStyle style, string title, Symbol symbol) : base(title)
    {
        this.style = style;
        Symbol = symbol;
        Padding = new Padding(0, style.Px(5), 0, style.Px(5));
    }

    protected override ToolStripDropDown CreateDefaultDropDown()
    {
        var popup = new TraySubmenu();
        if (style != null)
            style.Configure(popup);
        return popup;
    }

    public override Size GetPreferredSize(Size bounds)
    {
        var size = base.GetPreferredSize(bounds);
        if (Owner != null && style != null)
            size.Width = Math.Min(style.Px(440) - 1, Math.Max(Owner.MinimumSize.Width - 1, size.Width));
        return size;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (style == null || SystemInformation.HighContrast)
        {
            base.OnPaint(e);
            if (style != null && Symbol == Symbol.Status)
                style.DrawStatus(e.Graphics, Height);
        }
        else
            style.DrawRow(e.Graphics, this);
    }
}

sealed class DurationSlider : MenuRow
{
    readonly MenuStyle style;
    int minutes;
    bool dragging;

    public DurationSlider(MenuStyle style) : base(style, Ui.Text.Length, Symbol.Duration)
    {
        this.style = style;
        Padding = new Padding(0, style.Px(23), 0, style.Px(23));
        KeepOpen = true;
        AccessibleRole = AccessibleRole.Slider;
        AccessibleDescription = Ui.Text.SliderHelp;
    }

    public int Minutes
    {
        get {
            return minutes;
        }
        set {
            minutes = Math.Max(Preferences.MinMinutes, Math.Min(Preferences.MaxMinutes, value));
            AccessibleName = Ui.Text.Length + " " + Ui.Text.Minutes(minutes);
            Invalidate();
        }
    }

    void Preview(int x)
    {
        int pad = style.Px(20);
        double fraction = (double)(x - pad) / Math.Max(1, Width - pad * 2);
        Minutes =
            Preferences.MinMinutes + (int)Math.Round(fraction * (Preferences.MaxMinutes - Preferences.MinMinutes));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        dragging = e.Button == MouseButtons.Left;
        if (dragging)
            Preview(e.X);
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (dragging && e.Button == MouseButtons.Left)
            Preview(e.X);
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (dragging)
            Preview(e.X);
        dragging = false;
        base.OnMouseUp(e);
    }

    protected override bool ProcessDialogKey(Keys key)
    {
        if (Selected)
        {
            switch (key)
            {
            case Keys.Left:
                Minutes--;
                return true;
            case Keys.Right:
                Minutes++;
                return true;
            case Keys.Home:
                Minutes = Preferences.MinMinutes;
                return true;
            case Keys.End:
                Minutes = Preferences.MaxMinutes;
                return true;
            }
        }
        return base.ProcessDialogKey(key);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        style.DrawSlider(e.Graphics, this);
    }
}

sealed class MenuStyle : ToolStripRenderer, IDisposable
{
    const float MenuScale = .8f;
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int length);
    readonly float scale;
    Font body, secondary;
    Color paper, ink, quiet, line, edge, hover, active, pending, fault, off;
    public bool Dark { get; private set; }
    public Indicator State;
    public MenuStyle()
    {
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f * MenuScale;
        SetPalette(SystemDark());
    }

    public static bool SystemDark()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(
                       @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) return key != null &&
                Convert.ToInt32(key.GetValue("SystemUsesLightTheme", key.GetValue("AppsUseLightTheme", 1))) == 0;
        }
        catch
        {
            return false;
        }
    }

    public int Px(int value)
    {
        return (int)Math.Round(value * scale);
    }

    public void DrawStatus(Graphics g, int height)
    {
        int diameter = Px(10);
        using (var brush = new SolidBrush(Signal(State)))
            g.FillEllipse(brush, Px(23) - diameter / 2f, (height - diameter) / 2f, diameter, diameter);
    }

    static Color Rgb(int rgb)
    {
        return Color.FromArgb(255, Color.FromArgb(rgb));
    }

    public void SetPalette(bool dark)
    {
        Dark = dark;
        paper = Rgb(dark ? 0x242527 : 0xFCFCFD);
        ink = Rgb(dark ? 0xF4F5F6 : 0x202226);
        quiet = Rgb(dark ? 0xB9BEC6 : 0x606670);
        line = Rgb(dark ? 0x3E4044 : 0xE5E7EA);
        edge = Rgb(dark ? 0x484A4F : 0xD5D8DC);
        hover = Rgb(dark ? 0x383A3E : 0xECEFF2);
        active = Rgb(dark ? 0x56DAB0 : 0x087D60);
        pending = Rgb(dark ? 0xF9C466 : 0xA55D00);
        fault = Rgb(dark ? 0xFF8989 : 0xCE3541);
        off = Rgb(dark ? 0xABB0B8 : 0x646B75);
    }

    public Color Signal(Indicator state)
    {
        if (state == Indicator.Saved)
            return Rgb(Dark ? 0x72C5FF : 0x126AC8);
        return state == Indicator.Active    ? active
               : state == Indicator.Waiting ? pending
               : state == Indicator.Error   ? fault
                                            : off;
    }

    public void WindowChrome(Control popup)
    {
        if (!popup.IsHandleCreated || SystemInformation.HighContrast)
            return;
        int dark = Dark ? 1 : 0, corners = 2;
        // Unsupported DWM attributes on older Windows versions leave the native frame in place.
        DwmSetWindowAttribute(popup.Handle, 20, ref dark, 4);
        DwmSetWindowAttribute(popup.Handle, 33, ref corners, 4);
    }

    public void Configure(ToolStripDropDown popup)
    {
        if (body == null)
        {
            using (var system = SystemFonts.MenuFont)
            {
                float points = Math.Max(11.25f * MenuScale, system.SizeInPoints);
                body = new Font(system.FontFamily, points);
                secondary = new Font(system.FontFamily, points - .75f);
            }
        }
        popup.Font = body;
        bool root = popup is ContextMenuStrip;
        int minimum = Ui.Text.Chinese ? (root ? 268 : 222) : (root ? 310 : 300);
        popup.MinimumSize = new Size(Px(minimum), 0);
        popup.MaximumSize = new Size(Px(440), 0);
        popup.Renderer = this;
        popup.ItemAdded += (s, e) =>
        {
            int count = popup.Items.Count;
            if (count > 1)
            {
                var prev = popup.Items[count - 2];
                prev.Margin = prev is ToolStripSeparator ? new Padding(0, Px(2), 0, Px(2))
                                                         : new Padding(0, prev.Margin.Top, 0, 0);
            }
            e.Item.Margin = new Padding(0, count == 1 ? Px(4) : 0, 0, Px(4));
        };
        popup.HandleCreated += (s, e) => WindowChrome(popup);
        popup.Opening += (s, e) =>
        {
            if (SystemInformation.HighContrast)
                popup.RenderMode = ToolStripRenderMode.System;
            else
                popup.Renderer = this;
            WindowChrome(popup);
        };
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        e.Graphics.Clear(paper);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using (var pen = new Pen(edge))
            e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        int middle = e.Item.Height / 2;
        using (var pen = new Pen(line)) e.Graphics.DrawLine(pen, Px(10), middle, e.Item.Width - Px(10), middle);
    }

    internal static GraphicsPath RoundBox(RectangleF r, float radius)
    {
        float d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.Left, r.Top, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    void Label(Graphics g, string text, Rectangle bounds, Font font, Color color, bool right = false)
    {
        if (bounds.Width <= 0)
            return;
        using (var brush = new SolidBrush(color)) using (var format = StringFormat.GenericTypographic)
        {
            format.FormatFlags = StringFormatFlags.NoWrap;
            format.Trimming = StringTrimming.EllipsisCharacter;
            format.LineAlignment = StringAlignment.Center;
            format.Alignment = right ? StringAlignment.Far : StringAlignment.Near;
            g.DrawString(text, font, brush, bounds, format);
        }
    }
    public void DrawRow(Graphics g, MenuRow item)
    {
        var before = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        int width = item.Width, height = item.Height;
        bool selected = item.Enabled && (item.Selected || item.Pressed);
        if (selected)
        {
            using (var fill = new SolidBrush(hover)) using (
                var path = RoundBox(new RectangleF(Px(5), 1, width - Px(10), height - 2), Px(5)))
                g.FillPath(fill, path);
        }

        var symbol = item.Symbol;
        bool root = item.Owner is ContextMenuStrip;
        bool toggle = symbol == Symbol.Startup || symbol == Symbol.Toggle;
        bool detail = symbol == Symbol.Detail || !item.Enabled;
        var parent = item.OwnerItem as MenuRow;
        bool plain = parent != null && (parent.Symbol == Symbol.Drive || parent.Symbol == Symbol.Status ||
                                        parent.Symbol == Symbol.Duration);
        int left = Px(root ? 43 : plain || toggle || item.HasDropDownItems ? 16 : 35);
        int right = width - Px(16);
        Color textColor = detail ? quiet : ink;
        string label = item.Text.Replace("&&", "&"), hint = item.Hint ?? item.ShortcutKeyDisplayString;

        if (item.HasDropDownItems)
        {
            using (var p = LinePen(quiet, 1.6f * scale)) g.DrawLines(
                p, new[] { new PointF(right - Px(6), height / 2f - Px(4)), new PointF(right - Px(2), height / 2f),
                           new PointF(right - Px(6), height / 2f + Px(4)) });
            right -= Px(19);
        }
        if (toggle)
        {
            DrawSwitch(g, right, height / 2f, item.Checked);
            right -= Px(42);
        }
        if (!string.IsNullOrEmpty(hint))
        {
            int hintWidth = (int)Math.Ceiling(g.MeasureString(hint, secondary).Width);
            Label(g, hint, new Rectangle(right - hintWidth, 0, hintWidth, height), secondary, quiet, true);
            right -= hintWidth + Px(10);
        }
        if (!string.IsNullOrEmpty(label))
            Label(g, label, new Rectangle(left, 0, right - left, height), detail ? secondary : body, textColor);
        if (symbol == Symbol.Status)
            DrawStatus(g, height);
        else if (root || item.Checked && !toggle)
        {
            g.TranslateTransform(Px(root ? 14 : 10), height / 2f - Px(9));
            g.ScaleTransform(scale, scale);
            DrawSymbol(g, symbol, root ? quiet : active);
        }
        g.Restore(before);
    }

    public void DrawSlider(Graphics g, DurationSlider slider)
    {
        var before = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        bool contrast = SystemInformation.HighContrast;
        var text = contrast ? SystemColors.MenuText : ink;
        var muted = contrast ? SystemColors.MenuText : quiet;
        var accent = contrast ? SystemColors.Highlight : active;
        int pad = Px(20), width = slider.Width, y = slider.Height - Px(21);
        int steps = Preferences.MaxMinutes - Preferences.MinMinutes;
        float spacing = (width - 2 * pad) / (float)steps;
        float x = pad + (slider.Minutes - Preferences.MinMinutes) * spacing;
        string caption = Ui.Text.Minutes(slider.Minutes);
        using (var brush = new SolidBrush(text)) using (var format = StringFormat.GenericTypographic)
        {
            format.Alignment = format.LineAlignment = StringAlignment.Center;
            g.DrawString(caption, body, brush, new Rectangle(0, 0, width, y - Px(5)), format);
        }
        Label(g, Preferences.MinMinutes.ToString(), new Rectangle(Px(16), 0, Px(44), y - Px(5)), secondary, muted);
        Label(g, Preferences.MaxMinutes.ToString(), new Rectangle(width - Px(60), 0, Px(44), y - Px(5)), secondary,
              muted, true);
        using (var rail = LinePen(contrast ? SystemColors.GrayText : edge, 3 * scale)) using (
            var fill = LinePen(
                accent, 3 * scale)) using (var dot = new SolidBrush(muted)) using (var thumb = new SolidBrush(accent))
        {
            g.DrawLine(rail, pad, y, width - pad, y);
            g.DrawLine(fill, pad, y, x, y);
            for (int i = 0; i <= steps; i++)
                g.FillEllipse(dot, pad + i * spacing - scale, y + 6 * scale, 2 * scale, 2 * scale);
            int r = Px(slider.Selected ? 7 : 6);
            g.FillEllipse(thumb, x - r, y - r, 2 * r, 2 * r);
        }
        g.Restore(before);
    }

    void DrawSwitch(Graphics g, int right, float center, bool enabled)
    {
        float w = 28 * scale, h = 16 * scale;
        var rect = new RectangleF(right - w, center - h / 2, w, h);
        using (var path = RoundBox(rect, h / 2)) using (var track = new SolidBrush(enabled ? active : off)) using (
            var thumb = new SolidBrush(enabled ? paper : quiet)) using (var outline = new Pen(off, 1.2f * scale))
        {
            if (enabled)
                g.FillPath(track, path);
            else
                g.DrawPath(outline, path);
            g.FillEllipse(thumb, rect.Left + (enabled ? 15 : 3) * scale, rect.Top + 3 * scale, 10 * scale, 10 * scale);
        }
    }

    static Pen LinePen(Color color, float weight)
    {
        return new Pen(color, weight) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
    }

    static void DrawSymbol(Graphics g, Symbol symbol, Color color)
    {
        using (var pen = LinePen(color, 1.6f))
        {
            switch (symbol)
            {
            case Symbol.Save:
                g.DrawLine(pen, 9, 2, 9, 11);
                g.DrawLines(pen, new[] { new Point(5, 7), new Point(9, 11), new Point(13, 7) });
                g.DrawLines(pen, new[] { new Point(2, 11), new Point(2, 15), new Point(16, 15), new Point(16, 11) });
                break;
            case Symbol.Camera:
                g.DrawPolygon(pen, new[] { new Point(2, 5), new Point(6, 5), new Point(7, 3), new Point(11, 3),
                                           new Point(12, 5), new Point(16, 5), new Point(16, 15), new Point(2, 15) });
                g.DrawEllipse(pen, 6, 7, 6, 6);
                break;
            case Symbol.PhotoSettings:
                using (var box = RoundBox(new RectangleF(2, 3, 14, 12), 1.6f)) g.DrawPath(pen, box);
                g.DrawEllipse(pen, 5, 6, 2, 2);
                g.DrawLines(pen, new[] { new Point(2, 13), new Point(6, 10), new Point(8, 12),
                                         new Point(12, 8), new Point(16, 12) });
                break;
            case Symbol.Folder:
                g.DrawPolygon(pen, new[] { new Point(2, 4), new Point(7, 4), new Point(9, 6), new Point(16, 6),
                                           new Point(16, 15), new Point(2, 15) });
                g.DrawLine(pen, 2, 8, 16, 8);
                break;
            case Symbol.Screen:
                using (var box = RoundBox(new RectangleF(2, 3, 14, 10), 1.6f)) g.DrawPath(pen, box);
                g.DrawLine(pen, 9, 13, 9, 16);
                g.DrawLine(pen, 6, 16, 12, 16);
                break;
            case Symbol.Audio:
                g.DrawLine(pen, 2, 7, 2, 11);
                g.DrawLine(pen, 5.5f, 4, 5.5f, 14);
                g.DrawLine(pen, 9, 2, 9, 16);
                g.DrawLine(pen, 12.5f, 5, 12.5f, 13);
                g.DrawLine(pen, 16, 7, 16, 11);
                break;
            case Symbol.Drive:
                using (var box = RoundBox(new RectangleF(2, 9, 14, 6), 1.6f)) g.DrawPath(pen, box);
                g.DrawLines(pen, new[] { new Point(2, 10), new Point(5, 4), new Point(13, 4), new Point(16, 10) });
                g.DrawLine(pen, 12, 12, 13, 12);
                break;
            case Symbol.Startup:
                g.DrawPolygon(pen, new[] { new Point(10, 2), new Point(3, 10), new Point(8, 10), new Point(8, 16),
                                           new Point(15, 8), new Point(10, 8) });
                break;
            case Symbol.Power:
                g.DrawLine(pen, 9, 2, 9, 9);
                g.DrawArc(pen, 2.5f, 3, 13, 13, -57, 294);
                break;
            default:
                pen.Width = 1.9f;
                g.DrawLines(pen, new[] { new Point(4, 9), new Point(8, 13), new Point(15, 5) });
                break;
            }
        }
    }

    public void Dispose()
    {
        if (secondary != null)
            secondary.Dispose();
        if (body != null)
            body.Dispose();
    }
}
