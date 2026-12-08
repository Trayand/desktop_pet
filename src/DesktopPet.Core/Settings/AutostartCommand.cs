namespace DesktopPet.Core.Settings;

/// <summary>
/// Builds the HKCU Run value for start-with-Windows (D-14). Pure; file existence is injected.
/// The value is a quoted path to current\DesktopPet.exe with no arguments. The layout (shortcut target
/// current\DesktopPet.exe) stays unverified until the 08-11 probe; the App keeps the toggle gated by
/// AutostartLayoutVerified until then.
/// </summary>
public static class AutostartCommand
{
    public const string RunValueName = "DesktopPet";
    public const string DisabledReasonDev = "Available in the installed version";

    private const string CurrentFolder = "current";
    private const string CurrentExeName = "DesktopPet.exe";

    /// <summary>
    /// D-14: the Run value is a quoted path to current\DesktopPet.exe with no arguments.
    /// Rejects quotes, control characters and non-rooted paths.
    /// </summary>
    public static string BuildCurrentExe(string currentExeFullPath)
    {
        if (string.IsNullOrEmpty(currentExeFullPath)) throw new ArgumentException("Path is empty.", nameof(currentExeFullPath));
        if (currentExeFullPath.Contains('"')) throw new ArgumentException("Path contains a double quote.", nameof(currentExeFullPath));
        foreach (char c in currentExeFullPath)
            if (char.IsControl(c)) throw new ArgumentException("Path contains a control character.", nameof(currentExeFullPath));
        if (!Path.IsPathRooted(currentExeFullPath)) throw new ArgumentException("Path is not rooted.", nameof(currentExeFullPath));
        return "\"" + currentExeFullPath + "\"";
    }

    /// <summary>
    /// Resolves &lt;localAppData&gt;\DesktopPet\current\DesktopPet.exe when baseDirectory is exactly that current folder
    /// and the exe exists.
    /// </summary>
    public static bool TryResolveCurrentExe(string baseDirectory, string localAppData, Func<string, bool> fileExists, out string currentExePath)
    {
        currentExePath = "";
        if (string.IsNullOrEmpty(baseDirectory) || string.IsNullOrEmpty(localAppData) || fileExists is null) return false;
        try
        {
            string current = Path.TrimEndingDirectorySeparator(Path.GetFullPath(baseDirectory));
            if (!string.Equals(Path.GetFileName(current), CurrentFolder, StringComparison.OrdinalIgnoreCase)) return false;
            string? root = Path.GetDirectoryName(current);
            if (string.IsNullOrEmpty(root)) return false;
            string expectedRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(localAppData, "DesktopPet")));
            if (!string.Equals(root, expectedRoot, StringComparison.OrdinalIgnoreCase)) return false;
            string exe = Path.Combine(current, CurrentExeName);
            if (!fileExists(exe)) return false;
            currentExePath = exe;
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (NotSupportedException) { return false; }
        catch (PathTooLongException) { return false; }
    }
}
