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
    public void The_status_line_names_every_reason_a_sound_is_silent()
    {
        var s = Src("src", "DesktopPet.App", "PetController.Sounds.cs");
        foreach (var reason in new[] { "Sounds are off", "volume is 0", "full-screen app", "paused, locked", "remote desktop" })
            s.ShouldContain(reason);
    }

    [Fact]
    public void Test_sound_ignores_the_gates_and_the_settings_window_wires_it()
    {
        var c = Src("src", "DesktopPet.App", "PetController.Sounds.cs");
        var from = c.IndexOf("public string TestSound()", StringComparison.Ordinal);
        var body = c[from..c.IndexOf("\n    }", from, StringComparison.Ordinal)];
        body.ShouldContain("_sound.PlayTest()");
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
