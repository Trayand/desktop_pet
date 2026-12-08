namespace DesktopPet.Core.Packs;

/// <summary>Closed set of logical action names a v2 pack may attach variants to (D-23).</summary>
public static class ActionNames
{
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        "idle", "walk", "run", "sit", "sleep", "jump", "jump_ant", "land", "land_hard", "fall",
        "thrown", "grabbed", "dangling", "struggle", "held", "turn",
        "fidget_look", "fidget_yawn", "fidget_stretch", "fidget_tail",
        "happy", "annoyed", "nap", "eat", "climb",
    };

    public static bool IsAction(string? name) => name is not null && All.Contains(name);

    /// <summary>Rest-class actions are capped at <see cref="PackLimits.MaxRestFps"/> fps (D-18).</summary>
    public static bool IsRestClass(string? action) =>
        action is not null
        && (action is "idle" or "sit" or "sleep" or "nap" || (action.StartsWith("fidget_", StringComparison.Ordinal) && All.Contains(action)));
}

/// <summary>Closed set of emotion strings used by variants (exact lowercase).</summary>
public static class EmotionNames
{
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        "neutral", "happy", "sad", "sleepy", "excited", "grumpy", "scared", "curious", "lonely",
    };

    public static bool IsEmotion(string? name) => name is not null && All.Contains(name);
}
