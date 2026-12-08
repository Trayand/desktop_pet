using DesktopPet.Core.Logging;

namespace DesktopPet.Core.Packs;

/// <summary>
/// Outcome of loading a pack. Pack is null only when the built-in pack itself is invalid (D-12).
/// RejectedPackName/Problems describe a rejected user pack (or the broken built-in) for logging and one short notification (D-10).
/// </summary>
public sealed record PackLoadResult(
    LoadedPack? Pack,
    string? RejectedPackName,
    IReadOnlyList<PackProblem> Problems);

/// <summary>Loads the built-in pack and an optional user pack through the same validator (D-11). Read-only.</summary>
public static class PackLoader
{
    private const int MaxNameLength = 40;

    /// <summary>Applies the DESKTOPPET_PACK_DIR dev override via <see cref="PackLocation"/> (D-11).</summary>
    public static PackLoadResult Load(string builtinDir) =>
        Load(builtinDir, PackLocation.Current(builtinDir));

    /// <param name="log">Where the count-only "ignored variant entries" line goes; defaults to the app log.</param>
    public static PackLoadResult Load(string builtinDir, string? userDir, LocalLog? log = null)
    {
        // Built-in is always validated first: a broken shipped install is fatal (D-12).
        LoadedPack builtin;
        try
        {
            var r = PackValidator.Validate(builtinDir);
            if (!r.IsValid)
                return new PackLoadResult(null, FolderName(builtinDir), r.Problems);
            builtin = Compose(builtinDir, r, isBuiltIn: true);
            LogIgnored(r, log);
        }
        catch (Exception ex)
        {
            return new PackLoadResult(null, FolderName(builtinDir),
                new[] { new PackProblem("pack", $"could not be loaded ({ex.GetType().Name})") });
        }

        if (string.IsNullOrWhiteSpace(userDir) || SamePath(userDir, builtinDir))
            return new PackLoadResult(builtin, null, Array.Empty<PackProblem>());

        try
        {
            var ur = PackValidator.Validate(userDir);
            if (ur.IsValid)
            {
                LogIgnored(ur, log);
                return new PackLoadResult(Compose(userDir, ur, isBuiltIn: false), null, Array.Empty<PackProblem>());
            }
            return new PackLoadResult(builtin, FolderName(userDir), ur.Problems);
        }
        catch (Exception ex)
        {
            return new PackLoadResult(builtin, FolderName(userDir),
                new[] { new PackProblem("pack", $"could not be loaded ({ex.GetType().Name})") });
        }
    }

    // D-06: one content-free line, the count only (never the ignored key or emotion text).
    private static void LogIgnored(PackValidationResult r, LocalLog? log)
    {
        if (r.IgnoredVariantEntries <= 0) return;
        (log ?? LocalLog.Default).Write("INFO", $"Pack variants: {r.IgnoredVariantEntries} unknown entries ignored");
    }

    private static LoadedPack Compose(string dir, PackValidationResult r, bool isBuiltIn)
    {
        var manifest = r.Manifest!;
        var name = Sanitize(manifest.Name);
        if (name.Length == 0) name = Sanitize(FolderName(dir));
        return new LoadedPack(Path.GetFullPath(dir), name, manifest, isBuiltIn, r.FrameCounts);
    }

    private static string Sanitize(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var chars = s.Where(c => !char.IsControl(c)).ToArray();
        var t = new string(chars).Trim();
        return t.Length > MaxNameLength ? t[..MaxNameLength] : t;
    }

    private static string FolderName(string dir)
    {
        try
        {
            var trimmed = dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return Sanitize(Path.GetFileName(trimmed));
        }
        catch (Exception)
        {
            return "";
        }
    }

    private static bool SamePath(string a, string b)
    {
        try
        {
            static string N(string p) => Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return string.Equals(N(a), N(b), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            return false;
        }
    }
}
