using System.Text.Json;
using System.Text.RegularExpressions;
using DesktopPet.Core.Persistence;

namespace DesktopPet.Core.Packs;

public sealed record PackValidationResult(
    PackManifest? Manifest,
    IReadOnlyDictionary<string, int> FrameCounts,
    IReadOnlyList<PackProblem> Problems,
    int IgnoredVariantEntries = 0)
{
    public bool IsValid => Problems.Count == 0 && Manifest is not null;
}

/// <summary>
/// Read-only validator for skin packs (SKIN-01, SKIN-04). Never throws for bad user data and never
/// modifies, renames or removes anything on disk.
/// </summary>
public static class PackValidator
{
    private const string ManifestName = "pack.json";
    private static readonly Regex NameRegex = new("^[a-z0-9_-]{1,32}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly byte[] PngMagic = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    public static PackValidationResult Validate(string packRoot)
    {
        var problems = new List<PackProblem>();
        var frameCounts = new Dictionary<string, int>();
        PackManifest? manifest = null;
        var ignored = 0;
        try
        {
            manifest = ValidateCore(packRoot, problems, frameCounts, ref ignored);
        }
        catch (Exception ex)
        {
            problems.Add(new PackProblem("pack", $"could not be checked ({ex.GetType().Name})"));
        }
        return new PackValidationResult(manifest, frameCounts, problems, ignored);
    }

    private static PackManifest? ValidateCore(string packRoot, List<PackProblem> problems, Dictionary<string, int> frameCounts, ref int ignored)
    {
        if (string.IsNullOrWhiteSpace(packRoot) || !Directory.Exists(packRoot))
        {
            problems.Add(new PackProblem("pack", "pack folder does not exist"));
            return null;
        }
        var root = Path.GetFullPath(packRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        // (b) pack.json
        var manifestPath = Path.Combine(root, ManifestName);
        PackManifest? m;
        try
        {
            var fi = new FileInfo(manifestPath);
            if (!fi.Exists)
            {
                problems.Add(new PackProblem(ManifestName, "file is missing"));
                return null;
            }
            if (fi.Length > PackLimits.MaxManifestBytes)
            {
                problems.Add(new PackProblem(ManifestName, $"file is {fi.Length} bytes, exceeds the limit of {PackLimits.MaxManifestBytes}"));
                return null;
            }
            var json = File.ReadAllText(manifestPath);
            m = JsonSerializer.Deserialize(json, DesktopPetJsonContext.Default.PackManifest);
        }
        catch (JsonException ex)
        {
            problems.Add(new PackProblem(ManifestName, $"is not valid JSON ({ex.Message})"));
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            problems.Add(new PackProblem(ManifestName, $"could not be read ({ex.GetType().Name})"));
            return null;
        }
        if (m is null)
        {
            problems.Add(new PackProblem(ManifestName, "is empty or not an object"));
            return null;
        }

        // (c) manifest-level checks
        if (m.SchemaVersion < PackLimits.SupportedSchemaVersion || m.SchemaVersion > PackLimits.MaxSupportedSchemaVersion)
            problems.Add(new PackProblem(ManifestName, $"schemaVersion {m.SchemaVersion} is not supported (this app reads versions {PackLimits.SupportedSchemaVersion} and {PackLimits.MaxSupportedSchemaVersion})"));

        var frameWOk = m.FrameWidth is >= 1 and <= PackLimits.MaxFrameSize;
        var frameHOk = m.FrameHeight is >= 1 and <= PackLimits.MaxFrameSize;
        if (!frameWOk)
            problems.Add(new PackProblem(ManifestName, $"frameWidth {m.FrameWidth} must be between 1 and {PackLimits.MaxFrameSize}"));
        if (!frameHOk)
            problems.Add(new PackProblem(ManifestName, $"frameHeight {m.FrameHeight} must be between 1 and {PackLimits.MaxFrameSize}"));

        if (m.Animations is null)
        {
            problems.Add(new PackProblem(ManifestName, "animations is missing"));
            return m;
        }
        if (m.Animations.Count < 1 || m.Animations.Count > PackLimits.MaxAnimations)
            problems.Add(new PackProblem(ManifestName, $"animations has {m.Animations.Count} entries, must be between 1 and {PackLimits.MaxAnimations}"));

        foreach (var req in PackLimits.RequiredAnimations)
        {
            if (!m.Animations.ContainsKey(req))
                problems.Add(new PackProblem(ManifestName, $"required animation \"{req}\" is missing"));
        }

        // per animation
        var fileProblems = new List<PackProblem>();
        foreach (var (name, def) in m.Animations)
        {
            try
            {
                if (!NameRegex.IsMatch(name ?? ""))
                {
                    problems.Add(new PackProblem(ManifestName, $"animation name \"{name}\" must be 1-32 characters of a-z 0-9 _ -"));
                    continue;
                }
                if (def is null)
                {
                    problems.Add(new PackProblem(ManifestName, $"animation \"{name}\" is empty"));
                    continue;
                }
                if (!(def.Fps > 0 && def.Fps <= PackLimits.MaxFps))
                    problems.Add(new PackProblem(ManifestName, $"animation \"{name}\" fps {def.Fps} must be above 0 and at most {PackLimits.MaxFps}"));
                if (string.IsNullOrEmpty(def.File))
                {
                    problems.Add(new PackProblem(ManifestName, $"animation \"{name}\" has no file"));
                    continue;
                }
                CheckFile(root, name!, def.File, m, frameWOk && frameHOk, fileProblems, frameCounts);
            }
            catch (Exception ex)
            {
                var f = def?.File ?? name ?? "?";
                fileProblems.Add(new PackProblem(Display(f), $"could not be checked ({ex.GetType().Name})"));
            }
        }
        problems.AddRange(fileProblems);

        // v1 packs never carry variants: drop the key so consumers can trust Variants only on v2.
        if (m.SchemaVersion == 1)
            return m.Variants is null ? m : m with { Variants = null };
        if (m.SchemaVersion == 2)
            return ValidateV2(m, frameWOk && frameHOk, problems, frameCounts, ref ignored);
        return m;
    }

    private static PackManifest ValidateV2(PackManifest m, bool sizesOk, List<PackProblem> problems,
        Dictionary<string, int> frameCounts, ref int ignored)
    {
        // D-11: v2 art is fixed at 64 x 64.
        if (sizesOk && (m.FrameWidth != PackLimits.V2FrameSize || m.FrameHeight != PackLimits.V2FrameSize))
            problems.Add(new PackProblem(ManifestName, $"schemaVersion 2 requires frameWidth and frameHeight of {PackLimits.V2FrameSize} (found {m.FrameWidth} x {m.FrameHeight})"));

        // D-17: totals over unique declared strips (two animations sharing one file count once).
        var uniqueFiles = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, def) in m.Animations)
        {
            if (def?.File is null || !frameCounts.TryGetValue(name, out var n)) continue;
            uniqueFiles[def.File.Replace('\\', '/')] = n;
        }
        long frames = uniqueFiles.Values.Sum(v => (long)v);
        if (frames > PackLimits.MaxV2Frames)
            problems.Add(new PackProblem(ManifestName, $"{frames} frames exceeds the schemaVersion 2 limit of {PackLimits.MaxV2Frames}"));
        var bytes = (long)m.FrameWidth * m.FrameHeight * 4 * frames;
        if (bytes > PackLimits.MaxV2DeclaredBytes)
            problems.Add(new PackProblem(ManifestName, $"declared frame data is {bytes} bytes, exceeds the schemaVersion 2 limit of {PackLimits.MaxV2DeclaredBytes}"));

        // D-18: rest-class clips (idle, sit, sleep, nap by name; anything a rest-class action references).
        var rest = new HashSet<string>(StringComparer.Ordinal);
        foreach (var baseName in new[] { "idle", "sit", "sleep", "nap" })
            if (m.Animations.ContainsKey(baseName)) rest.Add(baseName);

        Dictionary<string, List<VariantDef>>? cleaned = null;
        if (m.Variants is not null)
        {
            cleaned = new Dictionary<string, List<VariantDef>>(StringComparer.Ordinal);
            var total = 0;
            foreach (var (action, list) in m.Variants)
            {
                var shownAction = Display(action ?? "");
                if (list is null)
                {
                    problems.Add(new PackProblem(ManifestName, $"variants for \"{shownAction}\" must be an array"));
                    continue;
                }
                total += list.Count;
                var known = ActionNames.IsAction(action);
                if (!known)
                {
                    ignored += list.Count; // D-06: unknown action key, entries ignored (counted, never logged by name)
                    continue;
                }
                if (list.Count > PackLimits.MaxVariantsPerAction)
                    problems.Add(new PackProblem(ManifestName, $"variants for \"{shownAction}\" has {list.Count} entries, must be at most {PackLimits.MaxVariantsPerAction}"));
                var kept = new List<VariantDef>();
                foreach (var v in list)
                {
                    if (v is null)
                    {
                        problems.Add(new PackProblem(ManifestName, $"variants for \"{shownAction}\" has an empty entry"));
                        continue;
                    }
                    if (v.Weight < 1 || v.Weight > PackLimits.MaxVariantWeight)
                    {
                        problems.Add(new PackProblem(ManifestName, $"variant weight {v.Weight} for \"{shownAction}\" must be between 1 and {PackLimits.MaxVariantWeight}"));
                        continue;
                    }
                    if (!EmotionNames.IsEmotion(v.Emotion))
                    {
                        ignored++; // D-06: unknown emotion string, entry ignored
                        continue;
                    }
                    if (string.IsNullOrEmpty(v.Animation) || !m.Animations.ContainsKey(v.Animation))
                    {
                        problems.Add(new PackProblem(ManifestName, $"variant for \"{shownAction}\" names animation \"{Display(v.Animation ?? "")}\" which is not declared"));
                        continue;
                    }
                    if (ActionNames.IsRestClass(action)) rest.Add(v.Animation);
                    kept.Add(v);
                }
                if (kept.Count > 0) cleaned[action!] = kept;
            }
            if (total > PackLimits.MaxVariantEntries)
                problems.Add(new PackProblem(ManifestName, $"variants has {total} entries, must be at most {PackLimits.MaxVariantEntries}"));
        }

        foreach (var name in rest)
        {
            var def = m.Animations[name];
            if (def is not null && def.Fps > PackLimits.MaxRestFps)
                problems.Add(new PackProblem(ManifestName, $"animation \"{Display(name)}\" is used for resting and its fps {def.Fps} must be at most {PackLimits.MaxRestFps}"));
        }

        return m with { Variants = cleaned };
    }

