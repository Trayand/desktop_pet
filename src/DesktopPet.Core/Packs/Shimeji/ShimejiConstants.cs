namespace DesktopPet.Core.Packs.Shimeji;

/// <summary>Limits and defaults for importing a Shimeji-format folder (D-08, D-09).</summary>
public static class ShimejiConstants
{
    /// <summary>Max bytes per XML file.</summary>
    public const int MaxXmlBytes = 256 * 1024;
    /// <summary>Max element nesting depth (the root is depth 1).</summary>
    public const int MaxXmlDepth = 32;
    /// <summary>Max elements per XML file.</summary>
    public const int MaxXmlElements = 20000;
    /// <summary>Max PNG files per source folder.</summary>
    public const int MaxPngFiles = 128;
    /// <summary>Max bytes per source PNG.</summary>
    public const int MaxPngBytes = 1024 * 1024;
    /// <summary>Max width and height of a source PNG.</summary>
    public const int MaxPngSide = 128;
    /// <summary>Length of one source tick in milliseconds unless overridden.</summary>
    public const int DefaultTickMs = 40;
    /// <summary>Lowest accepted tick length.</summary>
    public const int MinTickMs = 1;
    /// <summary>Highest accepted tick length.</summary>
    public const int MaxTickMs = 1000;
    /// <summary>Pose duration used when the source gives none.</summary>
    public const int DefaultDurationTicks = 5;
    /// <summary>Longer pose durations are clamped to this.</summary>
    public const int MaxDurationTicks = 10000;
    /// <summary>Source art is taken to face left unless overridden.</summary>
    public const bool SourceFacesLeft = true;
    /// <summary>Output frame width and height (schema v2).</summary>
    public const int OutputFrameSize = PackLimits.V2FrameSize;
    /// <summary>Alpha at or above this becomes opaque, below it transparent.</summary>
    public const int AlphaThreshold = 128;
}
