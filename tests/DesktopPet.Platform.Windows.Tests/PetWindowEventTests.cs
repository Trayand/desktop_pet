using System.Runtime.InteropServices;
using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>D-28: WndProc messages map to a single WorldEvent callback.</summary>
public class PetWindowEventTests
{
    private const uint WM_POWERBROADCAST = 0x0218, WM_WTSSESSION_CHANGE = 0x02B1, WM_SETTINGCHANGE = 0x001A,
        WM_DISPLAYCHANGE = 0x007E, WM_DPICHANGED = 0x02E0;

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll", EntryPoint = "RegisterWindowMessageW", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    private static readonly Guid DisplayStateGuid = new(0x6FE69556, 0x704A, 0x47A0, 0x8F, 0x24, 0xC2, 0x8D, 0x93, 0x6F, 0xDA, 0x47);

    private static (PetWindow w, List<WorldEvent> events) Make()
    {
        var w = PetWindow.Create();
        var events = new List<WorldEvent>();
        w.WorldEventRaised += events.Add;
        return (w, events);
    }

    [Theory]
    [InlineData(0x0011, 0, 1)] // WM_QUERYENDSESSION
    [InlineData(0x0016, 1, 1)] // WM_ENDSESSION, the session is ending
    [InlineData(0x0016, 0, 0)] // WM_ENDSESSION, the shutdown was cancelled
    public void Session_end_messages_raise_SessionEnding(int msg, int wParam, int expected)
    {
        var (w, _) = Make();
        using (w)
        {
            var raised = 0;
            w.SessionEnding += () => raised++;
            var result = SendMessage(w.Hwnd, (uint)msg, wParam, 0);
            raised.ShouldBe(expected);
            if (msg == 0x0011) result.ShouldNotBe(0); // the shutdown is not refused
        }
    }

    [Theory]
    [InlineData(0x12)]
    [InlineData(0x7)]
    [InlineData(0x6)]
    public void Resume_codes_raise_PowerResume_once(int code)
    {
        var (w, ev) = Make();
        using (w)
        {
            SendMessage(w.Hwnd, WM_POWERBROADCAST, code, 0).ShouldBe(1);
            ev.ShouldBe(new[] { WorldEvent.PowerResume });
        }
    }

    [Fact]
    public void Suspend_raises_PowerSuspend()
    {
        var (w, ev) = Make();
        using (w)
        {
            SendMessage(w.Hwnd, WM_POWERBROADCAST, 0x4, 0).ShouldBe(1);
            ev.ShouldBe(new[] { WorldEvent.PowerSuspend });
        }
    }

    [Fact]
    public void Session_lock_unlock_mapped_and_others_ignored()
    {
        var (w, ev) = Make();
        using (w)
        {
            SendMessage(w.Hwnd, WM_WTSSESSION_CHANGE, 0x7, 1);
            SendMessage(w.Hwnd, WM_WTSSESSION_CHANGE, 0x8, 1);
            SendMessage(w.Hwnd, WM_WTSSESSION_CHANGE, 0x5, 1);
            ev.ShouldBe(new[] { WorldEvent.SessionLock, WorldEvent.SessionUnlock });
        }
    }

    [Fact]
    public void Session_disconnect_maps_to_lock_and_only_0x8_unlocks()
    {
        var (w, ev) = Make();
        using (w)
        {
            var observed = new List<int>();
            w.SessionCodeObserved += observed.Add;
            foreach (var code in new nint[] { 0x1, 0x2, 0x3, 0x4, 0x5, 0x7, 0x8 })
                SendMessage(w.Hwnd, WM_WTSSESSION_CHANGE, code, 1);
            observed.ShouldBe(new[] { 1, 2, 3, 4, 5, 7, 8 });
            ev.ShouldBe(new[]
            {
                WorldEvent.SessionLock, WorldEvent.SessionLock, WorldEvent.SessionLock, WorldEvent.SessionUnlock,
            });
        }
    }

    [Fact]
    public void SettingChange_only_workarea_raises()
    {
        var (w, ev) = Make();
        using (w)
        {
            SendMessage(w.Hwnd, WM_SETTINGCHANGE, 47, 0);
            SendMessage(w.Hwnd, WM_SETTINGCHANGE, 0, 0);
            ev.ShouldBe(new[] { WorldEvent.WorkAreaChange });
        }
    }

    [Fact]
    public void TaskbarCreated_raises()
    {
        var (w, ev) = Make();
        using (w)
        {
            SendMessage(w.Hwnd, RegisterWindowMessage("TaskbarCreated"), 0, 0);
            ev.ShouldBe(new[] { WorldEvent.TaskbarCreated });
        }
    }

    [Fact]
    public void Display_and_dpi_raise_event_and_legacy_action()
    {
        var (w, ev) = Make();
        using (w)
        {
            var legacy = 0;
            w.DisplayChanged += () => legacy++;
            SendMessage(w.Hwnd, WM_DISPLAYCHANGE, 32, 0);
            SendMessage(w.Hwnd, WM_DPICHANGED, 0, 0);
            ev.ShouldBe(new[] { WorldEvent.DisplayChange, WorldEvent.DpiChange });
            legacy.ShouldBe(2);
        }
    }

    private static nint MakeSetting(Guid g, byte data)
    {
        var p = Marshal.AllocHGlobal(32);
        Marshal.Copy(g.ToByteArray(), 0, p, 16);
        Marshal.WriteInt32(p, 16, 1);
        Marshal.WriteByte(p, 20, data);
        return p;
    }

    [Fact]
    public void PowerSetting_display_state_maps_off_and_on_and_rejects_others()
    {
        var (w, ev) = Make();
        using (w)
        {
            var off = MakeSetting(DisplayStateGuid, 0);
            var on = MakeSetting(DisplayStateGuid, 1);
            var other = MakeSetting(Guid.NewGuid(), 0);
            try
            {
                SendMessage(w.Hwnd, WM_POWERBROADCAST, 0x8013, off);
                SendMessage(w.Hwnd, WM_POWERBROADCAST, 0x8013, on);
                SendMessage(w.Hwnd, WM_POWERBROADCAST, 0x8013, other);
                SendMessage(w.Hwnd, WM_POWERBROADCAST, 0x8013, 0);
                ev.ShouldBe(new[] { WorldEvent.DisplayOff, WorldEvent.DisplayOn });
            }
            finally
            {
                Marshal.FreeHGlobal(off); Marshal.FreeHGlobal(on); Marshal.FreeHGlobal(other);
            }
        }
    }

    [Fact]
    public void Throwing_subscriber_does_not_propagate()
    {
        var w = PetWindow.Create();
        using (w)
        {
            w.WorldEventRaised += _ => throw new NullReferenceException();
            Should.NotThrow(() => SendMessage(w.Hwnd, WM_SETTINGCHANGE, 47, 0));
        }
    }
}
