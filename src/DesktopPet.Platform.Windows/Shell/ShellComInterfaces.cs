namespace DesktopPet.Platform.Windows.Shell;

/// <summary>
/// Shell COM identifiers and flag values for the desktop-icon features (Phase 7).
/// GUIDs come from the official Win32 metadata (Windows SDK headers are not installed on this PC); NOT verified at
/// runtime on this PC (D-16). Any failure to obtain an interface makes icon features Unsupported (fail-closed).
/// <para>
/// The interfaces themselves are NOT declared here: every one of them is projected by CsWin32 from the official
/// metadata (names in NativeMethods.txt), so their GUIDs and vtable order are generated, never hand typed
/// (B-1). Only an interface that failed to project would be hand-declared in this file with GeneratedComInterface
/// and listed in <see cref="HandDeclaredInterfaces"/> (UNCONFIRMED LAYOUT, fail-closed). On this build the
/// hand-declared set is empty.
/// </para>
/// <para>
/// DesktopShell.cs (the shell adapter) is one of the only two files allowed to name SelectAndPositionItems; this file
/// declares nothing that writes.
/// </para>
/// </summary>
internal static class ShellIds
{
    // GUIDs: official Win32 metadata (matching generated projections are compared in ShellComInterfacesTests).
    internal static readonly Guid IID_IFolderView2 = new("1AF3A467-214F-4298-908E-06B03E0B39F9");
    internal static readonly Guid IID_IFolderView = new("CDE725B0-CCC9-4519-917E-325D72FAB4CE");
    internal static readonly Guid IID_IShellWindows = new("85CB6900-4D95-11CF-960C-0080C7F4EE85");
    internal static readonly Guid CLSID_ShellWindows = new("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
    internal static readonly Guid IID_IShellBrowser = new("000214E2-0000-0000-C000-000000000046");
    internal static readonly Guid IID_IShellView = new("000214E3-0000-0000-C000-000000000046");
    internal static readonly Guid IID_IShellFolder = new("000214E6-0000-0000-C000-000000000046");
    internal static readonly Guid IID_IServiceProvider = new("6D5140C1-7436-11CE-8034-00AA006009FA");
    internal static readonly Guid SID_STopLevelBrowser = new("4C96BE40-915C-11CF-99D3-00AA004AE837");

    // Flag values (official metadata; no SVSI_SELECT here, D-17).
    internal const uint SFGAO_FILESYSTEM = 0x40000000;
    internal const uint SHGDN_NORMAL = 0;
    internal const int SWC_DESKTOP = 8;
    internal const int SWFO_NEEDDISPATCH = 1;
    internal const uint SVSI_POSITIONITEM = 0x80;
    internal const uint SVSI_NOTAKEFOCUS = 0x40000000;
    internal const uint FWF_AUTOARRANGE = 0x1;
    internal const uint FWF_SNAPTOGRID = 0x4;

    /// <summary>Every shell COM interface the Phase 7 adapter uses.</summary>
    internal static readonly IReadOnlyList<string> UsedInterfaces = new[]
    {
        "IShellWindows", "IServiceProvider", "IShellBrowser", "IShellView", "IShellFolder", "IFolderView", "IFolderView2",
    };

    /// <summary>Used interfaces that CsWin32 projected from the official metadata (CONFIRMED-by-metadata).</summary>
    internal static readonly IReadOnlyList<string> ProjectedInterfaces = new[]
    {
        "IShellWindows", "IServiceProvider", "IShellBrowser", "IShellView", "IShellFolder", "IFolderView", "IFolderView2",
    };

    /// <summary>Used interfaces that had to be hand-declared (each is UNCONFIRMED LAYOUT). Empty on this build.</summary>
    internal static readonly IReadOnlyList<string> HandDeclaredInterfaces = Array.Empty<string>();

    /// <summary>Equals <see cref="HandDeclaredInterfaces"/> (plus anything unaccounted for).</summary>
    internal static readonly IReadOnlyList<string> UnconfirmedInterfaces =
        Evaluate(UsedInterfaces, ProjectedInterfaces, HandDeclaredInterfaces).Unconfirmed;

    /// <summary>
    /// True only when every used interface is metadata-projected. False (fail-closed) when any used interface is
    /// UNCONFIRMED. Never inferred from SDK headers being absent. 07-10 keeps the COM source disabled when false.
    /// </summary>
    internal static readonly bool LayoutsConfirmed =
        Evaluate(UsedInterfaces, ProjectedInterfaces, HandDeclaredInterfaces).LayoutsConfirmed;

    internal readonly record struct LayoutEvaluation(bool LayoutsConfirmed, IReadOnlyList<string> Unconfirmed);

    /// <summary>
    /// Pure rule: a used name is confirmed only if it is projected and not hand-declared. Hand-declared names and names
    /// in neither list are unconfirmed. An empty used set is not confirmed (nothing was built).
    /// </summary>
    internal static LayoutEvaluation Evaluate(
        IReadOnlyList<string> used, IReadOnlyList<string> projected, IReadOnlyList<string> handDeclared)
    {
        var unconfirmed = new List<string>();
        foreach (var name in used)
        {
            var isHand = handDeclared.Contains(name);
            var isProjected = projected.Contains(name);
            if (isHand || !isProjected) unconfirmed.Add(name);
        }
        return new LayoutEvaluation(used.Count > 0 && unconfirmed.Count == 0, unconfirmed);
    }
}
