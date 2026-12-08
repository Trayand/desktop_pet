namespace DesktopPet.Core.Packs;

/// <summary>A validated pack. FrameCounts come from the validator so playback never re-reads PNG headers.</summary>
public sealed record LoadedPack(
    string RootDir,
    string Name,
    PackManifest Manifest,
    bool IsBuiltIn,
    IReadOnlyDictionary<string, int> FrameCounts)
{
    /// <summary>D-07: unknown animation names fall back to idle.</summary>
    public string ResolveAnimation(string name) =>
        Manifest.Animations.ContainsKey(name) ? name : PackLimits.FallbackAnimation;
}
