using System.Text;

namespace DesktopPet.PackTool;

/// <summary>A licence or readme file of the source: its bytes, or why they were not taken. The name is cleaned.</summary>
public sealed record SourceNote(string Name, byte[]? Bytes, string? Skipped);

/// <summary>
/// What an import leaves behind besides the pack (D-12, D-13): import-report.txt and copies of the source's licence and
/// readme files. Copies get generated names, so no source name ever becomes a path, and their bytes are never printed.
/// </summary>
public static class ImportArtifacts
{
    public const string ReportFile = "import-report.txt";
    public const string ReportFolderSuffix = "-import-report";

    /// <summary>The report lines about the notes; empty when the source has none.</summary>
    public static string NoteLines(IReadOnlyList<SourceNote> notes)
    {
        if (notes.Count == 0) return "";
        var text = new StringBuilder("Source notes:\n");
        var number = 0;
        foreach (var note in notes)
            text.Append(note.Bytes is null
                ? $"skipped {note.Name}: {note.Skipped}\n"
                : $"{NoteFile(++number)}: copy of {note.Name}\n");
        return text.ToString();
    }

    /// <summary>Writes the report and the note copies into an existing folder; never overwrites.</summary>
    public static void Write(string folder, string reportText, IReadOnlyList<SourceNote> sourceNotes)
    {
        WriteNew(Path.Combine(folder, ReportFile), Encoding.UTF8.GetBytes(reportText));
        var number = 0;
        foreach (var note in sourceNotes)
            if (note.Bytes is { } bytes)
                WriteNew(Path.Combine(folder, NoteFile(++number)), bytes);
    }

    /// <summary>
    /// Keeps the report of a failed import in the first free folder beside where the pack would have been. The folder is
    /// filled under a temporary name and then moved, so nothing existing is ever merged into. Returns its path.
    /// </summary>
    public static string WriteFailure(string target, string reportText, IReadOnlyList<SourceNote> sourceNotes)
    {
        var folder = target + ReportFolderSuffix;
        for (var n = 2; Path.Exists(folder); n++)
            folder = $"{target}{ReportFolderSuffix}-{n}";

        var temp = folder + ".tmp-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(temp);
        try
        {
            Write(temp, reportText, sourceNotes);
            Directory.Move(temp, folder);
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
        return folder;
    }

    public static void WriteNew(string path, byte[] bytes)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        stream.Write(bytes);
    }

    private static string NoteFile(int number) => $"source-note-{number}.txt";
}
