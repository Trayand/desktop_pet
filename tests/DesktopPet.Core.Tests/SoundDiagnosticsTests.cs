using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>0.4.5 (ADR 0017): why a sound is silent, what Settings says about it, what is counted and the test tone.</summary>
public class SoundDiagnosticsTests
{
    private static readonly SoundGateInputs Open = new(Enabled: true, Volume: 50, Fullscreen: false, UserPaused: false, SystemPaused: false, PetHidden: false);

    public static IEnumerable<object[]> Reasons() => new[]
    {
        new object[] { Open with { Enabled = false }, SoundSilence.Off },
        new object[] { Open with { Volume = 0 }, SoundSilence.VolumeZero },
        new object[] { Open with { Fullscreen = true, UserPaused = true }, SoundSilence.FullscreenApp },
        new object[] { Open with { UserPaused = true }, SoundSilence.Paused },
        new object[] { Open with { SystemPaused = true }, SoundSilence.SystemPaused },
        new object[] { Open with { PetHidden = true }, SoundSilence.PetHidden },
    };

    [Theory, MemberData(nameof(Reasons))]
    public void Gate_gives_the_first_reason_without_probing_the_session(SoundGateInputs g, SoundSilence expected)
    {
        var probes = 0;
        SoundGate.Check(g, () => { probes++; return true; }).ShouldBe(expected);
        probes.ShouldBe(0);
    }

    [Fact]
    public void Gate_probes_the_session_last()
    {
        SoundGate.Check(Open, () => false).ShouldBe(SoundSilence.None);
        SoundGate.Check(Open, () => true).ShouldBe(SoundSilence.Remote);
    }

    [Theory]
    [InlineData(SoundSilence.None, "Sounds are on")]
    [InlineData(SoundSilence.Off, "Sounds are off")]
    [InlineData(SoundSilence.VolumeZero, "volume is 0")]
    [InlineData(SoundSilence.FullscreenApp, "full-screen app")]
    [InlineData(SoundSilence.Paused, "paused, locked")]
    [InlineData(SoundSilence.SystemPaused, "paused, locked")]
    [InlineData(SoundSilence.PetHidden, "pets are hidden")]
    [InlineData(SoundSilence.Remote, "remote desktop")]
    public void The_status_line_names_every_reason_a_sound_is_silent(SoundSilence reason, string words) =>
        SoundStatus.Text(reason, null).ShouldContain(words);

    private static readonly AudioOutputState Fine = new(true, "Speakers (Test)", false, 0.5f, false, 1f);

    [Fact]
    public void The_status_line_names_the_output_device()
    {
        var line = SoundStatus.Text(SoundSilence.None, Fine);
        line.ShouldStartWith("Sounds are on. ");
        line.ShouldEndWith("Output: Speakers (Test).");
        line.ShouldNotContain("muted");
    }

    public static IEnumerable<object[]> Problems() => new[]
    {
        new object[] { Fine with { DeviceMuted = true }, "output device is muted" },
        new object[] { Fine with { DeviceVolume = 0f }, "output device's volume is 0" },
        new object[] { Fine with { AppMuted = true }, "muted in the Windows volume mixer" },
        new object[] { Fine with { AppVolume = 0f }, "volume in the Windows volume mixer is 0" },
        new object[] { new AudioOutputState(HasDevice: false), "no output device" },
    };

    [Theory, MemberData(nameof(Problems))]
    public void Muted_or_zero_is_said_in_the_status_and_after_a_test(AudioOutputState audio, string words)
    {
        var line = SoundStatus.Text(SoundSilence.None, audio);
        line.ShouldContain("you will not hear them");
        line.ShouldContain(words);
        SoundStatus.TestResult(true, audio).ShouldContain(words);
        SoundStatus.Text(SoundSilence.Paused, audio).ShouldContain(words);
    }

    [Fact]
    public void Unread_values_are_not_reported_as_muted()
    {
        SoundStatus.Text(SoundSilence.None, new AudioOutputState(true)).ShouldBe(SoundStatus.Text(SoundSilence.None, null));
        SoundStatus.TestResult(true, null).ShouldContain("If you heard nothing");
        SoundStatus.TestResult(false, Fine).ShouldContain("Windows would not play the sound");
    }

    private static readonly MonitorInfo[] Screens =
    {
        new(0, new PxRect(-1920, 0, 0, 1080), new PxRect(-1920, 0, 0, 1040), 96, false),
        new(1, new PxRect(0, 0, 1920, 1080), new PxRect(0, 0, 1920, 1040), 96, true),
    };

