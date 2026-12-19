using DesktopPet.Core.Expression;
using DesktopPet.Core.Settings;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>0.2.0 sounds: the new synthesised sounds, the species voices, the landing cue, the scheduler and the gates.</summary>
public class PetSoundTests
{
    private static readonly ToneKind[] NewKinds = Enum.GetValues<ToneKind>().Where(k => k > ToneKind.Petting).ToArray();
    public static IEnumerable<object[]> New() => NewKinds.Select(k => new object[] { k });
    private static short S(byte[] b, int i) => BitConverter.ToInt16(b, 44 + i * 2);
    private static int Peak(byte[] b) { int p = 0; for (int i = 0; i < (b.Length - 44) / 2; i++) p = Math.Max(p, Math.Abs((int)S(b, i))); return p; }

    [Theory, MemberData(nameof(New))]
    public void New_sound_is_short_and_small(ToneKind k)
    {
        var b = ToneSynth.Build(k, 100);
        Assert.InRange(ToneSynth.DurationMs(k), 50, ToneSynth.MaxDurationMs);
        Assert.Equal(44 + 2 * ToneSynth.SampleCount(k), b.Length);
        Assert.True(b.Length <= 44 + 2 * ToneSynth.SampleRate * ToneSynth.MaxDurationMs / 1000);
    }

    [Theory, MemberData(nameof(New))]
    public void New_sound_is_audible_and_never_louder_than_the_original_tones(ToneKind k)
    {
        int original = Peak(ToneSynth.Build(ToneKind.Petting, 100));
        int p = Peak(ToneSynth.Build(k, 100));
        Assert.InRange(p, 1000, (int)Math.Round(0.6 * 32767) + 1);
        Assert.True(p <= Math.Max(original, (int)Math.Round(0.6 * 32767)) + 1);
        Assert.Equal((int)Math.Round(0.6 * 32767 * ToneSynth.Gain(k)), p, tolerance: 1);
    }

    [Theory, MemberData(nameof(New))]
    public void New_sound_starts_and_ends_silent_and_is_not_clipped(ToneKind k)
    {
        var b = ToneSynth.Build(k, 100);
        int n = ToneSynth.SampleCount(k);
        Assert.Equal(0, S(b, 0));
        Assert.Equal(0, S(b, n - 1));
        int clipped = 0;
        for (int i = 0; i < n; i++) if (Math.Abs((int)S(b, i)) >= 32767) clipped++;
        Assert.Equal(0, clipped);
    }

    [Fact]
    public void Ambient_sounds_are_quiet()
    {
        Assert.True(ToneSynth.Gain(ToneKind.Snore) <= 0.4);
        Assert.True(ToneSynth.Gain(ToneKind.Purr) <= 0.5);
        Assert.True(ToneSynth.Gain(ToneKind.Thud) < ToneSynth.Gain(ToneKind.ThudHard));
        Assert.True(ToneSynth.DurationMs(ToneKind.Thud) < ToneSynth.DurationMs(ToneKind.ThudHard));
    }

    [Fact]
    public void All_sounds_differ()
    {
        var all = Enum.GetValues<ToneKind>().Select(k => ToneSynth.Build(k, 100)).ToList();
        for (int i = 0; i < all.Count; i++)
            for (int j = i + 1; j < all.Count; j++)
                Assert.NotEqual(all[i], all[j]);
    }

    [Fact]
    public void Original_tones_keep_their_lengths()
    {
        Assert.Equal(2205, ToneSynth.SampleCount(ToneKind.Bubble));
        Assert.Equal(2646, ToneSynth.SampleCount(ToneKind.Eat));
        Assert.Equal(3307, ToneSynth.SampleCount(ToneKind.Petting));
    }

    // ---- species voices ----

