namespace DesktopPet.Core.Packs;

/// <summary>A single validation problem. Path is the pack-relative file or "pack.json".</summary>
public sealed record PackProblem(string Path, string Message)
{
    public override string ToString() => $"{Path}: {Message}";
}
