using System.Text;
using DesktopPet.Core.Packs.Shimeji;
using DesktopPet.Core.Persistence;

namespace DesktopPet.PackTool;

public sealed record ImportOptions(string Source, string? Out, int TickMs, bool FacesLeft, string? PackName)
{
    /// <summary>The folder a default output must stay out of: the pet's own skins folder. The CLI never changes it.</summary>
    public string SkinsFolder { get; init; } = Path.Combine(AppPaths.DataRoot, "skins");
}

/// <summary>
/// import-shimeji (D-11, D-12, D-13): reads a local folder, translates it, builds the pack in a temp folder beside the
/// output, and moves it into place only when it passes the same checks as any other pack. Never overwrites, never
/// installs into the pet. Once the source folder and the output are accepted, a failure keeps its report beside the
/// output (D-12).
/// </summary>
public static class ImportCommand
{
    private const string RightsReminder = "Importing grants no rights; check the creator's terms before sharing.";

    private sealed class ImportFailure(string message) : Exception(message);

    public static int Run(ImportOptions options, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(options);
        ShimejiReport? report = null;
        string? accepted = null; // the output path, once the source folder and the output are accepted
        IReadOnlyList<SourceNote> notes = Array.Empty<SourceNote>();
        string? temp = null;
        try
        {
            var source = ShimejiSource.Load(options.Source, options.PackName);
            var sourceRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.Source));
            var target = options.Out is null
                ? DefaultTarget(sourceRoot, source.Name, options.SkinsFolder)
                : ExplicitTarget(options.Out, sourceRoot);
            accepted = target;
            notes = source.ReadNotes();

            var translation = Translate(source, options);
            report = translation.Report;
            if (!translation.Ok) throw new ImportFailure(translation.Failure!);

            var images = DecodeUsed(source, translation.Strips);
            var factor = ShimejiRenderer.ScaleFactor(images.Values);

            temp = target + ".tmp-" + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(temp);
            Build(temp, translation, images, factor);

            var text = report.ToText() + ImportArtifacts.NoteLines(notes) + $"Scale factor: {factor}\n";
            ImportArtifacts.Write(temp, text, notes);
            Check(temp); // the gate sees the folder exactly as it will be moved
            Directory.Move(temp, target); // fails rather than merges when the target appeared meanwhile
            temp = null;