    [Theory]
    [InlineData(null, PetVoice.Cat)]
    [InlineData("", PetVoice.Cat)]
    [InlineData("builtin:hamster", PetVoice.Hamster)]
    [InlineData("builtin:dog", PetVoice.Dog)]
    [InlineData("builtin:gecko", PetVoice.Gecko)]
    [InlineData("builtin:goose", PetVoice.Goose)]
    [InlineData("builtin:fox", PetVoice.Fox)]
    [InlineData("builtin:redpanda", PetVoice.RedPanda)]
    [InlineData("builtin:panda", PetVoice.Panda)]
    [InlineData("builtin:monkey", PetVoice.Monkey)]
    [InlineData("builtin:capybara", PetVoice.Capybara)]
    [InlineData("builtin:hedgehog", PetVoice.Hedgehog)]
    [InlineData("builtin:sheep", PetVoice.Sheep)]
    [InlineData("builtin:otter", PetVoice.Otter)]
    [InlineData("builtin:axolotl", PetVoice.Axolotl)]
    [InlineData("builtin:dragon", PetVoice.Dragon)]
    [InlineData("builtin:snake", PetVoice.Snake)]
    [InlineData("calico", PetVoice.Silent)]
    [InlineData("builtin:unknown", PetVoice.Silent)]
    [InlineData("Builtin:Dog", PetVoice.Silent)]
    public void Voice_for_skin(string? skin, PetVoice expected) => Assert.Equal(expected, PetVoices.ForSkin(skin));

    [Theory]
    [InlineData(PetVoice.Cat, ToneKind.Meow, ToneKind.MeowGreet)]
    [InlineData(PetVoice.Hamster, ToneKind.Squeak, ToneKind.SqueakGreet)]
    [InlineData(PetVoice.Dog, ToneKind.Woof, ToneKind.WoofGreet)]
    [InlineData(PetVoice.Gecko, ToneKind.Chirp, ToneKind.ChirpGreet)]
    [InlineData(PetVoice.Goose, ToneKind.Honk, ToneKind.HonkGreet)]
    [InlineData(PetVoice.Fox, ToneKind.FoxCall, ToneKind.FoxGreet)]
    [InlineData(PetVoice.RedPanda, ToneKind.RedPandaCall, ToneKind.RedPandaGreet)]
    [InlineData(PetVoice.Panda, ToneKind.PandaCall, ToneKind.PandaGreet)]
    [InlineData(PetVoice.Monkey, ToneKind.MonkeyCall, ToneKind.MonkeyGreet)]
    [InlineData(PetVoice.Capybara, ToneKind.CapybaraCall, ToneKind.CapybaraGreet)]
    [InlineData(PetVoice.Hedgehog, ToneKind.HedgehogCall, ToneKind.HedgehogGreet)]
    [InlineData(PetVoice.Sheep, ToneKind.SheepCall, ToneKind.SheepGreet)]
    [InlineData(PetVoice.Otter, ToneKind.OtterCall, ToneKind.OtterGreet)]
    [InlineData(PetVoice.Axolotl, ToneKind.AxolotlCall, ToneKind.AxolotlGreet)]
    [InlineData(PetVoice.Dragon, ToneKind.DragonCall, ToneKind.DragonGreet)]
    [InlineData(PetVoice.Snake, ToneKind.SnakeCall, ToneKind.SnakeGreet)]
    public void Each_species_has_its_own_call_and_greeting(PetVoice v, ToneKind call, ToneKind greet)
    {
        Assert.Equal(call, PetVoices.Sound(v, SoundCue.IdleCall));
        Assert.Equal(greet, PetVoices.Sound(v, SoundCue.Welcome));
        Assert.Equal(ToneKind.PickUp, PetVoices.Sound(v, SoundCue.PickUp));
        Assert.Equal(ToneKind.Snore, PetVoices.Sound(v, SoundCue.Snore));
    }

    [Fact]
    public void Cat_purrs_and_goose_honks_when_petted()
    {
        Assert.Equal(ToneKind.Purr, PetVoices.Sound(PetVoice.Cat, SoundCue.Petting));
        Assert.Equal(ToneKind.Honk, PetVoices.Sound(PetVoice.Goose, SoundCue.Petting));
        Assert.Equal(ToneKind.Petting, PetVoices.Sound(PetVoice.Dog, SoundCue.Petting));
    }

