using DesktopPet.Core.Logging;
using DesktopPet.Core.Packs;
using DesktopPet.Platform.Windows;

namespace DesktopPet.PackTool;

/// <summary>One thing wrong with a pack. File is pack-relative; Message and File may carry author text.</summary>
public sealed record ToolProblem(string File, string Message, string Fix);

public sealed record PackCheckResult(
    IReadOnlyList<ToolProblem> Problems,
    IReadOnlyList<string> SoftAlphaFiles,
    int IgnoredVariantEntries,
    LoadedPack? Pack)
{
    public bool Ok => Problems.Count == 0 && Pack is not null;
}

/// <summary>
/// The shared check behind validate, preview and import (D-04): the runtime validator, the runtime loader, then the
/// runtime's strict strip decoder on every animation. Only reads the pack folder.
/// </summary>
public static class PackCheck
{
    public static PackCheckResult Run(string folder)
    {
        var validation = PackValidator.Validate(folder);
        var problems = validation.Problems.Select(ToToolProblem).ToList();

        LoadedPack? pack = null;
        if (validation.IsValid)
        {
            // Three arguments on purpose: the one-argument overload reads DESKTOPPET_PACK_DIR. The log goes to a
            // temp folder so the tool never writes into the app data folder.
            var scratch = new LocalLog(Path.Combine(Path.GetTempPath(), "dpet-packtool-log"));
            var loaded = PackLoader.Load(folder, null, scratch);
            pack = loaded.Pack;
            if (pack is null)
            {
                problems.AddRange(loaded.Problems.Select(ToToolProblem));
                if (problems.Count == 0)
                    problems.Add(new ToolProblem("pack", "could not be loaded", FixHints.Generic));
            }
        }

        var softAlpha = new List<string>();
        if (validation.Manifest is { } manifest)
            DecodeStrips(folder, manifest, validation.FrameCounts, problems, softAlpha);

        return new PackCheckResult(problems, softAlpha, validation.IgnoredVariantEntries,
            problems.Count == 0 ? pack : null);
    }

    // Only animations the validator counted are decoded: their paths and sizes have passed its rules.
    private static void DecodeStrips(string folder, PackManifest manifest,
        IReadOnlyDictionary<string, int> frameCounts, List<ToolProblem> problems, List<string> softAlpha)
    {
        var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, def) in manifest.Animations)
        {
            if (def?.File is null || !frameCounts.TryGetValue(name, out var count)) continue;
            var relative = def.File.Replace('\\', '/');
            if (!done.Add(relative)) continue; // animations sharing one strip report it once
            try
            {
                var frames = FrameLoader.LoadStrip(Path.Combine(Path.GetFullPath(folder), def.File),
                    manifest.FrameWidth, manifest.FrameHeight, count, scale: 1.0, mirror: false);
                if (frames.Any(HasSoftAlpha)) softAlpha.Add(relative);
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
            {
                // Exception type only: its message holds the full local path.
                problems.Add(ToToolProblem(new PackProblem(relative, $"PNG could not be fully decoded ({ex.GetType().Name})")));
            }
        }
    }

    // Same rule as ArtGen.Core PackArt.AlphaProblems, repeated here because the tool must not reference ArtGen.Core.
    private static bool HasSoftAlpha(FrameBuffer frame)
    {
        for (var i = 3; i < frame.Bgra.Length; i += 4)
            if (frame.Bgra[i] is not (0 or 255))
                return true;
        return false;
    }

    private static ToolProblem ToToolProblem(PackProblem p) => new(p.Path, p.Message, FixHints.For(p));
}
