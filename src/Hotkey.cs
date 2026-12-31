using System;
using System.Windows.Forms;

static class Hotkey
{
    // WinForms has no modifier bit for Win. Keep the existing integer settings format.
    public const Keys Win = (Keys)0x80000;
    public const Keys Modifiers = Keys.Control | Keys.Alt | Keys.Shift | Win;

    public static bool IsModifier(Keys key)
    {
        return key == Keys.ControlKey || key == Keys.Menu || key == Keys.ShiftKey ||
               key == Keys.LWin || key == Keys.RWin || (key >= Keys.LShiftKey && key <= Keys.RMenu);
    }

    public static bool Valid(Keys keys, bool photo)
    {
        Keys k = keys & Keys.KeyCode;
        if ((keys & ~(Keys.KeyCode | Modifiers)) != 0 || keys == (Keys.Alt | Keys.F4))
            return false;
        if (photo)
        {
            // Exclude mouse buttons, modifier-only bindings and the debugger's F12.
            return (k == Keys.Cancel || k >= Keys.Back) && (int)k < 255 && !IsModifier(k) &&
                   k != Keys.F12 && k != Keys.Packet && k != Keys.ProcessKey && Enum.IsDefined(typeof(Keys), k);
        }
        if ((keys & Win) != 0)
            return false;
        if (k >= Keys.F1 && k <= Keys.F11)
            return true;
        return ((k >= Keys.A && k <= Keys.Z) || (k >= Keys.D0 && k <= Keys.D9) ||
                (k >= Keys.NumPad0 && k <= Keys.NumPad9) || k == Keys.PrintScreen || k == Keys.Insert ||
                k == Keys.Home || k == Keys.End || k == Keys.Space) &&
               (keys & (Keys.Control | Keys.Alt)) != 0;
    }

    public static uint Flags(Keys keys)
    {
        uint flags = 0x4000; // MOD_NOREPEAT
        if ((keys & Keys.Alt) != 0) flags |= 1;
        if ((keys & Keys.Control) != 0) flags |= 2;
        if ((keys & Keys.Shift) != 0) flags |= 4;
        if ((keys & Win) != 0) flags |= 8;
        return flags;
    }

    public static string Label(Keys key)
    {
        if (key >= Keys.D0 && key <= Keys.D9)
            return ((int)key - (int)Keys.D0).ToString();
        if (key >= Keys.NumPad0 && key <= Keys.NumPad9)
            return "Num " + ((int)key - (int)Keys.NumPad0);
        switch (key)
        {
        case Keys.Back: return "Backspace";
        case Keys.Enter: return "Enter";
        case Keys.Escape: return "Esc";
        case Keys.PrintScreen: return "PrtSc";
        case Keys.PageUp: return "PgUp";
        case Keys.PageDown: return "PgDn";
        case Keys.CapsLock: return "Caps Lock";
        case Keys.Oemcomma: return ",";
        case Keys.OemPeriod: return ".";
        case Keys.OemMinus: return "-";
        case Keys.Oemplus: return "=";
        case Keys.OemSemicolon: return ";";
        case Keys.OemQuestion: return "/";
        case Keys.Oemtilde: return "\u0060";
        case Keys.OemOpenBrackets: return "[";
        case Keys.OemCloseBrackets: return "]";
        case Keys.OemPipe: return "\\";
        case Keys.OemQuotes: return "'";
        case Keys.Add: return "Num +";
        case Keys.Subtract: return "Num -";
        case Keys.Divide: return "Num /";
        case Keys.Multiply: return "Num *";
        case Keys.Decimal: return "Num .";
        default: return key.ToString();
        }
    }

    public static string Format(Keys keys)
    {
        return ((keys & Keys.Control) != 0 ? "Ctrl + " : "") + ((keys & Keys.Alt) != 0 ? "Alt + " : "") +
               ((keys & Keys.Shift) != 0 ? "Shift + " : "") + ((keys & Win) != 0 ? "Win + " : "") +
               Label(keys & Keys.KeyCode);
    }
}
