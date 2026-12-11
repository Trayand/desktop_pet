using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// 0.2.0 sounds: source guards for the App wiring. Every sound goes through PlayTone, PlayTone applies the shared
/// silence gates, the sound code adds no timer, thread, wake or environment seam, and there are no footsteps.
/// </summary>
public class SoundWiringGuardTests
{
    private static string AppDir => Path.Combine(PetSources.FindRepoRoot(), "src", "DesktopPet.App");
    private static string App(string name) => File.ReadAllText(Path.Combine(AppDir, name));
    private static int Count(string s, string token) => Regex.Matches(s, Regex.Escape(token)).Count;

    [Fact]
    public void PlayTone_applies_the_shared_gates()
    {
        var c = App("PetController.cs");
        var at = c.IndexOf("private void PlayTone(ToneKind kind)", StringComparison.Ordinal);
        at.ShouldBeGreaterThan(0);
        var body = c.Substring(at, c.IndexOf('}', at) - at);
        body.ShouldContain("!SoundGateOpen()");
        body.ShouldContain("AllPetsHidden");
    }

    [Fact]
    public void Only_PlayTone_reaches_the_player()
    {
        var u = PetSources.Controller();
        Count(u, "_sound.Play(").ShouldBe(1);
        Count(u, "HostSound.Play(").ShouldBe(0);
    }

    [Fact]
    public void Gate_covers_off_fullscreen_pause_lock_and_remote()
    {
        var s = App("PetController.Sounds.cs");
        s.ShouldContain("_sound.Enabled && _sound.Volume > 0");
        s.ShouldContain("_fsMonitors.Count > 0");
        s.ShouldContain("HideReason.Fullscreen");
        s.ShouldContain("UserPaused: Primary._paused");
        s.ShouldContain("SystemPaused: _pause.IsPaused"); // suspend, lock, display off, session disconnect
        s.ShouldContain("SessionProbe.IsRemote()");
    }

    [Fact]
    public void Sound_code_adds_no_timer_thread_wake_or_env_seam()
    {
        foreach (var name in new[] { "PetController.Sounds.cs", "PetInstance.Sounds.cs" })
        {
            var s = App(name);
            foreach (var token in new[] { "Timer", "Thread", "Task.", "_loop.", "ScheduleAll(", "ScheduleNext(", "Environment.", "async ", "await " })
                Count(s, token).ShouldBe(0, $"{name}: {token}");
        }
    }

    [Fact]
    public void Ambient_sounds_ride_the_existing_tick_once()
    {
        var c = App("PetController.cs");
        Count(c, "TickSounds(now);").ShouldBe(1);
        Count(PetSources.Controller(), "TickSounds(").ShouldBe(2); // the call and the definition
        App("PetController.Sounds.cs").ShouldContain("if (!SoundsOn)");
    }

    [Fact]
    public void Each_pet_hook_is_wired_once()
    {
        var u = PetSources.Controller();
        foreach (var hook in new[] { "SoundPickUp();", "SoundWelcome();", "SoundPrankGrab();", "SoundChaseCatch();", "PlayCue(SoundCue.Petting);" })
            Count(u, hook).ShouldBe(1, hook);
        Count(u, "SoundHappy();").ShouldBe(2); // hover heart, prank-end cheer
        Count(u, "SoundLanding(_agent.LastImpactSpeedArt)").ShouldBe(1);
    }

    [Fact]
    public void No_footsteps()
    {
        var u = PetSources.Controller();
        u.ShouldNotContain("Footstep", Case.Insensitive);
        Enum.GetNames<DesktopPet.Core.Settings.ToneKind>().ShouldNotContain(n => n.Contains("Step", StringComparison.OrdinalIgnoreCase));
    }
}
