using Avalonia.Input;

namespace DesktopPet.App;

/// <summary>Maps Avalonia keys to HotkeyCombo key names (A-Z, 0-9, F1-F11). Everything else is null.</summary>
internal static class AvaloniaKeyNames
{
    public static string? TryGet(Key key)
    {
        if (key >= Key.A && key <= Key.Z) return ((char)('A' + (key - Key.A))).ToString();
        if (key >= Key.D0 && key <= Key.D9) return ((char)('0' + (key - Key.D0))).ToString();
        if (key >= Key.NumPad0 && key <= Key.NumPad9) return ((char)('0' + (key - Key.NumPad0))).ToString();
        if (key >= Key.F1 && key <= Key.F11) return "F" + (key - Key.F1 + 1);
        return null;
    }
}
