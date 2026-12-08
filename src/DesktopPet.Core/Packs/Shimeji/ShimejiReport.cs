using System.Globalization;
using System.Text;

namespace DesktopPet.Core.Packs.Shimeji;

public enum ReportKind { Imported, Approximated, Dropped }

/// <summary>One entry of the import report: what it is about and a plain reason.</summary>
public sealed record ReportLine(ReportKind Kind, string Subject, string Reason);

/// <summary>
/// The loss report of an import (D-13): counts first, then the fixed statement, then one line per entry. Subjects are
/// untrusted source names and are cleaned on the way in, so no entry can add lines of its own. The text lists at most
/// <see cref="MaxShownLines"/> entries and says how many more there are; the counts always cover every entry.
/// </summary>
public sealed class ShimejiReport
{
    public const string Statement =
        "Movement and behaviour order come from Desktop Pet, not the original. " +
        "Scripts and conditions are never run. Emotions are not imported.";

    /// <summary>Entries written out in <see cref="ToText"/> before the rest is summarised.</summary>
    public const int MaxShownLines = 500;

    private readonly List<ReportLine> _lines = new();

    public IReadOnlyList<ReportLine> Lines => _lines;

    public void Add(ReportKind kind, string subject, string reason)
        => _lines.Add(new ReportLine(kind, ShimejiText.Display(subject), OneLine(reason)));

    public int Count(ReportKind kind) => _lines.Count(l => l.Kind == kind);

    public string ToText()
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture,
            $"Imported: {Count(ReportKind.Imported)}, approximated: {Count(ReportKind.Approximated)}, dropped: {Count(ReportKind.Dropped)}");
        text.Append('\n').Append(Statement).Append('\n');
        foreach (var line in _lines.Take(MaxShownLines))
            text.Append('[').Append(Label(line.Kind)).Append("] ").Append(line.Subject).Append(": ").Append(line.Reason).Append('\n');
        if (_lines.Count > MaxShownLines)
            text.Append(CultureInfo.InvariantCulture, $"and {_lines.Count - MaxShownLines} more").Append('\n');
        return text.ToString();
    }

    private static string Label(ReportKind kind) => kind switch
    {
        ReportKind.Imported => "imported",
        ReportKind.Approximated => "approximated",
        _ => "dropped",
    };

    /// <summary>Reasons are written by this code and are not cut; characters that could break a line are replaced.</summary>
    private static string OneLine(string reason)
        => string.Concat(reason.Select(c =>
            char.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.Format
                or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator ? '?' : c));
}
