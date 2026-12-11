namespace DesktopPet.Core.Prank;

/// <summary>
/// Per-prank "verified on this PC" flags (D-14). The owner enabled all three on 2026-12-11, knowing the
/// on-PC spike checks were never run. Each prank is still gated by its per-kind consent (Ack), the panic
/// hotkey, and the pause, fullscreen, lock and idle rules. Nothing in the pipeline (code, settings, tests,
/// scripts) may change them (D-16); a source-scan test fails if any is assigned outside this file.
/// </summary>
public static class PrankVerification
{
    public const bool IconsVerified = true;
    public const bool CursorVerified = true;
    public const bool WindowsVerified = true;

    public static bool IsVerified(PrankKind kind) => kind switch
    {
        PrankKind.Icons => IconsVerified,
        PrankKind.Cursor => CursorVerified,
        PrankKind.Windows => WindowsVerified,
        _ => false,
    };
}
