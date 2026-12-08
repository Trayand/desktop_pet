using System.Diagnostics;
using System.Runtime.InteropServices;
using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class WindowEventHookTests
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Msg
    {
        public nint hwnd;
        public uint message;
        public nint wParam;
        public nint lParam;
        public uint time;
        public int x;
        public int y;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekMessageW(out Msg msg, nint hWnd, uint min, uint max, uint remove);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Msg msg);

    [DllImport("user32.dll")]
    private static extern nint DispatchMessageW(ref Msg msg);

    private static void Pump(int ms, Func<bool>? until = null)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms)
        {
            while (PeekMessageW(out var m, 0, 0, 0, 1))
            {
                TranslateMessage(ref m);
                DispatchMessageW(ref m);
            }
            if (until?.Invoke() == true) return;
            Thread.Sleep(5);
        }
    }

    private static FrameBuffer Frame() => new() { Width = 4, Height = 4, Bgra = new byte[4 * 4 * 4] };

    private static void Provoke(PetWindow w)
    {
        w.Present(Frame(), new PxPoint(20, 20));
        w.SetVisible(false);
        w.SetVisible(true);
        w.Present(Frame(), new PxPoint(40, 40));
    }

    [Fact]
    public void CreateAndDispose_DoesNotThrow_AndIsIdempotent()
    {
        var hook = new WindowEventHook();
        hook.Dispose();
        Should.NotThrow(() => hook.Dispose());
    }

    [Fact]
    public void InProcessWindowActivity_RaisesEvents()
    {
        using var w = PetWindow.Create();
        using var hook = new WindowEventHook(skipOwnProcess: false);
        var seen = new List<(uint id, long hwnd)>();
        hook.EventReceived += (id, h) => seen.Add((id, h));

        Provoke(w);
        Pump(2000, () => seen.Any(e => e.id == WinEventIds.ObjectShow || e.id == WinEventIds.ObjectLocationChange));

        seen.ShouldContain(e => (e.id == WinEventIds.ObjectShow || e.id == WinEventIds.ObjectLocationChange)
                                && e.hwnd == (long)w.Hwnd);
    }

    [Fact]
    public void AfterDispose_NoFurtherEvents()
    {
        using var w = PetWindow.Create();
        var hook = new WindowEventHook(skipOwnProcess: false);
        var count = 0;
        hook.EventReceived += (_, _) => count++;
        hook.Dispose();

        Provoke(w);
        Pump(300);

        count.ShouldBe(0);
    }

    [Fact]
    public void ThrowingSubscriber_DoesNotBlockOthers()
    {
        using var w = PetWindow.Create();
        using var hook = new WindowEventHook(skipOwnProcess: false);
        var good = 0;
        hook.EventReceived += (_, _) => throw new InvalidOperationException("boom");
        hook.EventReceived += (_, _) => good++;

        Provoke(w);
        Pump(2000, () => good > 0);

        good.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void OnlyWindowLevelEvents_AreDelivered()
    {
        // Every delivered event carries a real top-level hwnd (child/object events are filtered natively).
        using var w = PetWindow.Create();
        using var hook = new WindowEventHook(skipOwnProcess: false);
        var seen = new List<(uint id, long hwnd)>();
        hook.EventReceived += (id, h) => seen.Add((id, h));

        Provoke(w);
        Pump(1000, () => seen.Count > 0);

        seen.Count.ShouldBeGreaterThan(0);
        seen.ShouldAllBe(e => e.hwnd != 0);
    }
}
