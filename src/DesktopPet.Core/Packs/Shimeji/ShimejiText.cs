using System.Globalization;
using System.Text;
using DesktopPet.Core.Settings;

namespace DesktopPet.Core.Packs.Shimeji;

/// <summary>Cleaning of untrusted source text and folder slugs (D-09). Pure string logic.</summary>
public static class ShimejiText
{
    private const int MaxDisplayLength = 80;
    private const int MaxSlugLength = 32;
    private const string DefaultSlug = "imported-pack";
    private const string DevicePrefix = "skin-";

    private static readonly HashSet<string> DeviceNames = new(
        new[] { "con", "prn", "aux", "nul" }
            .Concat(Enumerable.Range(0, 10).SelectMany(i => new[] { $"com{i}", $"lpt{i}" })),
        StringComparer.Ordinal);

    /// <summary>
    /// Source text made safe to show: control, format (including bidi overrides), line separator and unpaired surrogate
    /// characters become '?', and anything over 80 characters is cut and marked with "...".
    /// </summary>
    public static string Display(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var clean = new StringBuilder(MaxDisplayLength + 3);
        var i = 0;
        while (i < text.Length)
        {
            string next;
            if (Rune.TryGetRuneAt(text, i, out var rune))
            {
                var hidden = Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format
                    or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
                next = hidden ? "?" : rune.ToString();
                i += rune.Utf16SequenceLength;
            }
            else
            {
                next = "?"; // unpaired surrogate
                i++;
            }
            if (clean.Length + next.Length > MaxDisplayLength) return clean.Append("...").ToString();
            clean.Append(next);
        }
        return clean.ToString();
    }

    /// <summary>A skin folder name made from source text: always passes <see cref="IsAllowedSlug"/>.</summary>
    public static string Slug(string? text)
    {
        var slug = new StringBuilder();
        foreach (var c in text ?? "")
        {
            if (char.IsAsciiLetterOrDigit(c)) slug.Append(char.ToLowerInvariant(c));
            else if (c == '_') slug.Append('_');
            else if (slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        }
        var result = Trim(slug.ToString());
        if (result.Length > MaxSlugLength) result = Trim(result[..MaxSlugLength]);
        if (result.Length == 0) return DefaultSlug;
        return DeviceNames.Contains(result) ? DevicePrefix + result : result;
    }

    /// <summary>A valid skin folder name that is not a Windows device name.</summary>
    public static bool IsAllowedSlug(string? slug) => SkinNames.IsFolderName(slug) && !DeviceNames.Contains(slug!);

    private static string Trim(string slug) => slug.Trim('-', '_');
}
