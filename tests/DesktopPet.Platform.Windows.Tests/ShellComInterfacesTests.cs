using DesktopPet.Platform.Windows.Shell;
using Shouldly;
using Windows.Win32;
using Windows.Win32.System.SystemServices;
using Windows.Win32.UI.Shell;
using Xunit;
using ComServiceProvider = global::Windows.Win32.System.Com.IServiceProvider;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>
/// Pure checks only: reflection on the CsWin32 projections and constant values. No COM object is created and no shell
/// API is called. GUIDs come from the official Win32 metadata; nothing here is a runtime verification (D-16).
/// </summary>
public class ShellComInterfacesTests
{
    [Fact]
    public void Projected_interface_guids_match_ShellIds()
    {
        typeof(IFolderView2).GUID.ShouldBe(ShellIds.IID_IFolderView2);
        typeof(IFolderView).GUID.ShouldBe(ShellIds.IID_IFolderView);
        typeof(IShellWindows).GUID.ShouldBe(ShellIds.IID_IShellWindows);
        typeof(IShellBrowser).GUID.ShouldBe(ShellIds.IID_IShellBrowser);
        typeof(IShellView).GUID.ShouldBe(ShellIds.IID_IShellView);
        typeof(IShellFolder).GUID.ShouldBe(ShellIds.IID_IShellFolder);
        typeof(ComServiceProvider).GUID.ShouldBe(ShellIds.IID_IServiceProvider);
    }

    [Fact]
    public void Projected_coclass_and_service_ids_match_ShellIds()
    {
        typeof(ShellWindows).GUID.ShouldBe(ShellIds.CLSID_ShellWindows);
        PInvoke.SID_STopLevelBrowser.ShouldBe(ShellIds.SID_STopLevelBrowser);
    }

    [Fact]
    public void Flag_constants_match_metadata_and_research_values()
    {
        ShellIds.SVSI_POSITIONITEM.ShouldBe(0x80u);
        ShellIds.SVSI_NOTAKEFOCUS.ShouldBe(0x40000000u);
        ShellIds.FWF_AUTOARRANGE.ShouldBe(0x1u);
        ShellIds.FWF_SNAPTOGRID.ShouldBe(0x4u);
        ((uint)_SVSIF.SVSI_POSITIONITEM).ShouldBe(ShellIds.SVSI_POSITIONITEM);
        ((uint)_SVSIF.SVSI_NOTAKEFOCUS).ShouldBe(ShellIds.SVSI_NOTAKEFOCUS);
        ((uint)FOLDERFLAGS.FWF_AUTOARRANGE).ShouldBe(ShellIds.FWF_AUTOARRANGE);
        ((uint)FOLDERFLAGS.FWF_SNAPTOGRID).ShouldBe(ShellIds.FWF_SNAPTOGRID);
        ((uint)SFGAO_FLAGS.SFGAO_FILESYSTEM).ShouldBe(ShellIds.SFGAO_FILESYSTEM);
        ((uint)SHGDNF.SHGDN_NORMAL).ShouldBe(ShellIds.SHGDN_NORMAL);
        ((int)ShellWindowTypeConstants.SWC_DESKTOP).ShouldBe(ShellIds.SWC_DESKTOP);
        ((int)ShellWindowFindWindowOptions.SWFO_NEEDDISPATCH).ShouldBe(ShellIds.SWFO_NEEDDISPATCH);
    }

    [Fact]
    public void Interface_lists_obey_the_invariant()
    {
        var used = ShellIds.UsedInterfaces;
        ShellIds.ProjectedInterfaces.Intersect(ShellIds.HandDeclaredInterfaces).ShouldBeEmpty();
        ShellIds.ProjectedInterfaces.Concat(ShellIds.HandDeclaredInterfaces).OrderBy(x => x)
            .ShouldBe(used.OrderBy(x => x));
        ShellIds.UnconfirmedInterfaces.ShouldBe(ShellIds.HandDeclaredInterfaces);
        ShellIds.LayoutsConfirmed.ShouldBe(ShellIds.UnconfirmedInterfaces.Count == 0);
    }

    [Fact]
    public void Evaluate_all_projected_is_confirmed()
    {
        var r = ShellIds.Evaluate(new[] { "A", "B" }, new[] { "A", "B" }, Array.Empty<string>());
        r.LayoutsConfirmed.ShouldBeTrue();
        r.Unconfirmed.ShouldBeEmpty();
    }

    [Fact]
    public void Evaluate_one_hand_declared_is_not_confirmed()
    {
        var r = ShellIds.Evaluate(new[] { "A", "B" }, new[] { "A" }, new[] { "B" });
        r.LayoutsConfirmed.ShouldBeFalse();
        r.Unconfirmed.ShouldBe(new[] { "B" });
    }

    [Fact]
    public void Evaluate_unaccounted_name_fails_closed()
    {
        var r = ShellIds.Evaluate(new[] { "A", "C" }, new[] { "A" }, Array.Empty<string>());
        r.LayoutsConfirmed.ShouldBeFalse();
        r.Unconfirmed.ShouldBe(new[] { "C" });
    }

    [Fact]
    public void Evaluate_empty_used_set_is_not_confirmed()
        => ShellIds.Evaluate(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>())
            .LayoutsConfirmed.ShouldBeFalse();
}
