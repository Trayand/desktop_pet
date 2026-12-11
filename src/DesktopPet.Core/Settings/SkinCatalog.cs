using DesktopPet.Core.Packs;

namespace DesktopPet.Core.Settings;

public sealed record SkinEntry(string FolderName, string DisplayName, bool IsValid, string? FirstProblem);

public sealed record SkinStartupResult(string? UserPackDir, string? Notice);

/// <summary>Read-only enumeration of skin folders under the skins root (D-13).</summary>
public static class SkinCatalog
{
    public static IReadOnlyList<SkinEntry> Enumerate(string skinsRoot)
    {
        var list = new List<SkinEntry>();
        try
        {
            if (string.IsNullOrWhiteSpace(skinsRoot) || !Directory.Exists(skinsRoot)) return list;
            foreach (var dir in Directory.EnumerateDirectories(skinsRoot))
            {
                var name = Path.GetFileName(dir);
                if (!SkinNames.IsFolderName(name)) continue;
                try
                {
                    if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) continue;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
                list.Add(Describe(name, dir));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return list;
        }
        list.Sort((a, b) => string.CompareOrdinal(a.FolderName, b.FolderName));
        return list;
    }

    /// <summary>
    /// The shipped extra pet types (hamster, dog, gecko, goose) whose pack folder is present and valid, in <see cref="BuiltInSkins.All"/>
    /// order. A missing or broken built-in is left out of the list (the cat is always offered separately).
    /// </summary>
    public static IReadOnlyList<SkinEntry> BuiltIns(string assetsRoot)
    {
        var list = new List<SkinEntry>();
        foreach (var b in BuiltInSkins.All)
        {
            try
            {
                if (!BuiltInSkins.TryResolve(b.Name, assetsRoot, out var dir) || !Directory.Exists(dir)) continue;
                var e = Describe(b.Name, dir);
                if (e.IsValid) list.Add(e with { DisplayName = b.DisplayName + " (built-in)" });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return list;
    }

    /// <summary>The Skin list: built-in pet types first, then the user's skin folders.</summary>
    public static IReadOnlyList<SkinEntry> EnumerateWithBuiltIns(string skinsRoot) =>
        [.. BuiltIns(BuiltInSkins.AssetsRoot), .. Enumerate(skinsRoot)];

    internal static SkinEntry Describe(string name, string dir)
    {
        var r = PackValidator.Validate(dir);
        if (!r.IsValid)
            return new SkinEntry(name, name, false, r.Problems.Count > 0 ? r.Problems[0].ToString() : "pack is not valid");
        var display = Clean(r.Manifest?.Name);
        return new SkinEntry(name, display.Length == 0 ? name : display, true, null);
    }

    private static string Clean(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var t = new string(s.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return t.Length > 40 ? t[..40] : t;
    }
}

public static class SkinStartup
{
    public static SkinStartupResult Resolve(string? savedSkin, string skinsRoot, string? packEnvOverride)
    {
        if (!string.IsNullOrEmpty(packEnvOverride)) return new SkinStartupResult(null, null);
        if (string.IsNullOrEmpty(savedSkin)) return new SkinStartupResult(null, null);
        const string builtin = "Using the built-in pet.";
        if (!SkinNames.IsValid(savedSkin))
            return new SkinStartupResult(null, "The saved skin name is not valid. " + builtin);
        try
        {
            if (!SkinNames.TryResolve(skinsRoot, savedSkin, out var dir) || !Directory.Exists(dir))
                return new SkinStartupResult(null, BuiltInSkins.Find(savedSkin) is { } b
                    ? $"The {b.DisplayName} pet is missing from this install. {builtin}"
                    : $"Skin '{savedSkin}' was not found. {builtin}");
            if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
                return new SkinStartupResult(null, $"Skin '{savedSkin}' is not a normal folder. {builtin}");
            var e = SkinCatalog.Describe(savedSkin, dir);
            if (!e.IsValid)
                return new SkinStartupResult(null, $"Skin '{savedSkin}' is not valid ({e.FirstProblem}). {builtin}");
            return new SkinStartupResult(dir, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new SkinStartupResult(null, $"Skin '{savedSkin}' could not be read. {builtin}");
        }
    }
}
