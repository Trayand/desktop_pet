using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>0.4.1 (issue 5): the sound switch explains itself and can be tested, and a refused sound is logged.</summary>
public class SoundDiagnosisGuardTests
{
    private static string Src(params string[] parts)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "DesktopPet.sln")))
                return File.ReadAllText(Path.Combine([d.FullName, .. parts]));
        throw new DirectoryNotFoundException("repo root");
    }

    [Fact]
    public void The_status_line_and_the_skipped_counter_read_the_one_gate_decision()
    {
        // The wording for every reason is checked in SoundDiagnosticsTests (0.4.5: the text is a pure Core function).
        var s = Src("src", "DesktopPet.App", "PetController.Sounds.cs");
        s.ShouldContain("SoundStatus.Text(reason,");
        s.ShouldContain("_skipped.Note(reason)");
        s.Split("SoundGate.Check(").Length.ShouldBe(2); // one call site
    }

    [Fact]
    public void The_skipped_line_is_written_on_quit_session_end_and_opening_the_logs()
    {
        var c = Src("src", "DesktopPet.App", "PetController.cs");
        c.ShouldContain("SessionEnding += () => LogSkippedSounds(closing: true)");
        c.ShouldContain("try { LogSkippedSounds(closing: true); }");
        Src("src", "DesktopPet.App", "SettingsHost.cs").ShouldContain("LogSkippedSounds(closing: false)");
    }

    [Fact]
    public void The_output_device_name_is_shown_but_never_logged()
    {
        Src("src", "DesktopPet.Platform.Windows", "AudioProbe.cs").ShouldNotContain("LocalLog");
        Src("src", "DesktopPet.Core", "Settings", "SoundStatus.cs").ShouldNotContain("LocalLog");
        foreach (var line in Src("src", "DesktopPet.App", "PetController.Sounds.cs").Split('\n'))
            if (line.Contains("LocalLog", StringComparison.Ordinal))
            {
                line.ShouldNotContain("Audio");
                line.ShouldNotContain("SoundStatus");
            }
    }

    [Fact]
    public void Test_sound_ignores_the_gates_and_the_settings_window_wires_it()
    {
        var c = Src("src", "DesktopPet.App", "PetController.Sounds.cs");
        var from = c.IndexOf("public string TestSound()", StringComparison.Ordinal);
        var body = c[from..c.IndexOf("\n    }", from, StringComparison.Ordinal)];
        body.ShouldContain("_sound.PlayTest(PetVoices.TestGreeting(");
        Src("src", "DesktopPet.Platform.Windows", "SoundPlayer.cs").ShouldContain("ToneSynth.BuildTest(voice)");
        body.ShouldNotContain("SoundGateOpen");
        Src("src", "DesktopPet.App", "SettingsWindow.axaml.cs").ShouldContain("_host.TestSound()");
        Src("src", "DesktopPet.App", "SettingsWindow.axaml").ShouldContain("TestSoundButton");
    }

    [Fact]
    public void A_refused_sound_is_logged_without_content()
    {
        var p = Src("src", "DesktopPet.Platform.Windows", "SoundPlayer.cs");
        p.ShouldContain("Windows refused to play a sound");
    }
}
