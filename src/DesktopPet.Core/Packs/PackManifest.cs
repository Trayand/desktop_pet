namespace DesktopPet.Core.Packs;

/// <summary>One animation: a horizontal strip PNG (D-01) with playback rate (D-03).</summary>
public sealed record AnimationDef(string File, double Fps, bool Loop = true);

/// <summary>
/// v2 variant: names a declared animation (never a path), an emotion string and an integer weight 1..100.
/// Absent emotion means "neutral", absent weight means 1.
/// </summary>
public sealed record VariantDef(string Animation, string Emotion = "neutral", int Weight = 1);

/// <summary>
/// Pack manifest (pack.json). Frame size is declared once at pack level (D-02); FacesLeft per D-06.
/// Variants (schema version 2 only) maps a logical action name to its weighted animation variants.
/// </summary>
public sealed record PackManifest(
    int SchemaVersion,
    int FrameWidth,
    int FrameHeight,
    Dictionary<string, AnimationDef> Animations,
    bool FacesLeft = false,
    string? Name = null,
    Dictionary<string, List<VariantDef>>? Variants = null);
