using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// ADR 0019: the welcome window offers sound with its own checkbox, never ticked by the window itself, and the choice
/// goes through the same settings path as the tray item (so switching on previews, and nothing else changes the setting).
/// </summary>
public class FirstRunSoundGuardTests
{
    private static string App(string name) =>
        File.ReadAllText(Path.Combine(PetSources.FindRepoRoot(), "src", "DesktopPet.App", name));

    [Fact]
    public void Window_has_an_unticked_checkbox_that_is_not_a_bullet()
    {
        var axaml = App("FirstRunWindow.axaml");
        axaml.ShouldContain("<CheckBox x:Name=\"SoundCheckBox\"");
        axaml.ShouldNotContain("IsChecked");

        var code = App("FirstRunWindow.axaml.cs");
        code.ShouldContain("sound.Content = FirstRunCopy.SoundCheckbox;");
        code.ShouldContain("SoundsToggled?.Invoke(sound.IsChecked == true)");
        code.ShouldNotContain("IsChecked = true");
    }

    [Fact]
    public void App_shows_the_current_setting_before_listening_and_uses_the_shared_switch()
    {
        var app = App("App.axaml.cs");
        var show = app.IndexOf("win.SoundsChecked = SoundsSetting;", StringComparison.Ordinal);
        var listen = app.IndexOf("win.SoundsToggled +=", StringComparison.Ordinal);
        show.ShouldBeGreaterThan(0);
        listen.ShouldBeGreaterThan(show);
        app.ShouldContain("private bool SoundsSetting => _session.Current.Sound?.Enabled ?? false;");
        app.ShouldContain("SetSounds(on, out var error);");
        app.ShouldContain("private void ToggleSound() => SetSounds(");
        app.ShouldContain("with { Enabled = on }");
    }

    [Fact]
    public void Open_window_follows_the_setting_and_shows_why_a_save_failed()
    {
        var app = App("App.axaml.cs");
        app.ShouldContain("_session.Changed += follow;");
        app.ShouldContain("_session.Changed -= follow;");
        app.ShouldContain("win.ShowSoundError(error);");
        app.ShouldContain("finally { win.SoundsChecked = SoundsSetting; }");
        App("FirstRunWindow.axaml").ShouldContain("x:Name=\"SoundErrorText\"");
    }
}
