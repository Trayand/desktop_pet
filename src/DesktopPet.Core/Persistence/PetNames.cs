using System.Globalization;
using System.Text;

namespace DesktopPet.Core.Persistence;

/// <summary>Pet display-name sanitising (D-06). Duplicates are allowed; identity is the integer id.</summary>
public static class PetNames
{
    public static string Default(int number) => "Pet " + number.ToString(CultureInfo.InvariantCulture);

    /// <summary>Strips control characters and line breaks, trims, caps at 24 chars without splitting a surrogate pair; empty gives "Pet N".</summary>
    public static string Sanitize(string? raw, int number)
    {
        if (string.IsNullOrEmpty(raw)) return Default(number);
        var sb = new StringBuilder(raw.Length);
        foreach (var c in raw)
        {
            if (char.IsControl(c) || (int)c is 0x2028 or 0x2029) continue;
            sb.Append(c);
        }
        var s = sb.ToString().Trim();
        if (s.Length > PetLimits.MaxNameLength)
        {
            var cut = PetLimits.MaxNameLength;
            if (char.IsHighSurrogate(s[cut - 1])) cut--;
            s = s.Substring(0, cut).TrimEnd();
        }
        return s.Length == 0 ? Default(number) : s;
    }
}
