namespace DesktopPet.Core.Prank;

/// <summary>
/// Per-prank "verified on this PC" flags (D-14). Each is flipped ONLY by a human, by editing this file
/// after running the spike scripts on a safe account. Nothing in the pipeline (code, settings, tests,
/// scripts) may change them (D-16); a source-scan test fails if any is true or assigned elsewhere.
/// </summary>
public static class PrankVerification
{
    public const bool IconsVerified = false;
    public const bool CursorVerified = false;
    public const bool WindowsVerified = false;

    public static bool IsVerified(PrankKind kind) => kind switch
    {
        PrankKind.Icons => IconsVerified,
        PrankKind.Cursor => CursorVerified,
        PrankKind.Windows => WindowsVerified,
        _ => false,
    };
}
