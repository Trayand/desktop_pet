using DesktopPet.Core.Expression;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class EmotionModelTests
{
    internal static EmotionInputs In(double hunger = 80, double energy = 80, double happiness = 80) =>
        new(new Needs(hunger, energy, happiness), false, false, false, TimeSpan.Zero, 0, false, false, false,
            false, TimeSpan.Zero, false, false, false);

    internal static TimeSpan T(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void Enum_has_the_nine_values_in_order_with_Neutral_zero()
    {
        // D-00b / D-01
        Enum.GetNames<Emotion>().ShouldBe(new[]
            { "Neutral", "Happy", "Sad", "Sleepy", "Excited", "Grumpy", "Scared", "Curious", "Lonely" });
        ((int)Emotion.Neutral).ShouldBe(0);
    }

    [Fact]
    public void New_model_is_Neutral_and_stays_Neutral_for_healthy_needs()
    {
        var m = new EmotionModel();
        m.Current.ShouldBe(Emotion.Neutral);
        m.Step(In(), T(0));
        m.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void Sleepy_enters_below_35_energy()
    {
        // D-02 row Sleepy: enter Energy < 35
        var m = new EmotionModel();
        m.Step(In(energy: 35), T(0));
        m.Current.ShouldBe(Emotion.Neutral);
        m.Step(In(energy: 34), T(1));
        m.Current.ShouldBe(Emotion.Sleepy);
    }

    [Fact]
    public void Sleepy_holds_at_44_and_releases_at_45_only_after_dwell()
    {
        // D-02 row Sleepy: exit Energy >= 45, dwell 10 s
        var m = new EmotionModel();
        for (var s = 0; s <= 10; s++) m.Step(In(energy: 34), T(s));
        m.Current.ShouldBe(Emotion.Sleepy);
        m.Step(In(energy: 44), T(11));
        m.Current.ShouldBe(Emotion.Sleepy);
        m.Step(In(energy: 45), T(12));
        m.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void Sleepy_exit_waits_for_the_10s_dwell()
    {
        // D-02: min dwell 10 s for mood emotions
        var m = new EmotionModel();
        m.Step(In(energy: 34), T(0));
        m.Step(In(energy: 60), T(5));
        m.Current.ShouldBe(Emotion.Sleepy);
        m.Step(In(energy: 60), T(9));
        m.Current.ShouldBe(Emotion.Sleepy);
        m.Step(In(energy: 60), T(10));
        m.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void Sad_enters_below_30_and_exits_at_40()
    {
        // D-02 row Sad: Happiness < 30 enter, >= 40 exit
        var m = new EmotionModel();
        m.Step(In(happiness: 29), T(0));
        m.Current.ShouldBe(Emotion.Sad);
        m.Step(In(happiness: 39), T(20));
        m.Current.ShouldBe(Emotion.Sad);
        m.Step(In(happiness: 40), T(21));
        m.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void Grumpy_from_hunger_enters_below_25_and_exits_at_35()
    {
        // D-02 row Grumpy(hunger): Hunger < 25 enter, >= 35 exit
        var m = new EmotionModel();
        m.Step(In(hunger: 24), T(0));
        m.Current.ShouldBe(Emotion.Grumpy);
        m.Step(In(hunger: 34), T(20));
        m.Current.ShouldBe(Emotion.Grumpy);
        m.Step(In(hunger: 35), T(21));
        m.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void Sleepy_outranks_Sad_and_Sad_shows_once_energy_recovers()
    {
        // D-02 priority: Sleepy > Sad
        var m = new EmotionModel();
        m.Step(In(energy: 20, happiness: 20), T(0));
        m.Current.ShouldBe(Emotion.Sleepy);
        m.Step(In(energy: 80, happiness: 20), T(30));
        m.Current.ShouldBe(Emotion.Sad);
    }

    [Fact]
    public void Sad_outranks_Happy()
    {
        // D-02 priority: Sad > Grumpy(hunger) > Lonely > Happy
        var m = new EmotionModel();
        m.Step(In(hunger: 10, happiness: 10) with { PettedRecently = true }, T(0));
        m.Current.ShouldBe(Emotion.Sad);
    }

    [Fact]
    public void Happy_from_pet_lasts_three_minutes_then_Neutral()
    {
        // D-02 row Happy: decays after 3 min
        var m = new EmotionModel();
        m.Step(In() with { PettedRecently = true }, T(0));
        m.Current.ShouldBe(Emotion.Happy);
        m.Step(In(), T(179));
        m.Current.ShouldBe(Emotion.Happy);
        m.Step(In(), T(180));
        m.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void Happy_from_eating_sits_under_Excited_and_any_other_emotion_wins()
    {
        // D-02: Happy is lowest non-Neutral priority; EatCompleted also raises Excited (8 s), then Happy shows
        var m = new EmotionModel();
        m.Step(In() with { EatCompleted = true }, T(0));
        m.Current.ShouldBe(Emotion.Excited);
        m.Step(In(), T(8));
        m.Current.ShouldBe(Emotion.Happy);
        m.Step(In(energy: 10), T(9));
        m.Current.ShouldBe(Emotion.Sleepy);
    }

    [Fact]
    public void Out_of_range_and_NaN_needs_are_clamped_without_throwing()
    {
        // T-09-01-01
        var m = new EmotionModel();
        Should.NotThrow(() => m.Step(In(double.NaN, 500, -50), T(0)));
        // NaN -> 0 and -50 -> 0 give Grumpy(hunger) and Sad; Energy 500 -> 100 gives no Sleepy.
        m.Current.ShouldBe(Emotion.Sad);
        Should.NotThrow(() => m.Step(In(double.PositiveInfinity, double.NegativeInfinity, double.NaN), T(1)));
        m.Current.ShouldBe(Emotion.Sleepy);
    }

    // ---- Task 2: transients, priority, TTL, lonely, expiry ----

    [Fact]
    public void Scared_when_held_1_5s_or_more_and_lasts_4s_from_last_trigger()
    {
        // D-02 row Scared: held >= 1.5 s, TTL 4 s
        var m = new EmotionModel();
        m.Step(In() with { Held = true, HeldFor = T(1.4) }, T(0));
        m.Current.ShouldBe(Emotion.Neutral);
        m.Step(In() with { Held = true, HeldFor = T(1.5) }, T(1));
        m.Current.ShouldBe(Emotion.Scared);
        m.Step(In(), T(4.9));
        m.Current.ShouldBe(Emotion.Scared);
        m.Step(In(), T(5));
        m.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void Held_flag_false_does_not_scare_even_with_long_HeldFor()
    {
        new EmotionModel().Tap(m => { m.Step(In() with { Held = false, HeldFor = T(9) }, T(0)); m.Current.ShouldBe(Emotion.Neutral); });
    }

    [Fact]
    public void Impact_boundary_899_does_not_scare_900_does()
    {
        // D-12: ImpactHardArtPxPerS = 900
        ExpressionTuning.ImpactHardArtPxPerS.ShouldBe(900.0);
        var m = new EmotionModel();
        m.Step(In() with { LandingImpactArt = 899 }, T(0));
        m.Current.ShouldBe(Emotion.Neutral);
        m.Step(In() with { LandingImpactArt = 900 }, T(1));
        m.Current.ShouldBe(Emotion.Scared);
    }

    [Fact]
    public void Annoyed_gives_Grumpy_for_20s()
    {
        // D-02 row Grumpy(annoyed): TTL 20 s
        var m = new EmotionModel();
        m.Step(In() with { AnnoyedNow = true }, T(0));
        m.Current.ShouldBe(Emotion.Grumpy);
        m.Step(In(), T(19));
        m.Current.ShouldBe(Emotion.Grumpy);
        m.Step(In(), T(20));
        m.Current.ShouldBe(Emotion.Neutral);
    }

    [Theory]
    [InlineData(0)] // ThrownLanded
    [InlineData(1)] // PlayArrived
    [InlineData(2)] // EatCompleted
    public void Excited_triggers_last_8s(int which)
    {
        // D-02 row Excited: TTL 8 s
        var i = which switch
        {
            0 => In() with { ThrownLanded = true },
            1 => In() with { PlayArrived = true },
            _ => In() with { EatCompleted = true },
        };
        var m = new EmotionModel();
        m.Step(i, T(0));
        m.Current.ShouldBe(Emotion.Excited);
        m.Step(In(), T(7));
        m.Current.ShouldBe(Emotion.Excited);
        m.Step(In(), T(8));
        m.Current.ShouldBe(which == 2 ? Emotion.Happy : Emotion.Neutral);
    }

    [Fact]
    public void Curious_needs_cursor_near_for_1s_and_lasts_6s()
    {
        // D-02 row Curious: near >= 1 s, TTL 6 s
        var m = new EmotionModel();
        m.Step(In() with { CursorNear = true, CursorNearFor = T(0.9) }, T(0));
        m.Current.ShouldBe(Emotion.Neutral);
        m.Step(In() with { CursorNear = true, CursorNearFor = T(1) }, T(1));
        m.Current.ShouldBe(Emotion.Curious);
        m.Step(In(), T(6.9));
        m.Current.ShouldBe(Emotion.Curious);
        m.Step(In(), T(7));
        m.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void Higher_transient_replaces_lower_immediately_and_lower_cannot_replace_higher()
    {
        // D-02 priority: Scared > Grumpy(annoyed) > Excited > Curious
        var m = new EmotionModel();
        m.Step(In() with { CursorNear = true, CursorNearFor = T(2) }, T(0));
        m.Current.ShouldBe(Emotion.Curious);
        m.Step(In() with { ThrownLanded = true }, T(1));
        m.Current.ShouldBe(Emotion.Excited);
        m.Step(In() with { AnnoyedNow = true }, T(2));
        m.Current.ShouldBe(Emotion.Grumpy);
        m.Step(In() with { LandingImpactArt = 2000 }, T(3));
        m.Current.ShouldBe(Emotion.Scared);
        m.Step(In() with { CursorNear = true, CursorNearFor = T(2), ThrownLanded = true, AnnoyedNow = true }, T(4));
        m.Current.ShouldBe(Emotion.Scared);
    }

    [Fact]
    public void Expired_transient_drops_to_the_mood_underneath()
    {
        // D-02: transients outrank moods; mood shows after expiry
        var m = new EmotionModel();
        m.Step(In(happiness: 10) with { LandingImpactArt = 1000 }, T(0));
        m.Current.ShouldBe(Emotion.Scared);
        m.Step(In(happiness: 10), T(4));
        m.Current.ShouldBe(Emotion.Sad);
    }

    [Fact]
    public void Transient_beats_Sleepy_mood()
    {
        var m = new EmotionModel();
        m.Step(In(energy: 5) with { ThrownLanded = true }, T(0));
        m.Current.ShouldBe(Emotion.Excited);
    }

    [Fact]
    public void Retrigger_refreshes_the_ttl()
    {
        var m = new EmotionModel();
        m.Step(In() with { AnnoyedNow = true }, T(0));
        m.Step(In() with { AnnoyedNow = true }, T(15));
        m.Step(In(), T(30));
        m.Current.ShouldBe(Emotion.Grumpy);
        m.Step(In(), T(35));
        m.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void UntilNextExpiry_is_null_when_idle_and_tracks_the_nearest_deadline()
    {
        var m = new EmotionModel();
        m.UntilNextExpiry(T(0)).ShouldBeNull();
        m.Step(In(energy: 5), T(0)); // moods do not expire
        m.UntilNextExpiry(T(0)).ShouldBeNull();
        m.Step(In(energy: 5) with { ThrownLanded = true, AnnoyedNow = true }, T(10));
        m.UntilNextExpiry(T(10)).ShouldBe(T(8));
        m.UntilNextExpiry(T(14)).ShouldBe(T(4));
        m.UntilNextExpiry(T(500)).ShouldBe(TimeSpan.Zero); // never negative
    }

    [Fact]
    public void UntilNextExpiry_includes_Happy_decay_and_Lonely_ttl()
    {
        var m = new EmotionModel();
        m.Step(In() with { PettedRecently = true }, T(0));
        m.UntilNextExpiry(T(0)).ShouldBe(T(180));
        m.Step(In(happiness: 50) with { AwayLong = true }, T(100));
        m.UntilNextExpiry(T(100)).ShouldBe(T(80)); // Happy decay at 180 is nearer than Lonely at 190
        m.Step(In(happiness: 50), T(181));
        m.UntilNextExpiry(T(181)).ShouldBe(T(9));
    }

    [Fact]
    public void Lonely_starts_on_AwayLong_with_Happiness_69_and_lasts_90s()
    {
        // D-09 / D-02 row Lonely
        var m = new EmotionModel();
        m.Step(In(happiness: 69) with { AwayLong = true }, T(0));
        m.Current.ShouldBe(Emotion.Lonely);
        m.Step(In(happiness: 69), T(89));
        m.Current.ShouldBe(Emotion.Lonely);
        m.Step(In(happiness: 69), T(90));
        m.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void Lonely_does_not_start_at_Happiness_70()
    {
        var m = new EmotionModel();
        m.Step(In(happiness: 70) with { AwayLong = true }, T(0));
        m.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void IsAway_suppresses_and_clears_Lonely()
    {
        var m = new EmotionModel();
        m.Step(In(happiness: 50) with { AwayLong = true, IsAway = true }, T(0));
        m.Current.ShouldBe(Emotion.Neutral);
        m.Step(In(happiness: 50) with { AwayLong = true }, T(1));
        m.Current.ShouldBe(Emotion.Lonely);
        m.Step(In(happiness: 50) with { IsAway = true }, T(2));
        m.Current.ShouldBe(Emotion.Neutral);
        m.Step(In(happiness: 50), T(3));
        m.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void Lonely_is_an_edge_AwayLong_false_keeps_it_until_ttl()
    {
        var m = new EmotionModel();
        m.Step(In(happiness: 50) with { AwayLong = true }, T(0));
        m.Step(In(happiness: 50) with { AwayLong = false }, T(30));
        m.Current.ShouldBe(Emotion.Lonely);
    }

    [Fact]
    public void Two_models_fed_differently_stay_independent()
    {
        // D-26
        var a = new EmotionModel();
        var b = new EmotionModel();
        a.Step(In(energy: 5), T(0));
        b.Step(In(), T(0));
        a.Current.ShouldBe(Emotion.Sleepy);
        b.Current.ShouldBe(Emotion.Neutral);
    }

    // ---- Task 3: non-persistence, per-pet instance, purity guards ----

    [Fact]
    public void Emotion_is_not_persisted_in_state_or_settings_files()
    {
        // D-13
        foreach (var t in new[] { typeof(DesktopPet.Core.Persistence.PetStateFile), typeof(DesktopPet.Core.Persistence.AppSettingsFile) })
            t.GetProperties().Select(p => p.Name)
                .ShouldNotContain(n => n.Contains("emotion", StringComparison.OrdinalIgnoreCase), t.Name);
    }

    [Fact]
    public void Fresh_model_derives_Sad_from_restored_needs_without_a_saved_emotion()
    {
        // D-13
        var m = new EmotionModel();
        m.Current.ShouldBe(Emotion.Neutral);
        m.Step(In(happiness: 10), T(0));
        m.Current.ShouldBe(Emotion.Sad);
    }

    [Fact]
    public void EmotionModel_has_no_static_mutable_state()
    {
        // D-26
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public
            | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;
        typeof(EmotionModel).GetFields(flags)
            .Where(f => !(f.IsInitOnly || f.IsLiteral))
            .ShouldBeEmpty();
        typeof(EmotionModel).GetProperties(flags).Where(p => p.CanWrite).ShouldBeEmpty();
    }

    [Fact]
    public void No_force_emotion_env_var_in_src_and_no_environment_read_in_Expression()
    {
        // D-27
        var root = FindRepoRoot();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            var sep = Path.DirectorySeparatorChar;
            if (file.Contains(sep + "bin" + sep) || file.Contains(sep + "obj" + sep)) continue;
            File.ReadAllText(file).ShouldNotContain("DESKTOPPET_FORCE_EMOTION", customMessage: file);
        }
        var expr = Directory.GetFiles(Path.Combine(root, "src", "DesktopPet.Core", "Expression"), "*.cs");
        expr.ShouldNotBeEmpty();
        foreach (var file in expr)
            File.ReadAllText(file).ShouldNotContain("GetEnvironmentVariable", customMessage: file);
    }

    [Theory]
    [InlineData(Emotion.Sleepy)]
    [InlineData(Emotion.Sad)]
    public void Reaction_mood_overlay_shows_for_8s_then_expires(Emotion mood)
    {
        var m = new EmotionModel();
        m.NoteReactionMood(mood, T(10));
        m.Step(In(), T(10));
        m.Current.ShouldBe(mood);
        m.UntilNextExpiry(T(10)).ShouldBe(EmotionModel.ReactionMoodTtl);
        m.Step(In(), T(17.9));
        m.Current.ShouldBe(mood);
        m.Step(In(), T(18));
        m.Current.ShouldBe(Emotion.Neutral);
        m.UntilNextExpiry(T(18)).ShouldBeNull();
    }

    [Fact]
    public void Reaction_mood_overlay_ignores_other_moods()
    {
        var m = new EmotionModel();
        m.NoteReactionMood(Emotion.Happy, T(0));
        m.NoteReactionMood(Emotion.Scared, T(0));
        m.Step(In(), T(0));
        m.Current.ShouldBe(Emotion.Neutral);
        m.UntilNextExpiry(T(0)).ShouldBeNull();
    }

    [Fact]
    public void Reaction_mood_overlay_keeps_existing_priority()
    {
        var m = new EmotionModel();
        m.NoteReactionMood(Emotion.Sad, T(0));
        m.Step(In() with { PlayArrived = true }, T(0));
        m.Current.ShouldBe(Emotion.Excited);
        // Sleepy overlay beats the Sad overlay, as Sleepy beats Sad today.
        m.NoteReactionMood(Emotion.Sad, T(20));
        m.NoteReactionMood(Emotion.Sleepy, T(20));
        m.Step(In(), T(20));
        m.Current.ShouldBe(Emotion.Sleepy);
        // Overlay beats Happy.
        var h = new EmotionModel();
        h.Step(In() with { PettedRecently = true }, T(0));
        h.Current.ShouldBe(Emotion.Happy);
        h.NoteReactionMood(Emotion.Sad, T(1));
        h.Step(In(), T(1));
        h.Current.ShouldBe(Emotion.Sad);
    }

    [Fact]
    public void Timed_happy_overlay_shows_for_ttl_then_expires()
    {
        var m = new EmotionModel();
        m.NoteTimedMood(Emotion.Happy, T(0), T(4));
        m.Step(In(happiness: 100), T(0));
        m.Current.ShouldBe(Emotion.Happy);
        m.UntilNextExpiry(T(0)).ShouldBe(T(4));
        m.Step(In(), T(3.9));
        m.Current.ShouldBe(Emotion.Happy);
        m.Step(In(), T(4));
        m.Current.ShouldBe(Emotion.Neutral);
        m.UntilNextExpiry(T(4)).ShouldBeNull();
    }

    [Fact]
    public void Timed_happy_can_be_outranked_and_returns()
    {
        var m = new EmotionModel();
        m.NoteTimedMood(Emotion.Happy, T(0), T(10));
        m.NoteTimedMood(Emotion.Sleepy, T(0), T(2));
        m.Step(In(), T(0));
        m.Current.ShouldBe(Emotion.Sleepy);
        m.Step(In(), T(2));
        m.Current.ShouldBe(Emotion.Happy);
        m.Step(In() with { AnnoyedNow = true }, T(3));
        m.Current.ShouldBe(Emotion.Grumpy);
        m.Step(In() with { HeldFor = T(5), Held = true }, T(4));
        m.Current.ShouldBe(Emotion.Scared);
    }

    [Fact]
    public void Timed_excited_outranks_curious_and_sleepy_overlays()
    {
        var m = new EmotionModel();
        m.NoteTimedMood(Emotion.Curious, T(0), T(20));
        m.NoteTimedMood(Emotion.Sleepy, T(0), T(20));
        m.NoteTimedMood(Emotion.Happy, T(0), T(20));
        m.Step(In(), T(0));
        m.Current.ShouldBe(Emotion.Curious);
        m.NoteTimedMood(Emotion.Excited, T(1), T(6));
        m.Step(In(), T(1));
        m.Current.ShouldBe(Emotion.Excited);
        m.Step(In(), T(7));
        m.Current.ShouldBe(Emotion.Curious);
    }

    [Fact]
    public void Timed_sleepy_renews_and_clears()
    {
        var m = new EmotionModel();
        m.NoteTimedMood(Emotion.Sleepy, T(0), T(20));
        m.Step(In(), T(15));
        m.NoteTimedMood(Emotion.Sleepy, T(15), T(20));
        m.Step(In(), T(34.9));
        m.Current.ShouldBe(Emotion.Sleepy);
        m.Step(In(), T(35));
        m.Current.ShouldBe(Emotion.Neutral);
        m.NoteTimedMood(Emotion.Sleepy, T(40), T(20));
        m.Step(In(), T(41));
        m.ClearTimedMood(Emotion.Sleepy);
        m.Step(In(), T(45));
        m.Current.ShouldBe(Emotion.Neutral);
    }

    [Fact]
    public void Timed_mood_ignores_other_moods_and_clamps_ttl()
    {
        var m = new EmotionModel();
        m.NoteTimedMood(Emotion.Scared, T(0), T(5));
        m.NoteTimedMood(Emotion.Sad, T(0), T(5));
        m.Step(In(), T(0));
        m.Current.ShouldBe(Emotion.Neutral);
        m.UntilNextExpiry(T(0)).ShouldBeNull();

        m.NoteTimedMood(Emotion.Excited, T(0), T(-5));
        m.UntilNextExpiry(T(0)).ShouldBe(TimeSpan.FromMilliseconds(1));
        m.NoteTimedMood(Emotion.Excited, T(0), TimeSpan.Zero);
        m.UntilNextExpiry(T(0)).ShouldBe(TimeSpan.FromMilliseconds(1));
        m.NoteTimedMood(Emotion.Excited, T(0), TimeSpan.FromDays(3));
        m.UntilNextExpiry(T(0)).ShouldBe(ExpressionTuning.MaxTimedMoodTtl);
    }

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
}

internal static class TapExtension
{
    internal static void Tap<T>(this T value, Action<T> action) => action(value);
}
