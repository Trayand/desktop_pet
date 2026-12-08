using DesktopPet.Core.Packs;
using DesktopPet.Core.Packs.Shimeji;

namespace DesktopPet.PackTool;

/// <summary>Why a source folder was refused. The message is written by this tool and is safe to print.</summary>
public sealed class ShimejiSourceException(string message) : Exception(message);

/// <summary>
/// A local Shimeji-format folder, read as untrusted input (D-07, D-09). The folder itself may be a junction; nothing
/// below it may be, and every entry is checked before it is read or descended into. Counts, depth and file sizes are
/// bounded. Only reads.
/// </summary>
public sealed class ShimejiSource
{
    private const int MaxEntries = 2000;
    private const int MaxDepth = 4;
    private const int MaxNotes = 8;
    private const int MaxNoteBytes = 64 * 1024;
    private const string ImageFolder = "img";
    private const string ConfFolder = "conf";
    private const string MissingProblem = "file is missing"; // PackPathRules wording for "not there"
    private static readonly string[] NoteStems = { "licence", "license", "readme", "copying", "credits" };
    private static readonly string[] NoteExtensions = { "", ".txt", ".md" };

    private readonly string _root;
    private string _imageRoot;
    private int _entries;

    private ShimejiSource(string root) => _root = _imageRoot = root;

    /// <summary>Name of the image root folder; used as the pack name.</summary>
    public string Name => Path.GetFileName(_imageRoot);

    public byte[] ActionsXml { get; private set; } = Array.Empty<byte>();

    public byte[]? BehaviorsXml { get; private set; }

    /// <summary>PNG files below the image root, relative to it, with '/' separators.</summary>
    public IReadOnlyList<string> ImageNames { get; private set; } = Array.Empty<string>();

