namespace DesktopPet.Core.Shell;

/// <summary>One desktop icon. Identified only by a SHA-256 hex hash of its name (D-17).</summary>
public sealed record IconSnapshot(string NameHash, int X, int Y, bool IsFileSystem);

/// <summary>Point-in-time view of the desktop icon layout.</summary>
public sealed record DesktopSnapshot
{
    public const int MaxIcons = 400;

    public IReadOnlyList<IconSnapshot> Icons { get; init; } = Array.Empty<IconSnapshot>();
    public int SpacingX { get; init; }
    public int SpacingY { get; init; }
    public int DefaultSpacingX { get; init; }
    public int DefaultSpacingY { get; init; }
    public int IconSizePx { get; init; }
    public bool AutoArrange { get; init; }

    /// <summary>Null means the setting could not be read.</summary>
    public bool? SnapToGrid { get; init; }

    public bool IconsHidden { get; init; }

    /// <summary>Builds a snapshot, ignoring icons beyond <see cref="MaxIcons"/>.</summary>
    public static DesktopSnapshot Create(
        IEnumerable<IconSnapshot> icons,
        int spacingX = 0,
        int spacingY = 0,
        int defaultSpacingX = 0,
        int defaultSpacingY = 0,
        int iconSizePx = 0,
        bool autoArrange = false,
        bool? snapToGrid = null,
        bool iconsHidden = false) => new()
    {
        Icons = icons.Take(MaxIcons).ToArray(),
        SpacingX = spacingX,
        SpacingY = spacingY,
        DefaultSpacingX = defaultSpacingX,
        DefaultSpacingY = defaultSpacingY,
        IconSizePx = iconSizePx,
        AutoArrange = autoArrange,
        SnapToGrid = snapToGrid,
        IconsHidden = iconsHidden,
    };
}

public enum ShellFailure { None, NotReady, DeadObject, Timeout, Abandoned, Unsupported, Refused }

public sealed record ShellReadResult(ShellFailure Failure, DesktopSnapshot? Snapshot)
{
    public bool Ok => Failure == ShellFailure.None && Snapshot is not null;
}

public sealed record ShellPositionResult(ShellFailure Failure, PxPoint? Position)
{
    public bool Ok => Failure == ShellFailure.None && Position is not null;
}

public sealed record ShellWriteResult(ShellFailure Failure, PxPoint? ReadBack)
{
    public bool Ok => Failure == ShellFailure.None && ReadBack is not null;
}

/// <summary>Why an icon move is requested. Restore is the safe direction (D-14).</summary>
public enum MovePurpose { Apply, Restore }
