using System.Globalization;
using System.Text;
using DesktopPet.Core.Packs.Shimeji;

namespace DesktopPet.PackTool;

/// <summary>Command dispatch. Exit codes: 0 success (warnings allowed), 1 problems or failure, 2 usage error.</summary>
public static class PackToolCli
{
    private const int Success = 0;
    private const int Failed = 1;
    private const int UsageError = 2;
    private const int MaxShownText = 200;

    private const string Usage =
        "Usage:\n" +
        "  DesktopPet.PackTool validate <folder>                  check a skin pack with the app's own rules\n" +
        "  DesktopPet.PackTool preview <folder> [--out <file>]    write an offline HTML preview of a pack\n" +
        "  DesktopPet.PackTool import-shimeji <folder> [--out <folder>]\n" +
        "      [--tick-ms <1-1000>] [--faces left|right] [--pack <name>]\n" +
        "                                                         make a new pack from a Shimeji-format folder\n" +
        "  DesktopPet.PackTool <folder>                           same as preview (drag a folder onto the exe)";

    private static readonly string[] Commands = { "validate", "preview", "import-shimeji" };

    /// <summary>True when the only argument is an existing folder, which is what dropping it on the exe passes (D-01).</summary>
    public static bool IsDragAndDrop(string[] args) =>
        args.Length == 1 && !Commands.Contains(args[0]) && Directory.Exists(args[0]);

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        Func<int>? command = args switch
        {
            ["validate", var folder] when Given(folder) => () => Validate(folder, output),
            ["preview", var folder] when Given(folder) => () => Preview(folder, null, output),
            ["preview", var folder, "--out", var file] when Given(folder) && Given(file) => () => Preview(folder, file, output),
            ["import-shimeji", var folder, .. var rest] when Given(folder) && ParseImport(folder, rest) is { } options =>
                () => ImportCommand.Run(options, output, error),
            [var folder] when IsDragAndDrop(args) => () => Preview(folder, null, output),
            _ => null,
        };
        if (command is null)
        {
            error.WriteLine(Usage);
            return UsageError;
        }

        try
        {
            return command();
        }
        catch (Exception ex)
        {
            // Type only: exception messages can hold full local paths.
            error.WriteLine($"ERROR the pack could not be checked ({ex.GetType().Name})");
            return Failed;
        }
    }

    private static bool Given(string value) => !string.IsNullOrWhiteSpace(value);

    private static int Validate(string folder, TextWriter output)
    {
        var result = PackCheck.Run(folder);
        Report(result, output);
        if (!result.Ok) return Failed;
        output.WriteLine("OK: 0 problem(s)");
        return Success;
    }

    /// <summary>
    /// The import options (D-08), in any order, each at most once and with a value. Null for anything else, which is a
    /// usage error.
    /// </summary>
    private static ImportOptions? ParseImport(string folder, string[] rest)
    {
        if (IsOption(folder) || rest.Length % 2 != 0) return null;
        var options = new ImportOptions(folder, null, ShimejiConstants.DefaultTickMs, ShimejiConstants.SourceFacesLeft, null);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < rest.Length; i += 2)
        {
            var (name, value) = (rest[i], rest[i + 1]);
            if (!seen.Add(name) || !Given(value) || IsOption(value)) return null;
            switch (name)
            {
                case "--out":
                    options = options with { Out = value };
                    break;
                case "--pack":
                    options = options with { PackName = value };
                    break;
                case "--faces" when value is "left" or "right":
                    options = options with { FacesLeft = value == "left" };
                    break;
                case "--tick-ms" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var tick)
                                      && tick is >= ShimejiConstants.MinTickMs and <= ShimejiConstants.MaxTickMs:
                    options = options with { TickMs = tick };
                    break;
                default:
                    return null;
            }
        }
        return options;
    }

    private static bool IsOption(string value) => value.StartsWith("--", StringComparison.Ordinal);

    /// <summary>Writes the preview page. It only writes and prints the path: opening it is left to the author.</summary>
    private static int Preview(string folder, string? outFile, TextWriter output)
    {
        var result = PackCheck.Run(folder);
        Report(result, output);
        if (!result.Ok) return Failed;

        var target = outFile is null ? SiblingOfFolder(folder) : Path.GetFullPath(outFile);
        if (target is null)
        {
            output.WriteLine("ERROR there is no place beside this folder for the preview; use --out <file>");
            return Failed;
        }
        var replace = File.Exists(target);
        if (replace && !IsPreview(target))
        {
            output.WriteLine($"ERROR {Printable(target)} exists and is not a preview page; it was not overwritten");
            return Failed;
        }

        var pack = result.Pack!;
        var html = PreviewHtml.Render(pack, PreviewModel.Build(pack), result.SoftAlphaFiles, result.IgnoredVariantEntries);
        try
        {
            using var stream = new FileStream(target, replace ? FileMode.Create : FileMode.CreateNew, FileAccess.Write);
            stream.Write(Encoding.UTF8.GetBytes(html));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            output.WriteLine($"ERROR the preview file could not be written ({ex.GetType().Name})");
            return Failed;
        }
        output.WriteLine($"Preview written: {Printable(target)}");
        return Success;
    }

    private static string? SiblingOfFolder(string folder)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var parent = Path.GetDirectoryName(full);
        return parent is null ? null : Path.Combine(parent, Path.GetFileName(full) + "-preview.html");
    }

    private static bool IsPreview(string file)
    {
        var expected = Encoding.UTF8.GetBytes(PreviewHtml.Header);
        var start = new byte[expected.Length];
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        var read = stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
        return read == expected.Length && start.AsSpan().SequenceEqual(expected);
    }

    /// <summary>Problems, warnings and the ignored count; ends with the FAILED line when the pack is refused.</summary>
    private static void Report(PackCheckResult result, TextWriter output)
    {
        foreach (var p in result.Problems)
        {
            output.WriteLine($"ERROR {Clean(p.File)}: {Clean(p.Message)}");
            output.WriteLine($"  fix: {Clean(p.Fix)}");
        }
        foreach (var file in result.SoftAlphaFiles)
        {
            output.WriteLine($"WARNING {Clean(file)}: soft alpha (the pet window needs alpha 0 or 255)");
            output.WriteLine("  fix: threshold alpha at 128 and export again");
        }
        output.WriteLine($"Ignored variant entries: {result.IgnoredVariantEntries}");

        if (!result.Ok) output.WriteLine($"FAILED: {result.Problems.Count} problem(s)");
    }

    private static string Printable(string text) => new(text.Select(c => char.IsControl(c) ? '?' : c).ToArray());

    /// <summary>Every author-derived string goes through here before it reaches the console.</summary>
    private static string Clean(string text)
    {
        var clean = Printable(text);
        return clean.Length > MaxShownText ? clean[..(MaxShownText - 3)] + "..." : clean;
    }
}