    /// <summary>The full path of a source folder, or the reason it is not accepted.</summary>
    private static string Root(string folder)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (full.StartsWith(@"\\", StringComparison.Ordinal))
            throw new ShimejiSourceException("only a local folder can be imported, not a network or device path");
        if (!Directory.Exists(full))
            throw new ShimejiSourceException(full.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                ? "unzip the pack first; only a folder can be imported"
                : "source folder not found");
        if (Path.GetDirectoryName(full) is null)
            throw new ShimejiSourceException("choose a pack folder, not a whole drive");
        return full;
    }

    /// <param name="folder">The folder the author unzipped.</param>
    /// <param name="packName">Which image set under img to take; null when there is only one.</param>
    public static ShimejiSource Load(string folder, string? packName)
    {
        var source = new ShimejiSource(Root(folder));
        source._imageRoot = source.FindImageRoot(packName);

        source.ActionsXml = source.ReadXml("actions.xml")
            ?? throw new ShimejiSourceException("no actions.xml found (looked in the image set's conf folder, conf and the top folder)");
        source.BehaviorsXml = source.ReadXml("behaviors.xml");
        source.ImageNames = source.EnumerateImages();
        return source;
    }

    /// <summary>The bytes of one enumerated image, bounded.</summary>
    public byte[] ReadImage(string name) =>
        ReadBounded(Path.Combine(_imageRoot, name.Replace('/', Path.DirectorySeparatorChar)),
            ShimejiConstants.MaxPngBytes, ShimejiText.Display(name))
        ?? throw new ShimejiSourceException($"{ShimejiText.Display(name)}: {MissingProblem}");

    /// <summary>
    /// Licence and readme files at the top of the source folder and of the image root (D-13). At most eight are read,
    /// each at most 64 KB; links are never followed. A note that is not taken says why; this never fails the import.
    /// </summary>
    public IReadOnlyList<SourceNote> ReadNotes()
    {
        var notes = new List<SourceNote>();
        var taken = 0;
        foreach (var folder in new[] { _root, _imageRoot }.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            List<string> files;
            try
            {
                files = Directory.EnumerateFiles(folder).Where(IsNote).Take(MaxEntries)
                    .Order(StringComparer.OrdinalIgnoreCase).ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                notes.Add(new SourceNote("licence and readme files", null, $"a folder could not be listed ({ex.GetType().Name})"));
                continue;
            }
            foreach (var file in files)
            {
                var note = ReadNote(file, taken < MaxNotes);
                if (note.Bytes is not null) taken++;
                notes.Add(note);
            }
        }
        return notes;
    }

    private SourceNote ReadNote(string path, bool room)
    {
        var name = ShimejiText.Display(Path.GetRelativePath(_root, path).Replace(Path.DirectorySeparatorChar, '/'));
        try
        {
            if (PackPathRules.BelowRootProblem(_root, path) is { } problem) return new(name, null, problem);
            if (!room) return new(name, null, $"only {MaxNotes} notes are copied");
            return ReadAtMost(path, MaxNoteBytes) is { } bytes
                ? new(name, bytes, null)
                : new(name, null, $"larger than {MaxNoteBytes} bytes");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new(name, null, $"it could not be read ({ex.GetType().Name})");
        }
    }

    private string FindImageRoot(string? packName)
    {
        // The top folder itself holds the images in a flat layout; a named image set is always looked for under img.
        if (packName is null && Directory.EnumerateFiles(_root).Take(MaxEntries).Any(IsPng)) return _root;

        var images = Path.Combine(_root, ImageFolder);
        if (packName is not null)
        {
            if (packName.Length == 0 || packName is "." or ".." || packName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ShimejiSourceException("the image set name must be a single folder name");
            var chosen = Path.Combine(images, packName);
            if (!Present(chosen) || !Directory.Exists(chosen))
                throw new ShimejiSourceException($"there is no image set \"{ShimejiText.Display(packName)}\" under img");
            return chosen;
        }
        if (!Present(images) || !Directory.Exists(images))
            throw new ShimejiSourceException("no PNG images found (expected them in the folder itself or under img)");

        var sets = Entries(images)
            .Where(e => e.IsDirectory && !IsConf(e.Path) && Walk(e.Path, 0).Any())
            .Select(e => e.Path)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (sets.Count > 1)
            throw new ShimejiSourceException("more than one image set under img: " +
                ShimejiText.Display(string.Join(", ", sets.Select(s => Path.GetFileName(s)))) +
                "; choose one with --pack <name>");
        return sets.Count == 1 ? sets[0] : images;
    }

    private byte[]? ReadXml(string file)
    {
        var candidates = new[]
        {
            Path.Combine(_imageRoot, ConfFolder, file),
            Path.Combine(_root, ConfFolder, file),
            Path.Combine(_root, file),
        };
        foreach (var candidate in candidates)
            if (ReadBounded(candidate, ShimejiConstants.MaxXmlBytes, file) is { } bytes)
                return bytes;
        return null;
    }

    private List<string> EnumerateImages()
    {
        var found = new List<string>();
        foreach (var file in Walk(_imageRoot, 0))
        {
            if (found.Count == ShimejiConstants.MaxPngFiles)
                throw new ShimejiSourceException($"more than {ShimejiConstants.MaxPngFiles} PNG files in the image folder");
            found.Add(Path.GetRelativePath(_imageRoot, file).Replace(Path.DirectorySeparatorChar, '/'));
        }
        found.Sort(StringComparer.Ordinal);
        return found;
    }

    /// <summary>PNG files at or below a checked folder, without conf folders, at most four levels down.</summary>
    private IEnumerable<string> Walk(string folder, int depth)
    {
        foreach (var (path, isDirectory) in Entries(folder))
        {
            if (!isDirectory)
            {
                if (IsPng(path)) yield return path;
            }
            else if (depth < MaxDepth && !IsConf(path))
            {
                foreach (var file in Walk(path, depth + 1))
                    yield return file;
            }
        }
    }

    /// <summary>The direct entries of a checked folder; every one is counted and checked for links as it is listed.</summary>
    private IEnumerable<(string Path, bool IsDirectory)> Entries(string folder)
    {
        foreach (var path in Directory.EnumerateFileSystemEntries(folder))
        {
            if (++_entries > MaxEntries)
                throw new ShimejiSourceException($"the folder has more than {MaxEntries} files and folders");
            if (!Present(path)) continue;
            yield return (path, (File.GetAttributes(path) & FileAttributes.Directory) != 0);
        }
    }

    /// <summary>False when the path is not there; throws when any part of it below the source folder is a link.</summary>
    private bool Present(string path) => PackPathRules.BelowRootProblem(_root, path) switch
    {
        null => true,
        MissingProblem => false,
        var problem => throw new ShimejiSourceException(
            $"{ShimejiText.Display(Path.GetRelativePath(_root, path))}: {problem}"),
    };

    /// <summary>Reads a file once, at most one byte over the limit. Null when it is not there.</summary>
    private byte[]? ReadBounded(string path, int limit, string label)
    {
        if (!Present(path) || !File.Exists(path)) return null;
        return ReadAtMost(path, limit)
            ?? throw new ShimejiSourceException($"{label} is larger than the limit of {limit} bytes");
    }

    /// <summary>The whole file, or null when it is over the limit.</summary>
    private static byte[]? ReadAtMost(string path, int limit)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var buffer = new byte[limit + 1];
        var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        return read > limit ? null : buffer[..read];
    }

    private static bool IsNote(string path)
    {
        var name = Path.GetFileName(path);
        return NoteStems.Any(stem => name.StartsWith(stem, StringComparison.OrdinalIgnoreCase))
            && NoteExtensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsPng(string path) => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase);

    private static bool IsConf(string path) => Path.GetFileName(path).Equals(ConfFolder, StringComparison.OrdinalIgnoreCase);
}