    [Fact]
    public void The_full_screen_monitor_is_named()
    {
        SoundStatus.ScreenNames(Screens, new HashSet<int> { 1 }).ShouldBe("the main screen");
        SoundStatus.ScreenNames(Screens, new HashSet<int> { 0 }).ShouldBe("screen 1 (left of the main screen)");
        SoundStatus.ScreenNames(Screens, new HashSet<int> { 0, 1 }).ShouldBe("the main screen and screen 1 (left of the main screen)");
        SoundStatus.ScreenNames(Screens, new HashSet<int>()).ShouldBeNull();
        SoundStatus.Text(SoundSilence.FullscreenApp, null, "the main screen").ShouldContain("in front on the main screen.");
    }

    [Fact]
    public void Skipped_sounds_are_counted_by_reason_and_reported_once()
    {
        var c = new SoundSkipCounter();
        c.Note(SoundSilence.FullscreenApp);
        c.Note(SoundSilence.FullscreenApp);
        c.Note(SoundSilence.MinGap);
        c.TakeSummary(closing: false).ShouldBe("Sounds skipped this session: 3 (full-screen app 2, too close together 1)");
        c.TakeSummary(closing: false).ShouldBeNull();
        c.TakeSummary(closing: true).ShouldBeNull();
        c.Note(SoundSilence.Paused);
        c.TakeSummary(closing: true).ShouldBe("Sounds skipped this session: 4 (full-screen app 2, paused 1, too close together 1)");
    }

    [Fact]
    public void Lines_while_running_are_bounded_and_the_closing_line_still_comes()
    {
        var c = new SoundSkipCounter();
        for (var i = 0; i < SoundSkipCounter.MaxLinesWhileRunning; i++)
        {
            c.Note(SoundSilence.MinGap);
            c.TakeSummary(closing: false).ShouldNotBeNull();
        }
        c.Note(SoundSilence.MinGap);
        c.TakeSummary(closing: false).ShouldBeNull();
        c.TakeSummary(closing: true).ShouldNotBeNull();
    }

    [Fact]
    public void Nothing_is_counted_for_a_played_sound_or_while_sounds_are_off()
    {
        var c = new SoundSkipCounter();
        c.Note(SoundSilence.None);
        c.Note(SoundSilence.Off);
        c.Note(SoundSilence.VolumeZero);
        c.TakeSummary(closing: true).ShouldBeNull();
    }

    private static short[] Samples(byte[] wav)
    {
        var samples = new short[(wav.Length - 44) / 2];
        Buffer.BlockCopy(wav, 44, samples, 0, samples.Length * 2);
        return samples;
    }

    [Fact]
    public void The_test_sound_is_leading_silence_then_the_pet_voice_at_a_fixed_level()
    {
        var lead = ToneSynth.SampleRate * 300 / 1000;
        foreach (var voice in Enum.GetValues<PetVoice>().Where(v => v != PetVoice.Silent))
        {
            var kind = PetVoices.Sound(voice, SoundCue.Welcome)!.Value;
            var wav = ToneSynth.BuildTest(kind);
            var samples = Samples(wav);
            var pet = Samples(ToneSynth.Build(kind, 100));

            BitConverter.ToInt32(wav, 4).ShouldBe(wav.Length - 8);
            BitConverter.ToInt32(wav, 40).ShouldBe(samples.Length * 2);
            samples.Length.ShouldBe(lead + pet.Length);
            samples.Take(lead).ShouldAllBe(v => v == 0);
            var peak = samples.Max(v => Math.Abs((int)v));
            Math.Abs(peak - 0.5 * 32767).ShouldBeLessThan(2, kind.ToString());

            // The same shape as the pet's own sound, only scaled.
            var scale = (double)peak / pet.Max(v => Math.Abs((int)v));
            pet.Select((v, i) => Math.Abs(samples[lead + i] - v * scale)).Max().ShouldBeLessThan(1.0, kind.ToString());
        }
    }

    [Fact]
    public void Test_sound_takes_the_pets_that_are_out_in_turn()
    {
        PetVoice[] petsOut = [PetVoice.Dog, PetVoice.Silent, PetVoice.Owl];
        Enumerable.Range(0, 4).Select(i => PetVoices.TestGreeting(petsOut, PetVoice.Frog, i))
            .ShouldBe([ToneKind.WoofGreet, ToneKind.OwlGreet, ToneKind.WoofGreet, ToneKind.OwlGreet]);
        PetVoices.TestGreeting(petsOut, PetVoice.Frog, -1).ShouldBe(ToneKind.OwlGreet); // a wrapped press count
    }

    [Fact]
    public void Test_sound_falls_back_to_the_first_pet_then_to_the_cat()
    {
        PetVoices.TestGreeting([], PetVoice.Frog, 3).ShouldBe(ToneKind.FrogGreet);
        PetVoices.TestGreeting([PetVoice.Silent], PetVoice.Silent, 0).ShouldBe(ToneKind.MeowGreet);
    }
}
