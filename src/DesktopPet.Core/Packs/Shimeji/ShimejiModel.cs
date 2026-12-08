namespace DesktopPet.Core.Packs.Shimeji;

// Data read from Shimeji-format XML. Conditions and Java classes are only booleans and counts (D-10): no expression
// text and no class name is kept. Names, types and image references are untrusted source text.

/// <summary>One pose. A null member was missing or unusable in the source (D-08).</summary>
public sealed record ShimejiPose(string? Image, int? AnchorX, int? AnchorY, int? DurationTicks);

public sealed record ShimejiAnimation(bool HasCondition, IReadOnlyList<ShimejiPose> Poses);

public sealed record ShimejiAction(
    string Name,
    string Type,
    bool HasCondition,
    bool HasJavaClass,
    IReadOnlyList<ShimejiAnimation> Animations);

public sealed record ShimejiBehavior(string Name, int? Frequency, bool HasCondition, int NextCount);

public sealed record ShimejiActions(IReadOnlyList<ShimejiAction> Actions, int ExpressionCount, int DuplicateNames);

public sealed record ShimejiBehaviors(IReadOnlyList<ShimejiBehavior> Behaviors, int ExpressionCount);

/// <summary>Result of a read: either a value or a short error that never contains source text.</summary>
public sealed record ShimejiRead<T>(T? Value, string? Error);
