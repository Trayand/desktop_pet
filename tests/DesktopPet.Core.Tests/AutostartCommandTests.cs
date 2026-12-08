using DesktopPet.Core.Settings;
using Xunit;

namespace DesktopPet.Core.Tests;

public class AutostartCommandTests
{
    private const string Local = @"C:\Users\u\AppData\Local";
    private const string CurExe = @"C:\Users\u\AppData\Local\DesktopPet\current\DesktopPet.exe";

    [Fact]
    public void BuildCurrentExe_is_quoted_path_only()
    {
        var v = AutostartCommand.BuildCurrentExe(CurExe);
        Assert.Equal("\"" + CurExe + "\"", v);
        Assert.DoesNotContain("--processStart", v);
        Assert.DoesNotContain("\" ", v);
    }

    [Fact]
    public void BuildCurrentExe_keeps_spaces_inside_the_quotes()
    {
        var p = @"C:\Users\First Last\AppData\Local\DesktopPet\current\DesktopPet.exe";
        Assert.Equal("\"" + p + "\"", AutostartCommand.BuildCurrentExe(p));
    }

    [Theory]
    [InlineData("C:\\a\"b\\DesktopPet.exe")]
    [InlineData("C:\\a\tb\\DesktopPet.exe")]
    [InlineData("C:\\a\nb\\DesktopPet.exe")]
    [InlineData("DesktopPet.exe")]
    [InlineData("")]
    public void BuildCurrentExe_rejects_bad_paths(string p) =>
        Assert.Throws<ArgumentException>(() => AutostartCommand.BuildCurrentExe(p));

    [Theory]
    [InlineData(@"C:\Users\u\AppData\Local\DesktopPet\current\")]
    [InlineData(@"C:\Users\u\AppData\Local\DesktopPet\current")]
    public void ResolveCurrent_succeeds_in_install_layout(string baseDir)
    {
        Assert.True(AutostartCommand.TryResolveCurrentExe(baseDir, Local + "\\", p => string.Equals(p, CurExe, StringComparison.OrdinalIgnoreCase), out var path));
        Assert.Equal(CurExe, path);
    }

    [Fact]
    public void ResolveCurrent_fails_when_exe_missing() =>
        Assert.False(AutostartCommand.TryResolveCurrentExe(@"C:\Users\u\AppData\Local\DesktopPet\current\", Local, _ => false, out _));

    [Theory]
    [InlineData(@"C:\src\desktop_pet\src\DesktopPet.App\bin\Debug\net10.0-windows10.0.17763.0\")]
    [InlineData(@"D:\Apps\DesktopPet\current\")]
    [InlineData(@"C:\Users\u\AppData\Local\DesktopPet\")]
    [InlineData(@"C:\Users\u\AppData\Local\DesktopPet\app\")]
    [InlineData(null)]
    [InlineData("")]
    public void ResolveCurrent_fails_outside_layout(string? baseDir) =>
        Assert.False(AutostartCommand.TryResolveCurrentExe(baseDir!, Local, _ => true, out _));

    [Fact]
    public void ResolveCurrent_fails_on_empty_local_appdata() =>
        Assert.False(AutostartCommand.TryResolveCurrentExe(@"C:\x\DesktopPet\current\", "", _ => true, out _));

    [Fact]
    public void Constants()
    {
        Assert.Equal("DesktopPet", AutostartCommand.RunValueName);
        Assert.Equal("Available in the installed version", AutostartCommand.DisabledReasonDev);
    }
}