    private static string Display(string s)
    {
        var clean = new string(s.Select(c => c < 0x20 ? '?' : c).ToArray());
        return clean.Length > 80 ? clean[..80] + "..." : clean;
    }

    private static void CheckFile(string root, string anim, string rel, PackManifest m, bool sizesOk,
        List<PackProblem> problems, Dictionary<string, int> frameCounts)
    {
        var shown = Display(rel);
        if (PackPathRules.RelativePngProblem(rel) is { } pathProblem)
        {
            problems.Add(new PackProblem(shown, pathProblem));
            return;
        }

        var full = Path.GetFullPath(Path.Combine(root, rel));
        if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            problems.Add(new PackProblem(shown, "path escapes the pack folder"));
            return;
        }

        if (PackPathRules.BelowRootProblem(root, full) is { } belowProblem)
        {
            problems.Add(new PackProblem(shown, belowProblem));
            return;
        }

        var fi = new FileInfo(full);
        if (!fi.Exists)
        {
            problems.Add(new PackProblem(shown, "file is missing"));
            return;
        }
        if (fi.LinkTarget is not null)
        {
            problems.Add(new PackProblem(shown, "links (symlink/junction) are not allowed inside a pack"));
            return;
        }
        if (fi.Length > PackLimits.MaxFileBytes)
        {
            problems.Add(new PackProblem(shown, $"file is {fi.Length} bytes, exceeds the limit of {PackLimits.MaxFileBytes}"));
            return;
        }
        if (!sizesOk) return;

