namespace DesktopPet.Core.Packs.Shimeji;

/// <summary>
/// Allow-list of the image files the caller enumerated, as folder-relative names (D-09). A source reference resolves only
/// when it passes the validator's path rules and matches one of them. Pure string logic; no file access.
/// </summary>
public sealed class ShimejiImageIndex
{
    private readonly Dictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase);

    public ShimejiImageIndex(IEnumerable<string> relativeNames)
    {
        foreach (var relative in relativeNames)
        {
            var normal = Normalise(relative);
            _names.TryAdd(normal, normal);
        }
    }

    /// <summary>
    /// On success <paramref name="name"/> is the enumerated name with '/' separators; otherwise
    /// <paramref name="problem"/> says why the reference was refused.
    /// </summary>
    public bool TryResolve(string reference, out string name, out string problem)
    {
        name = "";
        // Source references are conventionally written with one leading slash; exactly one is removed before checking.
        var rel = reference.StartsWith('/') ? reference[1..] : reference;
        if (PackPathRules.RelativePngProblem(rel) is { } pathProblem)
        {
            problem = pathProblem;
            return false;
        }
        if (!_names.TryGetValue(Normalise(rel), out var found))
        {
            problem = "no matching image file in the pack folder";
            return false;
        }
        name = found;
        problem = "";
        return true;
    }

    private static string Normalise(string relative) => relative.Replace('\\', '/');
}
