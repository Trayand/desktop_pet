using Microsoft.Win32;

namespace DesktopPet.Platform.Windows.Shell;

/// <summary>
/// Read-only check of the "Show desktop icons" setting (ICON-02). The value name (Explorer\Advanced\HideIcons, DWORD,
/// 1 = icons hidden) is assumption A6 of the research and is confirmed by the owner-run spike, not by this code.
/// Nothing is ever written to the registry. Null means absent or unreadable.
/// </summary>
public static class DesktopIconsHidden
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    private const string ValueName = "HideIcons";

    public static bool? Read()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(KeyPath, writable: false);
            var raw = key?.GetValue(ValueName);
            return raw switch
            {
                int i => i != 0,
                _ => null,
            };
        }
        catch (Exception)
        {
            return null;
        }
    }
}
