using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>ADR 0016: the Settings Restart to update button is wired and only acts when an update is staged.</summary>
public class RestartToUpdateGuardTests
{
    private static string Read(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) dir = dir.Parent;
        dir.ShouldNotBeNull();
        return File.ReadAllText(Path.Combine(new[] { dir!.FullName }.Concat(parts).ToArray()));
    }

    [Fact]
    public void Button_exists_is_hidden_by_default_and_wired_to_the_host()
    {
        var axaml = Read("src", "DesktopPet.App", "SettingsWindow.axaml");
        axaml.ShouldContain("x:Name=\"RestartUpdateButton\"");
        axaml.ShouldContain("Content=\"Restart to update\" IsVisible=\"False\"");
        var cs = Read("src", "DesktopPet.App", "SettingsWindow.axaml.cs");
        cs.ShouldContain("_restartUpdate.Click += (_, _) => host.RestartToUpdate();");
        cs.ShouldContain("_restartUpdate.IsVisible = _host.UpdateReady;");
    }

    [Fact]
    public void Host_only_restarts_when_staged_and_app_uses_the_tray_path()
    {
        var host = Read("src", "DesktopPet.App", "SettingsHost.cs");
        host.ShouldContain("_updates?.Status == UpdateStatus.Staged");
        host.ShouldContain("if (UpdateReady) RestartToUpdateAction?.Invoke();");
        var app = Read("src", "DesktopPet.App", "App.axaml.cs");
        app.ShouldContain("_settingsHost.RestartToUpdateAction = () => { _restartAfterQuit = true; Quit(\"update\"); };");
    }
}
