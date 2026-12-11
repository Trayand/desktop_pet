using DesktopPet.Core.Prank;

namespace DesktopPet.Core.Settings;

/// <summary>Icons restored vs. icons the move recorded (maps from the restore outcome).</summary>
public readonly record struct RestoreCounts(int Restored, int Total);

/// <summary>
/// Locked prank copy (D-09, D-10, D-06). Static strings plus counts and the hotkey text only; never icon
/// names, window titles or user input (D-17).
/// </summary>
public static class PrankCopy
{
    public const string TurnOn = "Turn on";
    public const string NotNow = "Not now";

    public static string Label(PrankKind kind) => kind switch
    {
        PrankKind.Icons => "Move desktop icons (opt-in)",
        PrankKind.Cursor => "Grab the cursor briefly (opt-in)",
        _ => "Nudge windows (opt-in)",
    };

    public static string ConsentTitle(PrankKind kind) => kind switch
    {
        PrankKind.Icons => "Let me move your desktop icons?",
        PrankKind.Cursor => "Let me grab your cursor?",
        _ => "Let me nudge your windows?",
    };

    public static IReadOnlyList<string> ConsentBullets(PrankKind kind, string? panicComboText)
    {
        var does = kind switch
        {
            PrankKind.Icons => "I will sometimes slide your desktop icons around a little.",
            PrankKind.Cursor => "I will sometimes walk up to your mouse cursor, grab it in my mouth and carry it a short way.",
            _ => "I will sometimes nudge an open window a short way.",
        };
        var undo = kind switch
        {
            PrankKind.Icons => "It is reversible: I put every icon back where it was.",
            PrankKind.Cursor => "It is reversible: I let go after a moment, and moving the mouse or pressing any key takes it back at once.",
            _ => "It is reversible: I put the window back where it was.",
        };
        var off = string.IsNullOrWhiteSpace(panicComboText)
            ? "Turn it off any time with this toggle in Settings, or use the panic hotkey set in Settings."
            : $"Turn it off any time with this toggle in Settings, or press {panicComboText} to stop me at once.";
        return new[] { does, undo, off };
    }

    public static string RestoreMessage(RestoreCounts counts)
    {
        if (counts.Total <= 0) return "No icon moves to undo.";
        if (counts.Restored >= counts.Total) return $"Restored {counts.Restored} icons.";
        return $"Restored {counts.Restored} of {counts.Total}. I left some alone because you moved them.";
    }

    public const string RestorePending = "Some icons are not back yet. I will keep trying.";
    public const string JournalRejected = "I could not read my icon undo file, so I left it alone.";

    /// <summary>Balloon text for a coordinator notice. Counts only, never names (D-17).</summary>
    public static string NoticeText(PrankNotice n) => n.Kind switch
    {
        PrankNoticeKind.StartupRestored => RestoreMessage(n.Counts),
        PrankNoticeKind.StartupRestorePending => RestorePending,
        _ => JournalRejected,
    };
}
