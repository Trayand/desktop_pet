namespace DesktopPet.Core.Packs;

/// <summary>
/// Path rules shared by <see cref="PackValidator"/> and the skin tool (D-09). Each method returns null when the path is
/// allowed, otherwise the problem message.
/// </summary>
internal static class PackPathRules
{
    private const string LinkMessage = "links (symlink/junction) are not allowed inside a pack";

    /// <summary>String rules for a pack-relative PNG path. Pure; no disk access.</summary>
    public static string? RelativePngProblem(string rel)
    {
        // Reject before any Path call (colon covers drive letters and NTFS streams).
        if (rel.Length > 260)
            return "path is longer than 260 characters";
        if (rel.Any(c => c < 0x20))
            return "path contains a control character";
        if (rel.Contains(':'))
            return "path must not contain ':' (drive letters and streams are not allowed)";
        if (rel.StartsWith("\\\\", StringComparison.Ordinal) || rel.StartsWith("//", StringComparison.Ordinal))
            return "network (UNC) paths are not allowed";
        if (rel.StartsWith('/') || rel.StartsWith('\\') || Path.IsPathRooted(rel))
            return "path must be relative to the pack folder";
        var segments = rel.Split('/', '\\');
        if (segments.Any(s => s == ".."))
            return "path must not contain '..'";
        if (!rel.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            return "file must be a .png";
        return null;
    }

    /// <summary>
    /// Reparse rule: root may be a junction; everything below it may not. <paramref name="fullPath"/> must already be
    /// known to lie below <paramref name="root"/> (full path, no trailing separator).
    /// </summary>
    public static string? BelowRootProblem(string root, string fullPath)
    {
        var current = root;
        var below = fullPath[(root.Length + 1)..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        foreach (var seg in below)
        {
            current = Path.Combine(current, seg);
            FileAttributes attrs;
            try { attrs = File.GetAttributes(current); }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return "file is missing";
            }
            if ((attrs & FileAttributes.ReparsePoint) != 0)
                return LinkMessage;
        }
        return null;
    }
}