    [Fact]
    public void Only_the_goose_honks_on_happy()
    {
        Assert.Equal(ToneKind.Honk, PetVoices.Sound(PetVoices.ForSkin("builtin:goose"), SoundCue.Happy));
        foreach (var v in new[] { PetVoice.Cat, PetVoice.Hamster, PetVoice.Dog, PetVoice.Gecko, PetVoice.Silent })
            Assert.Null(PetVoices.Sound(v, SoundCue.Happy));
    }

    [Fact]
    public void Skin_packs_have_no_voice()
    {
        foreach (var cue in new[] { SoundCue.PickUp, SoundCue.Welcome, SoundCue.Snore, SoundCue.IdleCall, SoundCue.Happy })
            Assert.Null(PetVoices.Sound(PetVoice.Silent, cue));
        // Plain effect sounds and the original petting tone stay.
        Assert.Equal(ToneKind.Petting, PetVoices.Sound(PetVoice.Silent, SoundCue.Petting));
        Assert.Equal(ToneKind.Thud, PetVoices.Sound(PetVoice.Silent, SoundCue.Land));
        Assert.Equal(ToneKind.ThudHard, PetVoices.Sound(PetVoice.Silent, SoundCue.LandHard));
        Assert.Equal(ToneKind.Grab, PetVoices.Sound(PetVoice.Silent, SoundCue.PrankGrab));
        Assert.Equal(ToneKind.Catch, PetVoices.Sound(PetVoice.Silent, SoundCue.ChaseCatch));
    }

    [Fact]
    public void Every_voice_and_cue_maps_without_throwing()
    {
        foreach (var v in Enum.GetValues<PetVoice>())
            foreach (var c in Enum.GetValues<SoundCue>())
                _ = PetVoices.Sound(v, c);
    }

    [Theory]
    [InlineData(0.0, null)]
    [InlineData(349.0, null)]
    [InlineData(350.0, SoundCue.Land)]
    [InlineData(899.0, SoundCue.Land)]
    [InlineData(900.0, SoundCue.LandHard)]
    [InlineData(5000.0, SoundCue.LandHard)]
    [InlineData(double.NaN, null)]
    [InlineData(double.PositiveInfinity, null)]
    public void Landing_cue(double speed, SoundCue? expected) =>
        Assert.Equal(expected, PetVoices.ForLanding(speed, ExpressionTuning.ImpactHardArtPxPerS));

    // ---- scheduler (fake clock, fixed random) ----