        var header = new byte[24];
        int read = 0;
        using (var fs = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            while (read < header.Length)
            {
                var n = fs.Read(header, read, header.Length - read);
                if (n == 0) break;
                read += n;
            }
        }
        if (read < 24 || !header.AsSpan(0, 8).SequenceEqual(PngMagic))
        {
            problems.Add(new PackProblem(shown, "is not a PNG image"));
            return;
        }
        var width = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
        var height = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
        if (height != m.FrameHeight)
        {
            problems.Add(new PackProblem(shown, $"height {height} does not match frameHeight {m.FrameHeight}"));
            return;
        }
        if (width <= 0 || width % m.FrameWidth != 0)
        {
            problems.Add(new PackProblem(shown, $"width {width} is not a whole multiple of frameWidth {m.FrameWidth}"));
            return;
        }
        if (width > PackLimits.MaxSheetWidth)
        {
            problems.Add(new PackProblem(shown, $"width {width} exceeds the limit of {PackLimits.MaxSheetWidth}"));
            return;
        }
        var frames = width / m.FrameWidth;
        if (frames < 1 || frames > PackLimits.MaxFramesPerAnimation)
        {
            problems.Add(new PackProblem(shown, $"{frames} frames exceeds the limit of {PackLimits.MaxFramesPerAnimation}"));
            return;
        }
        frameCounts[anim] = frames;
    }
}
