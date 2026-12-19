namespace DesktopPet.Core.Packs;

public static class PackLimits
{
    /// <summary>D-08: max frame width/height in pixels.</summary>
    public const int MaxFrameSize = 128;
    /// <summary>D-08: max sheet width in pixels.</summary>
    public const int MaxSheetWidth = 2048;
    /// <summary>D-08: max PNG file size in bytes.</summary>
    public const int MaxFileBytes = 1024 * 1024;
    /// <summary>D-08: max frames per animation.</summary>
    public const int MaxFramesPerAnimation = 32;
    /// <summary>T-02-04: max pack.json size in bytes.</summary>
    public const int MaxManifestBytes = 64 * 1024;
    /// <summary>T-02-06: max animations per pack. 34: the 32 cat strips plus fly and glide (ADR 0023).</summary>
    public const int MaxAnimations = 34;
    /// <summary>D-03: max fps.</summary>
    public const int MaxFps = 60;
    /// <summary>D-04: only schema version accepted.</summary>
    public const int SupportedSchemaVersion = 1;
    /// <summary>D-31: highest schema version accepted (versions 1..this).</summary>
    public const int MaxSupportedSchemaVersion = 2;
    /// <summary>D-05: max variants per action (v2).</summary>
    public const int MaxVariantsPerAction = 12;
    /// <summary>D-05: max variant entries in a whole pack (v2).</summary>
    public const int MaxVariantEntries = 64;
    /// <summary>D-05: max variant weight (v2); min is 1.</summary>
    public const int MaxVariantWeight = 100;
    /// <summary>D-18: max fps for rest-class clips (v2).</summary>
    public const int MaxRestFps = 12;
    /// <summary>D-17: max unique frames in a v2 pack.</summary>
    public const int MaxV2Frames = 384;
    /// <summary>D-17: max declared decoded bytes (frameWidth*frameHeight*4*unique frames) in a v2 pack.</summary>
    public const int MaxV2DeclaredBytes = 24 * 1024 * 1024;
    /// <summary>D-11: v2 frame width and height.</summary>
    public const int V2FrameSize = 64;
    /// <summary>D-05: animations every pack must declare.</summary>
    public static readonly string[] RequiredAnimations = { "idle", "walk", "held" };
    /// <summary>D-07: animation used when a requested name is not declared.</summary>
    public const string FallbackAnimation = "idle";
}
