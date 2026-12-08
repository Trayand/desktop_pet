using System.Collections.Frozen;

namespace DesktopPet.Core.Packs.Shimeji;

/// <summary>One source action name a target accepts. Approximated: the motion differs from what the target means.</summary>
public sealed record ShimejiSourceMapping(string Name, bool Approximated);

/// <summary>
/// One animation the importer can produce. With <paramref name="Looks"/> every usable source becomes a strip of its
/// own; without it the first usable source wins.
/// </summary>
public sealed record ShimejiTarget(string Name, bool Looks, bool Loop, IReadOnlyList<ShimejiSourceMapping> Sources);

/// <summary>
/// The closed mapping table (D-02, D-11, D-13) as pure data. The order of <see cref="Targets"/> is also the order in
/// which the frame budget is handed out. The stock source names are unverified assumptions; a name that is not listed
/// is reported and never guessed. Pinned by golden/shimeji-mapping.json in the Core tests.
/// </summary>
public static class ShimejiMapping
{
    public const string NoMatch = "no matching action in Desktop Pet";

    private const string CursorBehaviour = "cursor behaviour is app-owned";
    private const string NoCeiling = "no ceiling in this app";
    private const string WallJump = "wall jump not supported by packs";
    private const string OtherWindows = "moving other windows is unsafe";
    private const string Breeding = "breeding is not supported";
    private const string Helper = "internal helper";

    public static readonly IReadOnlyList<ShimejiTarget> Targets = Array.AsReadOnly(new[]
    {
        Looks("idle", true, Exact("Stand"), Exact("Stay")),
        First("walk", true, Exact("Walk")),
        First("held", true, Exact("Dragged"), Exact("Pinched")),
        First("fall", true, Exact("Falling"), Exact("Fall")),
        First("thrown", true, Exact("Thrown")),
        Looks("sit", true, Exact("Sit"), Near("SitWhileDanglingLegs")),
        First("sleep", true, Exact("LieDown"), Exact("Sleep")),
        Looks("run", true, Exact("Run"), Near("Dash")),
        First("jump", false, Exact("Jumping"), Exact("Jump")),
        First("land", false, Near("Bouncing")),
        First("struggle", true, Exact("Resisting")),
        First("grabbed", false, Exact("Pinched")),
        First("climb", true, Exact("ClimbWall"), Exact("HoldOntoWall")),
        First("fidget_look", false, Near("SitAndLookUp")),
        First("fidget_stretch", false, Near("SitAndSpinHead")),
    });

    /// <summary>Source actions that are known and deliberately not imported, with the reason.</summary>
    public static readonly IReadOnlyDictionary<string, string> Dropped = new Dictionary<string, string>
    {
        ["SitAndLookAtMouse"] = CursorBehaviour,
        ["SitAndFaceMouse"] = CursorBehaviour,
        ["ChaseMouse"] = "cursor chase is app-owned",
        ["ClimbCeiling"] = NoCeiling,
        ["GrabCeiling"] = NoCeiling,
        ["JumpFromLeftWall"] = WallJump,
        ["JumpFromRightWall"] = WallJump,
        ["GrabWall"] = WallJump,
        ["ThrowIE"] = OtherWindows,
        ["FallWithIE"] = OtherWindows,
        ["WalkWithIE"] = OtherWindows,
        ["RunWithIE"] = OtherWindows,
        ["SplitIntoTwo"] = Breeding,
        ["PullUpShimeji"] = Breeding,
        ["Look"] = Helper,
        ["Offset"] = Helper,
        ["Crawl"] = "no matching action",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>True when some target accepts this source name, in any case.</summary>
    public static bool IsSource(string name)
        => Targets.Any(t => t.Sources.Any(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)));

    private static ShimejiTarget Looks(string name, bool loop, params ShimejiSourceMapping[] sources)
        => new(name, true, loop, Array.AsReadOnly(sources));

    private static ShimejiTarget First(string name, bool loop, params ShimejiSourceMapping[] sources)
        => new(name, false, loop, Array.AsReadOnly(sources));

    private static ShimejiSourceMapping Exact(string name) => new(name, false);

    private static ShimejiSourceMapping Near(string name) => new(name, true);
}
