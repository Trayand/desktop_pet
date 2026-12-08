using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 11 plan 06 (D-22, D-38, D-39): single notification sink, single host Schedule, per-pet try in the tick loop,
/// primary-only world events. New guards only; no existing guard value was edited.
/// </summary>
public class MultiPetGuardTests
{
    private const string WtsRegisterCall = "PInvoke.WTSRegisterSessionNotification(";
    private const string PowerRegisterCall = "_powerNotify = RegisterPowerSetting(";

    private static string Root => PetSources.FindRepoRoot();
    private static string AppDir => Path.Combine(Root, "src", "DesktopPet.App");

    private static IEnumerable<string> SrcFiles() =>
        Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                     && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));

    private static IEnumerable<string> AppFiles() =>
        Directory.EnumerateFiles(AppDir, "*.cs", SearchOption.TopDirectoryOnly);

    private static int Count(string text, string token)
    {
        var n = 0;
        for (var i = text.IndexOf(token, StringComparison.Ordinal); i >= 0; i = text.IndexOf(token, i + token.Length, StringComparison.Ordinal)) n++;
        return n;
    }

    private static int CountIn(IEnumerable<string> files, string token) => files.Sum(f => Count(File.ReadAllText(f), token));

    private static IEnumerable<string> FilesHolding(IEnumerable<string> files, string token) =>
        files.Where(f => File.ReadAllText(f).Contains(token, StringComparison.Ordinal)).Select(Path.GetFileName)!;

    private static string Body(string text, string signature)
    {
        var at = text.IndexOf(signature, StringComparison.Ordinal);
        at.ShouldBeGreaterThanOrEqualTo(0, signature);
        var open = text.IndexOf('{', at);
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}' && --depth == 0) return text.Substring(open, i - open + 1);
        }
        throw new InvalidOperationException("unbalanced " + signature);
    }

    private static string Controller() => File.ReadAllText(Path.Combine(AppDir, "PetController.cs"));

    [Fact]
    public void Notification_registration_calls_appear_exactly_once_in_src()
    {
        CountIn(SrcFiles(), WtsRegisterCall).ShouldBe(1);
        CountIn(SrcFiles(), PowerRegisterCall).ShouldBe(1);
        FilesHolding(SrcFiles(), WtsRegisterCall).ShouldBe(new[] { "PetWindow.cs" });
    }

    [Fact]
    public void Window_creation_is_confined_to_PetInstance_and_PetWindow()
    {
        FilesHolding(AppFiles(), "PetWindow.Create(").ShouldAllBe(f => f.StartsWith("PetInstance", StringComparison.Ordinal));
        CountIn(AppFiles(), "PetWindow.Create(").ShouldBe(1);
        FilesHolding(SrcFiles(), "new PetWindow(").ShouldBe(new[] { "PetWindow.cs" });
    }

    [Fact]
    public void Attach_passes_registerNotifications_from_the_pet_index_and_no_create_omits_it()
    {
        var inst = string.Concat(Directory.EnumerateFiles(AppDir, "PetInstance*.cs").Select(File.ReadAllText));
        inst.ShouldContain("registerNotifications: index == 0");
        foreach (Match m in Regex.Matches(string.Concat(AppFiles().Select(File.ReadAllText)), @"PetWindow\.Create\(([^)]*)\)"))
            m.Groups[1].Value.ShouldContain("registerNotifications:");
    }

    [Fact]
    public void Loop_reaches_the_host_only_through_LoopMerge()
    {
        var union = PetSources.Controller();
        Count(union, "_loop.Schedule(").ShouldBe(4);
        Count(union, "new LoopHost(").ShouldBe(1);
        PetSources.FileHolding("new LoopHost(").ShouldBe("PetController.cs");
        foreach (var f in Directory.EnumerateFiles(AppDir, "PetInstance*.cs"))
            File.ReadAllText(f).ShouldNotContain("LoopHost", customMessage: Path.GetFileName(f));
        CountIn(AppFiles(), "_host.Schedule(").ShouldBe(1);
        FilesHolding(AppFiles(), "_host.Schedule(").ShouldBe(new[] { "LoopMerge.cs" });
    }

    [Fact]
    public void Tick_and_PollInputAll_isolate_each_pet_with_its_own_try()
    {
        var c = Controller();
        var tick = Body(c, "private void Tick()");
        var loopAt = tick.IndexOf("foreach (var p in _pets)", StringComparison.Ordinal);
        loopAt.ShouldBeGreaterThanOrEqualTo(0);
        var loopBody = Body(tick.Substring(loopAt), "foreach (var p in _pets)");
        loopBody.ShouldContain("try");
        loopBody.ShouldContain("ReportFailure(");

        var poll = Body(c, "private void PollInputAll(TimeSpan now)");
        var pollLoop = Body(poll, "foreach (var p in _pets)");
        pollLoop.ShouldContain("try");
        pollLoop.ShouldContain("ReportFailure(");
        poll.ShouldNotContain("_nextInputCheckAt");

        Count(tick, "if (now >= _nextInputCheckAt) PollInputAll(now);").ShouldBe(1);
    }

    [Fact]
    public void ScheduleAll_goes_through_ScheduleBatch_with_the_retry_and_has_no_direct_schedule()
    {
        var all = Body(Controller(), "private void ScheduleAll()");
        all.ShouldContain("ScheduleBatch(");
        all.ShouldContain("ScheduleNow");
        all.ShouldContain("ReportFailure(\"ScheduleNext failed\"");
        all.ShouldContain("LoopDeadlineMerge.RetryWait");
        all.ShouldNotContain("_loop.Schedule(");
        all.ShouldContain("_disposed");
    }

    [Fact]
    public void World_and_session_events_are_subscribed_once_on_the_primary_window_only()
    {
        Count(string.Concat(AppFiles().Select(File.ReadAllText)), "WorldEventRaised +=").ShouldBe(1);
        Count(string.Concat(AppFiles().Select(File.ReadAllText)), "SessionCodeObserved +=").ShouldBe(1);
        Count(Controller(), "WorldEventRaised +=").ShouldBe(1);
        Count(Controller(), "SessionCodeObserved +=").ShouldBe(1);
        foreach (var f in AppFiles().Where(f => Path.GetFileName(f).StartsWith("PetInstance", StringComparison.Ordinal)
                                              || Path.GetFileName(f) == "PetController.Roster.cs"))
        {
            var t = File.ReadAllText(f);
            t.ShouldNotContain("WorldEventRaised +=", customMessage: f);
            t.ShouldNotContain("SessionCodeObserved +=", customMessage: f);
        }
        // The factory takes no world-event callback.
        var inst = File.ReadAllText(Path.Combine(AppDir, "PetInstance.cs"));
        var sig = inst.Substring(inst.IndexOf("internal static PetInstance Create(", StringComparison.Ordinal), 500);
        sig.IndexOf("{", StringComparison.Ordinal).ShouldBeGreaterThan(0);
        sig.Substring(0, sig.IndexOf("{", StringComparison.Ordinal)).ShouldNotContain("WorldEvent");
        Controller().ShouldContain("Primary._window.WorldEventRaised +=");
    }

    [Fact]
    public void Env_reads_are_unchanged()
    {
        Count(Controller(), "Environment.GetEnvironmentVariable").ShouldBe(4);
        CountIn(AppFiles(), "Environment.GetEnvironmentVariable").ShouldBe(9);
    }
}
