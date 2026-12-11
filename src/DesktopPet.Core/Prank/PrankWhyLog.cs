namespace DesktopPet.Core.Prank;

/// <summary>
/// Throttle for the prank "why" log: returns a line only when a kind's explanation changes (at most one line per
/// change, none for an unchanged reason). Pure; the caller writes the line.
/// </summary>
public sealed class PrankWhyLog
{
    private readonly string[] _last = { "", "", "" };

    public string? Next(PrankKind kind, string why)
    {
        var i = (int)kind;
        if (i < 0 || i >= _last.Length || string.IsNullOrEmpty(why) || why == _last[i]) return null;
        _last[i] = why;
        return "Prank " + kind.ToString().ToLowerInvariant() + ": " + why;
    }
}
