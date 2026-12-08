using System.Runtime.InteropServices;
using DesktopPet.Core.Settings;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>D-23/D-02: RegisterHotKey carrier. Uses Ctrl+Alt+Shift+F9/F10 only, never the default combo.</summary>
public class HotkeyWindowTests
{
    private const uint WM_HOTKEY = 0x0312;
    private const HotkeyModifiers All = HotkeyModifiers.Alt | HotkeyModifiers.Ctrl | HotkeyModifiers.Shift;
    private static readonly HotkeyCombo F9 = new(All, 0x78);
    private static readonly HotkeyCombo F10 = new(All, 0x79);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll", EntryPoint = "FindWindowExW", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowEx(nint parent, nint after, string cls, string? title);

    [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint hWnd, char[] buf, int max);

    [DllImport("user32.dll", EntryPoint = "IsWindowVisible")]
    private static extern bool IsWindowVisible(nint hWnd);

    [Fact]
    public void Create_is_a_hidden_message_only_window()
    {
        using var w = HotkeyWindow.Create();
        var buf = new char[64];
        var n = GetClassName(w.Handle, buf, buf.Length);
        new string(buf, 0, n).ShouldBe("DesktopPet.HotkeyWindow");
        // Found as a child of HWND_MESSAGE (-3) => message-only.
        FindWindowEx(-3, 0, "DesktopPet.HotkeyWindow", null).ShouldBe(w.Handle);
        IsWindowVisible(w.Handle).ShouldBeFalse();
    }

    [Fact]
    public void Default_combo_round_trips_without_registering()
    {
        HotkeyCombo.TryParse("Ctrl+Alt+Shift+P", out var c).ShouldBeTrue();
        c.ShouldBe(HotkeyCombo.Default);
        c.Format().ShouldBe("Ctrl+Alt+Shift+P");
    }

    [Fact]
    public void Register_ok_sets_active()
    {
        using var w = HotkeyWindow.Create();
        w.Register(F9).ShouldBe(HotkeyRegisterResult.Ok);
        w.Active.ShouldBe(F9);
    }

    [Fact]
    public void Duplicate_from_second_instance_is_InUse()
    {
        using var a = HotkeyWindow.Create();
        using var b = HotkeyWindow.Create();
        a.Register(F9).ShouldBe(HotkeyRegisterResult.Ok);
        b.Register(F9).ShouldBe(HotkeyRegisterResult.InUse);
        b.Active.ShouldBeNull();
    }

    [Fact]
    public void Failed_change_keeps_previous_combo()
    {
        using var a = HotkeyWindow.Create();
        using var b = HotkeyWindow.Create();
        a.Register(F9).ShouldBe(HotkeyRegisterResult.Ok);
        b.Register(F10).ShouldBe(HotkeyRegisterResult.Ok);
        a.Register(F10).ShouldBe(HotkeyRegisterResult.InUse);
        a.Active.ShouldBe(F9);
        // F9 still held by a
        using var c = HotkeyWindow.Create();
        c.Register(F9).ShouldBe(HotkeyRegisterResult.InUse);
    }

    [Fact]
    public void Change_releases_old_combo()
    {
        using var a = HotkeyWindow.Create();
        using var b = HotkeyWindow.Create();
        a.Register(F9).ShouldBe(HotkeyRegisterResult.Ok);
        a.Register(F10).ShouldBe(HotkeyRegisterResult.Ok);
        b.Register(F9).ShouldBe(HotkeyRegisterResult.Ok);
    }

    [Fact]
    public void Suspend_releases_and_Resume_reacquires()
    {
        using var a = HotkeyWindow.Create();
        using var b = HotkeyWindow.Create();
        a.Register(F9).ShouldBe(HotkeyRegisterResult.Ok);
        a.Suspend();
        b.Register(F9).ShouldBe(HotkeyRegisterResult.Ok);
        b.Unregister();
        a.Resume().ShouldBe(HotkeyRegisterResult.Ok);
        using var c = HotkeyWindow.Create();
        c.Register(F9).ShouldBe(HotkeyRegisterResult.InUse);
    }

    [Fact]
    public void Suspend_resume_without_active_is_noop()
    {
        using var a = HotkeyWindow.Create();
        a.Suspend();
        a.Resume().ShouldBe(HotkeyRegisterResult.Ok);
    }

    [Fact]
    public void WM_HOTKEY_raises_Pressed_once_for_active_id_only()
    {
        using var a = HotkeyWindow.Create();
        var count = 0;
        a.Pressed += () => count++;
        a.Register(F9).ShouldBe(HotkeyRegisterResult.Ok);
        SendMessage(a.Handle, WM_HOTKEY, 1, 0);
        count.ShouldBe(1);
        SendMessage(a.Handle, WM_HOTKEY, 2, 0);
        count.ShouldBe(1);
        a.Unregister();
        SendMessage(a.Handle, WM_HOTKEY, 1, 0);
        count.ShouldBe(1);
    }

    [Fact]
    public void Throwing_subscriber_does_not_escape()
    {
        using var a = HotkeyWindow.Create();
        a.Pressed += () => throw new InvalidOperationException("boom");
        a.Register(F9).ShouldBe(HotkeyRegisterResult.Ok);
        Should.NotThrow(() => SendMessage(a.Handle, WM_HOTKEY, 1, 0));
    }

    [Fact]
    public void Dispose_releases_combo_is_idempotent_and_register_after_returns_Error()
    {
        var a = HotkeyWindow.Create();
        a.Register(F9).ShouldBe(HotkeyRegisterResult.Ok);
        a.Dispose();
        a.Dispose();
        a.Register(F9).ShouldBe(HotkeyRegisterResult.Error);
        using var b = HotkeyWindow.Create();
        b.Register(F9).ShouldBe(HotkeyRegisterResult.Ok);
    }
}
