using DesktopPet.Core;
using DesktopPet.Core.Multi;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Plan 11-09 (D-13, D-25, D-36): panic and user hide fan out inside Conceal and ShowPet; the panic trigger fires once.</summary>
public sealed class GateFanOutGuardTests
{
    private static string Controller() => PetSources.Controller();

    private static string AppFile(string name) =>
        File.ReadAllText(Path.Combine(PetSources.FindRepoRoot(), "src", "DesktopPet.App", name));

    private static string Body(string text, string signature)
    {
        var at = text.IndexOf(signature, StringComparison.Ordinal);
        at.ShouldBeGreaterThanOrEqualTo(0, "missing " + signature);
        var open = text.IndexOf('{', at);
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}' && --depth == 0) return text.Substring(open + 1, i - open - 1);
        }
        throw new InvalidOperationException("unbalanced braces after " + signature);
    }

    private static int Count(string text, string token)
    {
        var n = 0;
        for (var at = text.IndexOf(token, StringComparison.Ordinal); at >= 0; at = text.IndexOf(token, at + token.Length, StringComparison.Ordinal)) n++;
        return n;
    }

    [Fact]
    public void Panic_trigger_fires_once_inside_Conceal_before_any_hide_work()
    {
        var u = Controller();
        Count(u, "_prank.OnPanic(").ShouldBe(1);
        var body = Body(u, "public void Conceal(HideReason reason)");
        var panic = body.IndexOf("_prank.OnPanic(", StringComparison.Ordinal);
        panic.ShouldBeGreaterThanOrEqualTo(0);
        var latch = body.IndexOf("_conceal.ConcealAll(reason)", StringComparison.Ordinal);
        latch.ShouldBeGreaterThanOrEqualTo(0);
        latch.ShouldBeLessThan(panic);
        body.Substring(latch, panic - latch).ShouldContain("first");
        panic.ShouldBeLessThan(body.IndexOf("AbortIconPlay(", StringComparison.Ordinal));
        body.IndexOf("AbortIconPlay(", StringComparison.Ordinal).ShouldBeLessThan(body.IndexOf("_vis.Set(reason", StringComparison.Ordinal));
        body.ShouldContain("reason == HideReason.Panic && first");
    }

    [Fact]
    public void Conceal_loops_every_pet_and_hides_props_and_bubbles()
    {
        var body = Body(Controller(), "public void Conceal(HideReason reason)");
        body.ShouldContain("foreach (var p in _pets)");
        body.ShouldContain("p._vis.Set(reason, true)");
        body.ShouldContain("p.EnterHidden(");
        body.ShouldContain("_props?.SetConcealed(true)");
        body.ShouldContain("_fx.HideAll(silentQuitAbort: true)");
        body.IndexOf("_props?.SetConcealed(true)", StringComparison.Ordinal).ShouldBeGreaterThan(body.IndexOf("_vis.Set(reason", StringComparison.Ordinal));
    }

    [Fact]
    public void ShowPet_loops_every_pet_with_one_ExitHidden_and_clears_the_latch()
    {
        var body = Body(Controller(), "public void ShowPet()");
        body.ShouldContain("foreach (var p in");
        body.ShouldContain("_conceal.Clear()");
        body.ShouldContain("ClearConcealment()");
        Count(body, "ExitHidden(").ShouldBe(1);
    }

    [Fact]
    public void Hotkey_and_tray_paths_are_unchanged_and_there_is_no_ConcealAll_or_ShowAll_on_the_controller()
    {
        var app = AppFile("App.axaml.cs");
        app.ShouldContain("Conceal(HideReason.Panic)");
        app.ShouldContain("Conceal(HideReason.UserHide)");
        app.ShouldContain("ShowPet()");
        app.ShouldNotContain("ConcealAll(");
        AppFile("SettingsHost.cs").ShouldContain("_pet()?.ShowPet()");
        var u = Controller();
        u.ShouldNotContain("void ConcealAll(");
        u.ShouldNotContain("void ShowAll(");
        u.ShouldNotContain("bool ConcealAll(");
        Count(u, "ExitHidden(").ShouldBe(3, "two call sites plus the PetInstance definition");
        Count(u, "_window.SetVisible(true)").ShouldBe(2);
    }

    [Fact]
    public void ApplyConcealToNewPet_exists_reads_the_latch_and_never_shows_a_window()
    {
        var body = Body(Controller(), "internal void ApplyConcealToNewPet(PetInstance pet)");
        body.ShouldContain("ShouldStartHidden");
        body.ShouldContain("EnterHidden(");
        body.ShouldNotContain("ExitHidden(");
        body.ShouldNotContain("SetVisible(true)");
    }

    [Fact]
    public void Latch_starts_a_new_pet_hidden_while_panic_or_user_hide_is_active_until_cleared()
    {
        var l = new ConcealLatch();
        l.ShouldStartHidden.ShouldBeFalse();
        l.ConcealAll(HideReason.UserHide).ShouldBeTrue();
        l.ShouldStartHidden.ShouldBeTrue();
        l.Clear();
        l.ShouldStartHidden.ShouldBeFalse();
        l.ConcealAll(HideReason.Panic).ShouldBeTrue();
        l.ConcealAll(HideReason.Panic).ShouldBeFalse();
        l.PanicTriggerCount.ShouldBe(1);
        l.ShouldStartHidden.ShouldBeTrue();
    }

    [Fact]
    public void Prank_inputs_use_the_picker_and_not_Primary_for_the_cursor_target_and_monitor_work()
    {
        var u = Controller();
        u.ShouldContain("PetPicker.PrankActor(");
        Body(u, "private PxRect? PetMonitorWork()").ShouldNotContain("Primary._");
        Body(u, "private PxPoint? PrankPetPoint()").ShouldNotContain("Primary._");
        u.ShouldContain("PetCursorTarget: PrankPetPoint");
        u.ShouldContain("PetMonitorWork: PetMonitorWork");
        Count(u, "_prank.Start(").ShouldBe(1);
    }

    [Fact]
    public void Pranks_default_stays_off()
    {
        new DesktopPet.Core.Persistence.PrankSettings().Icons.ShouldBeFalse();
        new DesktopPet.Core.Persistence.PrankSettings().Cursor.ShouldBeFalse();
        new DesktopPet.Core.Persistence.PrankSettings().Windows.ShouldBeFalse();
    }
}
