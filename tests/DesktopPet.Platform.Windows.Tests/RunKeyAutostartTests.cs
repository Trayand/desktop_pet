using DesktopPet.Core.Settings;
using Microsoft.Win32;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public sealed class RunKeyAutostartTests : IDisposable
{
    private readonly string _id = Guid.NewGuid().ToString("N");
    private string Root => @"Software\DesktopPetTests\" + _id;
    private string Run => Root + @"\Run";
    private string Approved => Root + @"\Approved";
    private RunKeyAutostart Make() => new(Run, Approved);
    private const string Cmd = "\"C:\\x\\Update.exe\" --processStart DesktopPet.exe";

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(Root, throwOnMissingSubKey: false);

    [Fact]
    public void TestPathsAreNotTheRealKeys()
    {
        Assert.NotEqual(RunKeyAutostart.DefaultRunKeyPath, Run);
        Assert.NotEqual(RunKeyAutostart.DefaultApprovedKeyPath, Approved);
    }

    [Fact]
    public void SetReadRemoveRoundTrip()
    {
        var a = Make();
        Assert.False(a.IsPresent());
        a.Set(Cmd);
        Assert.True(a.IsPresent());
        Assert.Equal(Cmd, a.ReadValue());
        a.Remove();
        Assert.False(a.IsPresent());
    }

    [Fact]
    public void RemoveWhenAbsentDoesNotThrow()
    {
        Make().Remove();
        Registry.CurrentUser.CreateSubKey(Run).Dispose();
        Make().Remove();
    }

    [Fact]
    public void SetRejectsEmpty() => Assert.Throws<ArgumentException>(() => Make().Set(""));

    [Fact]
    public void SetRejectsTooLong() => Assert.Throws<ArgumentException>(() => Make().Set(new string('a', 1025)));

    [Fact]
    public void SetRejectsControlCharacter() => Assert.Throws<ArgumentException>(() => Make().Set("a\nb"));

    [Fact]
    public void ValueNameIsAlwaysDesktopPet()
    {
        Make().Set(Cmd);
        using var k = Registry.CurrentUser.OpenSubKey(Run)!;
        Assert.Equal(new[] { AutostartCommand.RunValueName }, k.GetValueNames());
    }

    public static TheoryData<byte[]?, bool> ApprovedCases => new()
    {
        { null, false },
        { Array.Empty<byte>(), false },
        { new byte[] { 0x02, 0, 0 }, false },
        { new byte[] { 0x06, 0, 0 }, false },
        { new byte[] { 0x03, 0, 0 }, true },
    };

    [Theory]
    [MemberData(nameof(ApprovedCases))]
    public void StartupApprovedParsing(byte[]? data, bool expected) => Assert.Equal(expected, StartupApproved.IsDisabled(data));

    [Fact]
    public void IsDisabledInTaskManagerReadsApprovedKey()
    {
        var a = Make();
        Assert.False(a.IsDisabledInTaskManager());
        using (var k = Registry.CurrentUser.CreateSubKey(Approved))
            k.SetValue(AutostartCommand.RunValueName, new byte[] { 0x03, 0, 0, 0 }, RegistryValueKind.Binary);
        Assert.True(a.IsDisabledInTaskManager());
    }

    [Fact]
    public void RemoveApprovedEntryDeletesOnlyDesktopPetValue()
    {
        using (var k = Registry.CurrentUser.CreateSubKey(Approved))
        {
            k.SetValue(AutostartCommand.RunValueName, new byte[] { 0x03, 0, 0, 0 }, RegistryValueKind.Binary);
            k.SetValue("Other", new byte[] { 0x02, 0, 0, 0 }, RegistryValueKind.Binary);
        }
        var a = Make();
        Assert.True(a.IsDisabledInTaskManager());
        a.RemoveApprovedEntry();
        Assert.False(a.IsDisabledInTaskManager());
        using var r = Registry.CurrentUser.OpenSubKey(Approved)!;
        Assert.Equal(new[] { "Other" }, r.GetValueNames());
    }

    [Fact]
    public void RemoveApprovedEntryMissingKeyOrValueDoesNotThrow()
    {
        Make().RemoveApprovedEntry();
        Registry.CurrentUser.CreateSubKey(Approved).Dispose();
        Make().RemoveApprovedEntry();
    }

    [Fact]
    public void RemoveApprovedEntryLeavesRunValueAlone()
    {
        var a = Make();
        a.Set(Cmd);
        using (var k = Registry.CurrentUser.CreateSubKey(Approved))
            k.SetValue(AutostartCommand.RunValueName, new byte[] { 0x03, 0, 0, 0 }, RegistryValueKind.Binary);
        a.RemoveApprovedEntry();
        Assert.Equal(Cmd, a.ReadValue());
    }

#if DEBUG
    [Fact]
    public void OverrideHonouredOnlyUnderDesktopPetPrefix()
    {
        Assert.Equal(RunKeyAutostart.DefaultRunKeyPath, RunKeyAutostart.ResolveForCurrentUser(@"Software\Evil\Run").RunKeyPath);
        Assert.Equal(RunKeyAutostart.DefaultRunKeyPath, RunKeyAutostart.ResolveForCurrentUser(null).RunKeyPath);
        Assert.Equal(RunKeyAutostart.DefaultRunKeyPath, RunKeyAutostart.ResolveForCurrentUser(@"Software\DesktopPet\..\Microsoft").RunKeyPath);
        Assert.Equal(@"Software\DesktopPetTests\x", RunKeyAutostart.ResolveForCurrentUser(@"Software\DesktopPetTests\x").RunKeyPath);
    }
#endif
}
