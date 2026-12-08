using System.Globalization;
using System.Text;

namespace DesktopPet.Core.Settings;

/// <summary>Modifier flags; values equal the Win32 MOD_ALT, MOD_CONTROL and MOD_SHIFT constants.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Ctrl = 2,
    Shift = 4,
}

/// <summary>
/// A validated global hotkey combo (D-01): at least two of Ctrl/Alt/Shift, no Win key, key in A-Z, 0-9, F1-F11.
/// Note: on AltGr keyboard layouts Ctrl+Alt combos may fire while typing; this is documented only.
/// </summary>
public readonly record struct HotkeyCombo(HotkeyModifiers Modifiers, int VirtualKey)
{
    private const int MaxTextLength = 40;

    public static HotkeyCombo Default { get; } =
        new(HotkeyModifiers.Alt | HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, 0x50);

    public static bool TryParse(string? text, out HotkeyCombo combo)
    {
        combo = default;
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxTextLength) return false;
        var mods = HotkeyModifiers.None;
        string? key = null;
        foreach (var raw in text.Split('+'))
        {
            var t = raw.Trim();
            if (t.Length == 0) return false;
            HotkeyModifiers m;
            if (t.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || t.Equals("Control", StringComparison.OrdinalIgnoreCase)) m = HotkeyModifiers.Ctrl;
            else if (t.Equals("Alt", StringComparison.OrdinalIgnoreCase)) m = HotkeyModifiers.Alt;
            else if (t.Equals("Shift", StringComparison.OrdinalIgnoreCase)) m = HotkeyModifiers.Shift;
            else
            {
                if (key is not null) return false;
                key = t;
                continue;
            }
            if ((mods & m) != 0) return false;
            mods |= m;
        }
        return TryCreate(mods, key, out combo, out _);
    }

    public static bool TryCreate(HotkeyModifiers mods, string? keyName, out HotkeyCombo combo, out string? reason)
    {
        combo = default;
        reason = null;
        var all = HotkeyModifiers.Alt | HotkeyModifiers.Ctrl | HotkeyModifiers.Shift;
        var count = 0;
        foreach (var f in new[] { HotkeyModifiers.Alt, HotkeyModifiers.Ctrl, HotkeyModifiers.Shift })
            if ((mods & f) != 0) count++;
        if ((mods & ~all) != 0 || count < 2)
        {
            reason = "Use at least two of Ctrl, Alt, Shift.";
            return false;
        }
        var vk = KeyToVirtualKey(keyName);
        if (vk == 0)
        {
            reason = "That key cannot be used.";
            return false;
        }
        combo = new HotkeyCombo(mods, vk);
        return true;
    }

    public string Format()
    {
        var sb = new StringBuilder();
        if ((Modifiers & HotkeyModifiers.Ctrl) != 0) sb.Append("Ctrl+");
        if ((Modifiers & HotkeyModifiers.Alt) != 0) sb.Append("Alt+");
        if ((Modifiers & HotkeyModifiers.Shift) != 0) sb.Append("Shift+");
        if (VirtualKey >= 0x70 && VirtualKey <= 0x7A) sb.Append('F').Append(VirtualKey - 0x70 + 1);
        else sb.Append((char)VirtualKey);
        return sb.ToString();
    }

    private static int KeyToVirtualKey(string? name)
    {
        if (string.IsNullOrEmpty(name)) return 0;
        var n = name.Trim().ToUpperInvariant();
        if (n.Length == 1)
        {
            var c = n[0];
            if (c is >= 'A' and <= 'Z') return c;
            if (c is >= '0' and <= '9') return c;
            return 0;
        }
        if (n[0] == 'F' && n.Length <= 3 && n[1] != '0' &&
            int.TryParse(n.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out var f) && f is >= 1 and <= 11)
            return 0x70 + f - 1;
        return 0;
    }
}
