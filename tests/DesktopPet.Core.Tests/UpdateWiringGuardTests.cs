using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 08-09 source guards: uninstall hook body (D-15), single writer for update fields (B1), UpdateService
/// scheduler off the render loop (D-19), App quit/start wiring (D-04). Token presence and relative order only.
/// </summary>
public class UpdateWiringGuardTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("DesktopPet.sln not found above " + AppContext.BaseDirectory);
    }

    private static string AppFile(string name) =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "src", "DesktopPet.App", name));

    private static int At(string s, string t) => s.IndexOf(t, StringComparison.Ordinal);

    private static int After(string s, string t, int from)
    {
        var i = s.IndexOf(t, Math.Max(0, from), StringComparison.Ordinal);
        i.ShouldBeGreaterThanOrEqualTo(0, "missing after offset " + from + ": " + t);
        return i;
    }

    // ---- Task 1: uninstall hook ----

    private static string HookBody()
    {
        var s = AppFile("Program.cs");
        var a = At(s, "OnBeforeUninstallFastCallback");
        a.ShouldBeGreaterThanOrEqualTo(0);
        var b = At(s, ".Run();");
        b.ShouldBeGreaterThan(a);
        return s.Substring(a, b - a);
    }

    [Fact]
    public void Hook_runs_info_log_then_autostart_then_approved_then_data_cleanup_in_order()
    {
        var h = HookBody();
        var info = After(h, "LocalLog.Default.Write(\"INFO\"", 0);
        var remove = After(h, "RunKeyAutostart.ForCurrentUser().Remove()", info);
        var approved = After(h, "RemoveApprovedEntry()", remove);
        var cleanup = After(h, "UninstallCleanup.Run(AppPaths.DataRoot)", approved);
        (info < remove && remove < approved && approved < cleanup).ShouldBeTrue();
    }

    [Fact]
    public void Hook_steps_are_each_isolated_by_try_catch()
    {
        var h = HookBody();
        Regex.Matches(h, @"\btry\b").Count.ShouldBeGreaterThanOrEqualTo(3);
        Regex.Matches(h, @"\bcatch\b").Count.ShouldBeGreaterThanOrEqualTo(3);
        var cleanup = At(h, "UninstallCleanup.Run");
        var tryBefore = h.LastIndexOf("try", cleanup, StringComparison.Ordinal);
        tryBefore.ShouldBeGreaterThanOrEqualTo(0);
        h.IndexOf("catch", cleanup, StringComparison.Ordinal).ShouldBeGreaterThan(cleanup);
    }

    [Theory]
    [InlineData("Dispatcher")]
    [InlineData("Avalonia")]
    [InlineData("await")]
    [InlineData("Task.Run")]
    [InlineData("Http")]
    [InlineData("Thread.Sleep")]
    public void Hook_has_no_ui_network_or_async_tokens(string token)
    {
        HookBody().Contains(token, StringComparison.Ordinal).ShouldBeFalse(token);
    }

    [Fact]
    public void Hook_does_not_log_after_data_cleanup()
    {
        var h = HookBody();
        var cleanup = At(h, "UninstallCleanup.Run(AppPaths.DataRoot)");
        cleanup.ShouldBeGreaterThanOrEqualTo(0);
        h.IndexOf("LocalLog.Default.Write", cleanup, StringComparison.Ordinal).ShouldBe(-1);
    }

    // ---- Task 2: PetController single writer (B1) ----

    private static string BuildStateBody(string pc)
    {
        var a = At(pc, "private PetStateFile BuildState(");
        a.ShouldBeGreaterThanOrEqualTo(0);
        var b = At(pc[a..], "\n    }\n");
        b.ShouldBeGreaterThan(0);
        return pc.Substring(a, b);
    }

    [Fact]
    public void PetController_declares_overlay_initialised_from_loaded_state_after_snapshot()
    {
        var pc = PetSources.Controller();
        Regex.IsMatch(pc, @"public\s+(?:DesktopPet\.Core\.Update\.)?UpdateStateOverlay\s+UpdateState\b").ShouldBeTrue();
        var snap = At(pc, "_loadedState = state;");
        var init = At(pc, "UpdateState = new");
        snap.ShouldBeGreaterThanOrEqualTo(0);
        init.ShouldBeGreaterThan(snap);
        pc.Substring(init, 200).ShouldContain("state.SkippedUpdateVersion");
        pc.Substring(init, 200).ShouldContain("state.LastNotifiedVersion");
        // before the first possible save (first SaveNeedsOnly call site)
        init.ShouldBeLessThan(At(pc, "SaveNeedsOnly();"));
    }

    [Fact]
    public void BuildState_applies_overlay_and_assigns_no_update_fields_itself()
    {
        var body = BuildStateBody(PetSources.Controller());
        Regex.IsMatch(body, @"return\s+UpdateState\.Apply\(\s*baseState with").ShouldBeTrue();
        body.ShouldNotContain("SkippedUpdateVersion");
        body.ShouldNotContain("LastNotifiedVersion");
        Regex.Matches(PetSources.Controller(), @"UpdateState\.Apply").Count.ShouldBe(1);
    }

    [Fact]
    public void PersistUpdateState_posts_SaveNeedsOnly_to_the_ui_thread()
    {
        var pc = PetSources.Controller();
        Regex.IsMatch(pc, @"public\s+void\s+PersistUpdateState\(\)\s*=>\s*Dispatcher\.UIThread\.Post\(SaveNeedsOnly\)").ShouldBeTrue();
    }

    [Fact]
    public void PetController_has_no_UpdateService_reference_and_only_one_state_store()
    {
        var pc = PetSources.Controller();
        pc.ShouldNotContain("UpdateService");
        Regex.Matches(pc, @"new StateStore\(").Count.ShouldBe(1);
    }

    [Fact]
    public void App_project_has_no_new_StateStore_writers_beyond_the_existing_ones()
    {
        var dir = Path.Combine(FindRepoRoot(), "src", "DesktopPet.App");
        foreach (var f in Directory.EnumerateFiles(dir, "*.cs", SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileName(f);
            if (PetSources.IsControllerFile(name) || name == "App.axaml.cs") continue;
            File.ReadAllText(f).ShouldNotContain("StateStore", customMessage: name);
        }
    }

    // ---- Task 3: UpdateService scheduler ----

    [Fact]
    public void UpdateService_uses_PeriodicTimer_and_startup_delay_on_the_thread_pool()
    {
        var s = AppFile("UpdateService.cs");
        s.ShouldContain("PeriodicTimer");
        s.ShouldContain("UpdateCadence.StartupDelay");
        s.ShouldContain("Task.Run");
        foreach (var t in new[] { "LoopHost", "DispatcherTimer", "Dispatcher.", "Thread.Sleep" })
            s.ShouldNotContain(t);
    }

    [Fact]
    public void UpdateService_never_touches_the_state_store()
    {
        var s = AppFile("UpdateService.cs");
        s.ShouldNotContain("StateStore");
        s.ShouldNotContain("SaveState");
    }

    [Fact]
    public void UpdateService_implements_IUpdateControl_and_dispose_cancels_the_loop()
    {
        var s = AppFile("UpdateService.cs");
        s.ShouldContain("IUpdateControl");
        s.ShouldContain("IDisposable");
        var d = At(s, "public void Dispose()");
        d.ShouldBeGreaterThanOrEqualTo(0);
        s.Substring(d, 250).ShouldContain("_cts.Cancel()");
    }

    [Fact]
    public void Render_loop_baseline_is_unchanged()
    {
        // Baseline recorded 2026-11-06 (PetController.cs ~375 and ~668/697/796/856): exactly 1 LoopHost and 4 Schedule sites.
        const int LoopHostCount = 1;
        const int ScheduleCount = 4;
        int loopHost = 0, schedule = 0;
        var src = Path.Combine(FindRepoRoot(), "src");
        foreach (var f in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            var sep = Path.DirectorySeparatorChar;
            if (f.Contains(sep + "obj" + sep) || f.Contains(sep + "bin" + sep)) continue;
            var t = File.ReadAllText(f);
            loopHost += Regex.Matches(t, Regex.Escape("new LoopHost(")).Count;
            schedule += Regex.Matches(t, Regex.Escape("_loop.Schedule(")).Count;
        }
        loopHost.ShouldBe(LoopHostCount);
        schedule.ShouldBe(ScheduleCount);
    }

    // ---- Task 4: App integration ----

    private static string QuitBody(string app)
    {
        var a = At(app, "private void Quit(string reason)");
        a.ShouldBeGreaterThanOrEqualTo(0);
        var b = At(app[a..], "\n    }\n");
        b.ShouldBeGreaterThan(0);
        return app.Substring(a, b);
    }

    [Fact]
    public void Quit_applies_update_after_tray_dispose_and_before_shutdown()
    {
        var q = QuitBody(AppFile("App.axaml.cs"));
        var tray = At(q, "_tray?.Dispose()");
        var apply = At(q, "ApplyOnQuit()");
        var shutdown = At(q, "Shutdown()");
        tray.ShouldBeGreaterThanOrEqualTo(0);
        apply.ShouldBeGreaterThan(tray);
        shutdown.ShouldBeGreaterThan(apply);
        var tryAt = q.LastIndexOf("try", apply, StringComparison.Ordinal);
        q.Substring(tryAt, apply - tryAt).ShouldNotContain("\n");
        q.IndexOf("catch", apply, StringComparison.Ordinal).ShouldBeLessThan(shutdown);
    }

    [Fact]
    public void Quit_disposes_update_service_before_final_save()
    {
        var q = QuitBody(AppFile("App.axaml.cs"));
        var d = At(q, "_updates?.Dispose()");
        d.ShouldBeGreaterThanOrEqualTo(0);
        d.ShouldBeLessThan(At(q, "_pet?.SavePosition()"));
    }

    [Fact]
    public void StartUpdates_is_subscribed_to_FirstPresented_and_called_when_already_presented_outside_ScheduleFirstRun()
    {
        var app = AppFile("App.axaml.cs");
        Regex.IsMatch(app, @"_pet\.FirstPresented\s*\+=\s*\(\)\s*=>\s*AppGuard\(""Updates"",\s*StartUpdates\)").ShouldBeTrue();
        Regex.IsMatch(app, @"if\s*\(_pet\.HasPresented\)\s*AppGuard\(""Updates"",\s*StartUpdates\)").ShouldBeTrue();
        var a = At(app, "void ScheduleFirstRun(");
        a.ShouldBeGreaterThanOrEqualTo(0);
        var b = At(app[a..], "\n    }\n");
        app.Substring(a, b).ShouldNotContain("StartUpdates");
        var start = At(app, "private void StartUpdates()");
        app.Substring(start, 200).ShouldContain("_updatesStarted");
    }

    [Fact]
    public void App_uses_no_dispatcher_timer_for_updates_and_overlay_is_shared()
    {
        var app = AppFile("App.axaml.cs");
        var s = At(app, "private void StartUpdates()");
        var e = At(app[s..], "private void AppGuard");
        var region = app.Substring(s, e);
        region.ShouldNotContain("DispatcherTimer");
        region.ShouldNotContain("StateStore");
        app.ShouldContain("_pet.UpdateState, _pet.PersistUpdateState");
        app.ShouldContain("_updates);");
    }
}
