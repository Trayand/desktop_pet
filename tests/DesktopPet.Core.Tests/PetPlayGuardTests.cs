using System.Text.Json;
using System.Text.RegularExpressions;
using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// "Pets play together": the setting (on by default, lenient on read), its Settings checkbox under Expressive animations, and
/// source guards: it rides the existing tick (no timer, schedule or environment read), is gated by the switch, Expressive and
/// two pets, exposes the suppression input, and replaces the one-way pet chase only while it is on.
/// </summary>
public class PetPlayGuardTests
{
    private static AppSettingsFile Load(string json) => JsonSerializer.Deserialize(json, DesktopPetJsonContext.Default.AppSettingsFile)!;

    private static string Src(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { PetSources.FindRepoRoot() }.Concat(parts).ToArray()));

    private static string Wiring() => Src("src", "DesktopPet.App", "PetController.PetPlay.cs");

    private static string Body(string text, string signature) => ReactionWiringGuardTests.MethodBody(text, signature);

    [Fact]
    public void Setting_is_on_by_default_and_when_missing()
    {
        AppSettingsFile.Defaults.PetsPlayTogether.ShouldBeTrue();
        Load("{\"schemaVersion\":2}").PetsPlayTogether.ShouldBeTrue();
        SettingsMigration.Normalize(Load("{\"schemaVersion\":1}")).PetsPlayTogether.ShouldBeTrue();
    }

    [Theory]
    [InlineData("\"no\"")]
    [InlineData("0")]
    [InlineData("null")]
    [InlineData("{\"a\":1}")]
    [InlineData("[false]")]
    public void An_unknown_value_reads_as_on_and_the_rest_of_the_file_still_loads(string value)
    {
        var f = Load("{\"schemaVersion\":2,\"petsPlayTogether\":" + value + ",\"chase\":false}");
        f.PetsPlayTogether.ShouldBeTrue();
        f.Chase.ShouldBeFalse();
    }

    [Fact]
    public void Off_round_trips_as_a_plain_camelCase_bool()
    {
        var f = Load("{\"schemaVersion\":2,\"petsPlayTogether\":false}");
        f.PetsPlayTogether.ShouldBeFalse();
        SettingsMigration.Normalize(f).PetsPlayTogether.ShouldBeFalse();
        var json = JsonSerializer.Serialize(f, DesktopPetJsonContext.Default.AppSettingsFile);
        Regex.IsMatch(json, "\"petsPlayTogether\":\\s*false").ShouldBeTrue();
        Load(json).PetsPlayTogether.ShouldBeFalse();
    }

    [Fact]
    public void Checkbox_sits_inside_the_expressive_group_after_work_watch()
    {
        var a = Src("src", "DesktopPet.App", "SettingsWindow.axaml");
        Regex.Matches(a, "x:Name=\"PetPlayCheck\"").Count.ShouldBe(1);
        a.ShouldContain("<CheckBox x:Name=\"PetPlayCheck\" Content=\"Pets play together\" AutomationProperties.Name=\"Pets play together\" />");
        var box = a.IndexOf("x:Name=\"PetPlayCheck\"", StringComparison.Ordinal);
        box.ShouldBeGreaterThan(a.IndexOf("x:Name=\"WorkWatchCheck\"", StringComparison.Ordinal));
        box.ShouldBeLessThan(a.IndexOf("Text=\"Playful\"", StringComparison.Ordinal));
        box.ShouldBeLessThan(a.IndexOf("</StackPanel>", a.IndexOf("x:Name=\"WorkWatchCheck\"", StringComparison.Ordinal), StringComparison.Ordinal));
    }

    [Fact]
    public void Checkbox_applies_live_loads_the_value_and_is_greyed_while_expressive_is_off()
    {
        var c = Src("src", "DesktopPet.App", "SettingsWindow.axaml.cs");
        c.ShouldContain("FindControl<CheckBox>(\"PetPlayCheck\")");
        c.ShouldContain("Apply(s => s with { PetsPlayTogether = _petPlay.IsChecked == true })");
        c.ShouldContain("_petPlay.IsChecked = c.PetsPlayTogether;");
        c.ShouldContain("_petPlay.IsEnabled = c.ExpressiveAnimations;");
        c.ShouldContain("_petPlay.IsEnabled = _expressive.IsChecked == true");
    }

    [Fact]
    public void Wiring_adds_no_timer_schedule_hook_or_environment_read()
    {
        var w = Wiring();
        foreach (var banned in new[]
                 {
                     "DispatcherTimer", "new Timer", "System.Threading.Timer", "_loop.Schedule(", "new LoopHost(", "Environment.",
                     "Task.", "Thread", "DateTime", "IdleProbe.", "SetWindowsHookEx", "LocalLog",
                 })
            w.Contains(banned, StringComparison.Ordinal).ShouldBeFalse(banned);
    }

    [Fact]
    public void Play_runs_once_per_tick_after_the_pair_chase_and_before_the_pet_ticks()
    {
        var tick = Body(PetSources.Controller(), "private void Tick()");
        Regex.Matches(tick, Regex.Escape("UpdatePetPlay(now)")).Count.ShouldBe(1);
        var pair = tick.IndexOf("UpdateChasePair(now)", StringComparison.Ordinal);
        var play = tick.IndexOf("UpdatePetPlay(now)", StringComparison.Ordinal);
        play.ShouldBeGreaterThan(pair);
        play.ShouldBeLessThan(tick.IndexOf("p.Tick(now)", StringComparison.Ordinal));
        Regex.Matches(PetSources.Controller(), Regex.Escape("UpdatePetPlay(")).Count.ShouldBe(3); // the call, the definition, the first-orders recursion
    }

    [Fact]
    public void Play_is_gated_by_the_switch_expressive_and_two_pets_and_applies_after_expressive()
    {
        var w = Wiring();
        w.ShouldContain("private bool PetPlayOn => _playOn && _pets.Count >= 2 && Primary._expr.Enabled;");
        var body = Body(w, "private void UpdatePetPlay(TimeSpan now)");
        body.ShouldContain("if (!PetPlayOn || _playSuppressed) return;");
        body.IndexOf("if (!PetPlayOn || _playSuppressed) return;", StringComparison.Ordinal)
            .ShouldBeLessThan(body.IndexOf("PlayPlanner.Evaluate(", StringComparison.Ordinal));
        var apply = Body(PetSources.Controller(), "public void ApplySettings(AppSettingsFile s)");
        apply.IndexOf("ApplyPetPlay(s);", StringComparison.Ordinal)
            .ShouldBeGreaterThan(apply.IndexOf("_agent.ExpressiveEnabled = s.ExpressiveAnimations;", StringComparison.Ordinal));
        Body(w, "private void ApplyPetPlay(AppSettingsFile s)").ShouldContain("EndPetPlay();");
    }

    [Fact]
    public void Suppression_input_is_public_and_ends_a_running_interaction()
    {
        var w = Wiring();
        w.ShouldContain("public bool PetPlaySuppressed");
        var at = w.IndexOf("public bool PetPlaySuppressed", StringComparison.Ordinal);
        w.Substring(at, 300).ShouldContain("if (value) EndPetPlay();");
        Body(w, "private void UpdateBowlShare(IReadOnlyList<PetSnapshot> snaps)").ShouldContain("_playSuppressed");
    }

    [Fact]
    public void One_way_pet_chase_gives_way_only_while_play_is_on()
    {
        var chase = Src("src", "DesktopPet.App", "PetController.Chase.cs");
        var body = Body(chase, "private void UpdateChasePair(TimeSpan now)");
        var give = body.IndexOf("if (PetPlayOwnsChase)", StringComparison.Ordinal);
        give.ShouldBeGreaterThan(body.IndexOf("if (_pets.Count < 2)", StringComparison.Ordinal));
        give.ShouldBeLessThan(body.IndexOf("ChasePairPlanner.Pick(", StringComparison.Ordinal));
        Wiring().ShouldContain("private bool PetPlayOwnsChase => PetPlayOn;");
        // Tag needs the Chase setting like the chase it replaces.
        Body(Wiring(), "private void UpdatePetPlay(TimeSpan now)").ShouldContain("s.Kind == PlayKind.Tag && !_chaseOn");
    }

    [Fact]
    public void Bowl_sharing_rides_the_claim_pass_and_the_one_food_target_line()
    {
        var u = PetSources.Controller();
        var claims = Body(u, "private void UpdateClaims()");
        claims.IndexOf("UpdateBowlShare(snaps);", StringComparison.Ordinal)
            .ShouldBeGreaterThan(claims.IndexOf("_claims.ClaimBowl(", StringComparison.Ordinal));
        u.ShouldContain("internal bool HostHoldsBowl(PetInstance p) => _claims.HoldsBowl(p.Id) || _claims.SharesBowl(p.Id);");
        Src("src", "DesktopPet.App", "PetInstance.cs").ShouldContain("_host.HostFoodTargetFor(this, _props?.FoodTarget)");
    }

    [Fact]
    public void Core_logic_is_pure()
    {
        var root = PetSources.FindRepoRoot();
        foreach (var f in new[]
                 {
                     Path.Combine(root, "src", "DesktopPet.Core", "Multi", "PetPlayPlanner.cs"),
                     Path.Combine(root, "src", "DesktopPet.Core", "Multi", "PetPlaySession.cs"),
                     Path.Combine(root, "src", "DesktopPet.Core", "Multi", "BowlShare.cs"),
                     Path.Combine(root, "src", "DesktopPet.Core", "PetAgent.PetPlay.cs"),
                 })
        {
            var text = File.ReadAllText(f);
            foreach (var banned in new[] { "DllImport", "LibraryImport", "Avalonia", "LocalLog", "DateTime", "Stopwatch", "Environment.", "File.", "Random.Shared" })
                text.Contains(banned, StringComparison.Ordinal).ShouldBeFalse(f + ": " + banned);
        }
    }

    [Fact]
    public void No_new_clip_names_are_used()
    {
        var session = Src("src", "DesktopPet.Core", "Multi", "PetPlaySession.cs");
        foreach (Match m in Regex.Matches(session, "Pose\\(\"([a-z_]+)\""))
            DesktopPet.Core.Packs.ActionNames.IsAction(m.Groups[1].Value).ShouldBeTrue(m.Groups[1].Value);
        foreach (var (anim, _) in DesktopPet.Core.Multi.PetPlaySession.FightBeats)
            DesktopPet.Core.Packs.ActionNames.IsAction(anim).ShouldBeTrue(anim);
    }
}
