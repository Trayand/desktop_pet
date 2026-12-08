using System.Text.RegularExpressions;

namespace DesktopPet.Core.Settings;

/// <summary>Skin folder-name allowlist and containment (D-13). Pure string logic, no disk access.</summary>
public static class SkinNames
{
    private static readonly Regex NameRegex = new("^[a-z0-9_-]{1,32}\\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static bool IsValid(string? name) => name is not null && NameRegex.IsMatch(name);

    public static bool TryResolve(string skinsRoot, string name, out string fullPath)
    {
        fullPath = "";
        if (!IsValid(name) || string.IsNullOrWhiteSpace(skinsRoot)) return false;
        string root, candidate;
        try
        {
            root = Path.GetFullPath(skinsRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            candidate = Path.GetFullPath(Path.Combine(root, name));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
        var parent = Path.GetDirectoryName(candidate)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (parent is null || !string.Equals(parent, root, StringComparison.OrdinalIgnoreCase)) return false;
        fullPath = candidate;
        return true;
    }
}
