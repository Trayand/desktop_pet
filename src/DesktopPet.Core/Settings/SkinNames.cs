using System.Text.RegularExpressions;

namespace DesktopPet.Core.Settings;

/// <summary>Skin folder-name allowlist and containment (D-13). Pure string logic, no disk access.</summary>
public static class SkinNames
{
    private static readonly Regex NameRegex = new("^[a-z0-9_-]{1,32}\\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>A user skin folder name: the D-13 allowlist only. Use this for anything that creates or lists folders.</summary>
    public static bool IsFolderName(string? name) => name is not null && NameRegex.IsMatch(name);

    /// <summary>A skin name that may be stored in settings or pets.json: a user folder name or a built-in skin name.</summary>
    public static bool IsValid(string? name) => IsFolderName(name) || BuiltInSkins.IsBuiltIn(name);

    /// <summary>What one pet may be given: <see cref="IsValid"/>, or the built-in cat of an added pet (pets.json only).</summary>
    public static bool IsPetSkin(string? name) => IsValid(name) || name == BuiltInSkins.Cat;

    /// <summary>
    /// The pack folder for a skin name: a built-in skin resolves to the app's shipped pack, anything else to a direct
    /// child of <paramref name="skinsRoot"/> (never outside it).
    /// </summary>
    public static bool TryResolve(string skinsRoot, string name, out string fullPath) =>
        TryResolve(skinsRoot, name, BuiltInSkins.AssetsRoot, out fullPath);

    public static bool TryResolve(string skinsRoot, string name, string assetsRoot, out string fullPath)
    {
        fullPath = "";
        if (BuiltInSkins.IsBuiltIn(name)) return BuiltInSkins.TryResolve(name, assetsRoot, out fullPath);
        if (!IsFolderName(name) || string.IsNullOrWhiteSpace(skinsRoot)) return false;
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