    private static TimeSpan Sec(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void Event_sounds_keep_a_min_gap()
    {
        var s = new SoundScheduler(() => 0);
        Assert.True(s.TryEvent(Sec(10)));
        Assert.False(s.TryEvent(Sec(10.1)));
        Assert.True(s.TryEvent(Sec(10.31)));
    }

    [Fact]
    public void Idle_call_at_most_once_per_five_minutes_per_pet()
    {
        var s = new SoundScheduler(() => 0);
        var calls = new List<double>();
        for (double t = 0; t <= 3600; t += 1)
            if (s.TryIdleCall(1, awake: true, Sec(t))) calls.Add(t);
        Assert.NotEmpty(calls);
        Assert.True(calls[0] >= 300);
        for (int i = 1; i < calls.Count; i++) Assert.True(calls[i] - calls[i - 1] >= 300);
    }

    [Fact]
    public void Idle_call_spread_makes_calls_rarer()
    {
        var s = new SoundScheduler(() => 0.999);
        var calls = 0;
        for (double t = 0; t <= 3600; t += 1)
            if (s.TryIdleCall(1, awake: true, Sec(t))) calls++;
        Assert.InRange(calls, 1, 4); // about every 15 minutes
    }

    [Fact]
    public void No_two_pets_call_within_a_minute()
    {
        var s = new SoundScheduler(() => 0);
        var calls = new List<double>();
        for (double t = 0; t <= 3600; t += 0.5)
            for (int pet = 0; pet < 5; pet++)
                if (s.TryIdleCall(pet, awake: true, Sec(t))) calls.Add(t);
        Assert.True(calls.Count >= 5);
        for (int i = 1; i < calls.Count; i++) Assert.True(calls[i] - calls[i - 1] >= 60, $"{calls[i - 1]} -> {calls[i]}");
    }

    [Fact]
    public void Idle_call_never_while_not_awake_and_waits_after_waking()
    {
        var s = new SoundScheduler(() => 0);
        s.TryIdleCall(1, true, Sec(0));
        for (double t = 1; t <= 1000; t += 1) Assert.False(s.TryIdleCall(1, awake: false, Sec(t)));
        Assert.False(s.TryIdleCall(1, true, Sec(1001)));
        Assert.False(s.TryIdleCall(1, true, Sec(1050)));
        Assert.True(s.TryIdleCall(1, true, Sec(1061)));
    }

    [Fact]
    public void Idle_call_waits_for_quiet()
    {
        var s = new SoundScheduler(() => 0);
        s.TryIdleCall(1, true, Sec(0));
        Assert.True(s.TryEvent(Sec(300)));
        Assert.False(s.TryIdleCall(1, true, Sec(301)));
        Assert.True(s.TryIdleCall(1, true, Sec(302)));
    }

    [Fact]
    public void Snore_every_twenty_to_forty_seconds_while_asleep()
    {
        var s = new SoundScheduler(() => 0.5);
        var snores = new List<double>();
        for (double t = 0; t <= 300; t += 0.5)
            if (s.TrySnore(1, asleep: true, Sec(t))) snores.Add(t);
        Assert.True(snores.Count >= 7);
        Assert.InRange(snores[0], 20, 40);
        for (int i = 1; i < snores.Count; i++) Assert.InRange(snores[i] - snores[i - 1], 20, 40.5);
    }

    [Fact]
    public void Snore_cadence_bounds_hold_for_any_random()
    {
        foreach (var r in new[] { 0.0, 0.999, double.NaN, -3, 7 })
        {
            var s = new SoundScheduler(() => r);
            double last = 0;
            for (double t = 0; t <= 200; t += 0.25)
                if (s.TrySnore(1, true, Sec(t)))
                {
                    Assert.InRange(t - last, 20, 40.25);
                    last = t;
                }
        }
    }

    [Fact]
    public void Waking_forgets_the_snore()
    {
        var s = new SoundScheduler(() => 0);
        s.TrySnore(1, true, Sec(0));
        Assert.False(s.TrySnore(1, false, Sec(25)));
        Assert.False(s.TrySnore(1, true, Sec(26)));
        Assert.False(s.TrySnore(1, true, Sec(45)));
        Assert.True(s.TrySnore(1, true, Sec(46)));
    }

    [Fact]
    public void Reset_and_forget_clear_timings()
    {
        var s = new SoundScheduler(() => 0);
        Assert.True(s.IsEmpty);
        s.TrySnore(1, true, Sec(0));
        s.TryIdleCall(1, true, Sec(0));
        s.Forget(1);
        Assert.True(s.IsEmpty);
        s.TryEvent(Sec(1));
        s.Reset();
        Assert.True(s.IsEmpty);
    }

    // ---- silence gates ----

    private static readonly SoundGateInputs Open = new(Enabled: true, Volume: 50, Fullscreen: false, UserPaused: false, SystemPaused: false, PetHidden: false);

    [Fact]
    public void Gate_open_plays_in_a_local_session()
    {
        Assert.True(SoundGate.Allows(Open, () => false));
        Assert.False(SoundGate.Allows(Open, () => true)); // remote session
    }

    public static IEnumerable<object[]> Closed() => new[]
    {
        new object[] { Open with { Enabled = false } },
        new object[] { Open with { Volume = 0 } },
        new object[] { Open with { Fullscreen = true } },
        new object[] { Open with { UserPaused = true } },
        new object[] { Open with { SystemPaused = true } }, // suspend, lock, display off, session disconnect
        new object[] { Open with { PetHidden = true } },
    };

    [Theory, MemberData(nameof(Closed))]
    public void Gate_silences_without_probing_the_session(SoundGateInputs g)
    {
        int probes = 0;
        Assert.False(SoundGate.Allows(g, () => { probes++; return false; }));
        Assert.Equal(0, probes);
    }
}