            output.Write(text);
            output.WriteLine(RightsReminder);
            output.WriteLine($"Pack written: {Printable(target)}");
            return 0;
        }
        catch (Exception ex)
        {
            // Messages of other exceptions can hold full local paths, so only their type is shown.
            var reason = ex is ImportFailure or ShimejiSourceException
                ? ex.Message
                : $"the import could not be completed ({ex.GetType().Name})";
            error.WriteLine($"ERROR {Printable(reason)}");
            if (accepted is not null) KeepReport(accepted, report ?? new ShimejiReport(), reason, notes, output, error);
            error.WriteLine("No pack was written.");
            return 1;
        }
        finally
        {
            if (temp is not null) Delete(temp, error);
        }
    }

    /// <summary>The report of a failed import: the counts, then why it failed, then the losses (D-12, D-13).</summary>
    private static void KeepReport(
        string target, ShimejiReport report, string reason, IReadOnlyList<SourceNote> notes, TextWriter output, TextWriter error)
    {
        var losses = report.ToText();
        var afterCounts = losses.IndexOf('\n') + 1;
        var text = losses[..afterCounts] + $"Import failed, no pack was written: {Printable(reason)}\n" +
            losses[afterCounts..] + ImportArtifacts.NoteLines(notes);
        output.Write(text);
        output.WriteLine(RightsReminder);
        try
        {
            output.WriteLine($"Report kept in: {Printable(ImportArtifacts.WriteFailure(target, text, notes))}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"WARNING the report could not be saved ({ex.GetType().Name})");
        }
    }

    private static ShimejiTranslation Translate(ShimejiSource source, ImportOptions options)
    {
        var actions = ShimejiReader.ReadActions(source.ActionsXml);
        if (actions.Value is null) throw new ImportFailure($"actions.xml: {actions.Error}");

        // The file is optional, but one that is there and cannot be read is never silently ignored.
        var behaviors = source.BehaviorsXml is null ? null : ShimejiReader.ReadBehaviors(source.BehaviorsXml);
        if (behaviors is { Value: null }) throw new ImportFailure($"behaviors.xml: {behaviors.Error}");

        return ShimejiTranslator.Translate(new ShimejiTranslateInput(
            actions.Value, behaviors?.Value, source.ImageNames, source.Name, options.TickMs, options.FacesLeft));
    }

    /// <summary>Only images the plan refers to are read, each once.</summary>
    private static Dictionary<string, SourceImage> DecodeUsed(ShimejiSource source, IReadOnlyList<PlannedStrip> strips)
    {
        var images = new Dictionary<string, SourceImage>(StringComparer.OrdinalIgnoreCase);
        foreach (var frame in strips.SelectMany(s => s.Frames))
        {
            if (images.ContainsKey(frame.Image)) continue;
            var decoded = ShimejiRenderer.Decode(source.ReadImage(frame.Image));
            images[frame.Image] = decoded.Image
                ?? throw new ImportFailure($"{ShimejiText.Display(frame.Image)}: {decoded.Problem}");
        }
        return images;
    }

    /// <summary>Writes the strips and pack.json, and records what rendering lost.</summary>
    private static void Build(string folder, ShimejiTranslation translation, Dictionary<string, SourceImage> images, int factor)
    {
        var report = translation.Report;
        if (factor > 1)
            report.Add(ReportKind.Approximated, "images",
                $"source art scaled down by {factor} (nearest neighbour) to fit {ShimejiConstants.OutputFrameSize} px frames");

        foreach (var strip in translation.Strips)
        {
            var frames = strip.Frames
                .Select(f => ShimejiRenderer.Render(images[f.Image], f.AnchorX, f.AnchorY, factor))
                .ToList();
            var clipped = frames.Count(f => f.Clipped);
            if (clipped > 0)
                report.Add(ReportKind.Approximated, strip.Name,
                    $"{clipped} of {frames.Count} frame(s) had art outside the {ShimejiConstants.OutputFrameSize} px frame; it was clipped");
            ImportArtifacts.WriteNew(Path.Combine(folder, translation.Manifest!.Animations[strip.Name].File!), ShimejiRenderer.EncodeStrip(frames));
        }
        ImportArtifacts.WriteNew(Path.Combine(folder, "pack.json"), Encoding.UTF8.GetBytes(ShimejiManifestWriter.ToJson(translation.Manifest!)));
    }

    /// <summary>The gate (D-12): the same checks as any pack, and no soft alpha.</summary>
    private static void Check(string folder)
    {
        var result = PackCheck.Run(folder);
        if (!result.Ok)
            throw new ImportFailure("the built pack did not pass validation: " +
                string.Join("; ", result.Problems.Select(p => $"{p.File}: {p.Message}")));
        if (result.SoftAlphaFiles.Count > 0)
            throw new ImportFailure("the built pack has soft alpha: " + string.Join(", ", result.SoftAlphaFiles));
    }

    /// <summary>A new folder beside the source, named after the image folder and numbered until it is free.</summary>
    private static string DefaultTarget(string sourceRoot, string name, string skinsFolder)
    {
        var parent = Path.GetDirectoryName(sourceRoot)!; // ShimejiSource refuses a drive root
        var slug = ShimejiText.Slug(name);
        var target = Path.Combine(parent, slug);
        for (var n = 2; Path.Exists(target); n++)
        {
            var suffix = $"-{n}";
            var stem = slug[..Math.Min(slug.Length, 32 - suffix.Length)].TrimEnd('-', '_');
            target = Path.Combine(parent, stem + suffix);
        }
        // The pet's own skins folder is written only when the author names it with --out.
        if (IsAtOrInside(target, skinsFolder))
            throw new ImportFailure("the source folder is inside the pet's skins folder; choose where to write with --out <folder>");
        return target;
    }

    private static string ExplicitTarget(string requested, string sourceRoot)
    {
        var target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(requested));
        if (Path.Exists(target))
            throw new ImportFailure($"the output folder already exists: {target}");
        if (IsAtOrInside(target, sourceRoot))
            throw new ImportFailure("the output folder must not be inside the source folder");
        if (!ShimejiText.IsAllowedSlug(Path.GetFileName(target)))
            throw new ImportFailure("the output folder name must be 1 to 32 of a-z, 0-9, '-' or '_', and not a Windows device name");
        if (!Directory.Exists(Path.GetDirectoryName(target)))
            throw new ImportFailure("the folder that should hold the output does not exist");
        return target;
    }

    private static bool IsAtOrInside(string path, string folder)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        return path.Equals(root, StringComparison.OrdinalIgnoreCase)
            || path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static void Delete(string temp, TextWriter error)
    {
        try
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"WARNING the temporary folder could not be removed: {Printable(temp)}");
        }
    }

    private static string Printable(string text) => new(text.Select(c => char.IsControl(c) ? '?' : c).ToArray());
}
