using DesktopPet.Core.Packs;

namespace DesktopPet.PackTool;

/// <summary>A suggested fix for each validator message (D-05). Pure: matches on the message text only.</summary>
public static class FixHints
{
    public const string Generic = "See docs/SKIN-PACKS.md";
    public const string DamagedPng = "Re-export the PNG; the file is damaged or truncated";
    private const string RelativeName = "Use a relative file name inside the pack folder, such as idle.png";

    // Ordered: the first substring found wins. "is not valid JSON" is first because that message quotes parser text.
    private static readonly (string Contains, string Fix)[] Hints =
    {
        ("is not valid JSON", "Fix the JSON syntax in pack.json (check commas, quotes and brackets)"),
        ("PNG could not be fully decoded", DamagedPng),
        ("required animation", "Declare idle, walk and held under animations"),
        ("is not supported (this app reads versions", $"Set schemaVersion to {PackLimits.SupportedSchemaVersion} or {PackLimits.MaxSupportedSchemaVersion}"),
        ("schemaVersion 2 requires", $"Set frameWidth and frameHeight to {PackLimits.V2FrameSize} x {PackLimits.V2FrameSize}, or use schemaVersion 1"),
        ($"must be between 1 and {PackLimits.MaxFrameSize}", $"Use frames of at most {PackLimits.MaxFrameSize} x {PackLimits.MaxFrameSize} pixels"),
        ("must be above 0 and at most", $"Set an fps above 0 and at most {PackLimits.MaxFps}"),
        ("is used for resting", $"Set the fps of resting clips to {PackLimits.MaxRestFps} or lower"),
        ("does not match frameHeight", "Make the PNG height equal frameHeight"),
        ("is not a whole multiple", "Make the strip width a multiple of frameWidth"),
        ("path must not contain '..'", "Use a path inside the pack folder"),
        ("path must not contain ':'", RelativeName),
        ("network (UNC) paths", RelativeName),
        ("path must be relative", RelativeName),
        ("path escapes the pack folder", RelativeName),
        ("path contains a control character", RelativeName),
        ("path is longer than", "Shorten the file name and path"),
        ("links (symlink/junction)", "Replace the link with a real file inside the pack folder"),
        ("file must be a .png", "Export as PNG and use a .png file name"),
        ("pack folder does not exist", "Pass the folder that contains pack.json"),
        ("file is missing", "Check the file name and path"),
        ("is not a PNG image", "Export the image as a real PNG; renaming another format is not enough"),
        ("bytes, exceeds the limit of", $"Make the file smaller (PNG strips up to {PackLimits.MaxFileBytes / 1024} KB, pack.json up to {PackLimits.MaxManifestBytes / 1024} KB)"),
        ("frames exceeds", $"Use fewer frames (at most {PackLimits.MaxFramesPerAnimation} per animation, {PackLimits.MaxV2Frames} in a schemaVersion 2 pack)"),
        ("declared frame data", "Use fewer frames across the pack"),
        ($"exceeds the limit of {PackLimits.MaxSheetWidth}",$"Make the strip at most {PackLimits.MaxSheetWidth} pixels wide"),
        ("variant weight", $"Use a whole number weight from 1 to {PackLimits.MaxVariantWeight}"),
        ("which is not declared", "Declare that animation under animations, or fix the name in variants"),
    };

    public static string For(PackProblem problem)
    {
        foreach (var (contains, fix) in Hints)
            if (problem.Message.Contains(contains, StringComparison.Ordinal))
                return fix;
        return Generic;
    }
}
