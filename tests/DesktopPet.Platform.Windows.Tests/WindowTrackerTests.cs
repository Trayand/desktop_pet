using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class WindowTrackerTests
{
    private sealed class Fixture
    {
        public TimeSpan Now = TimeSpan.FromSeconds(10);
        public Dictionary<long, PxRect> Frames = new();
        public long Foreground = 77;
        public WindowShellKind Shell = WindowShellKind.None;
        public int Pending;
        public WindowTracker Tracker;

        public Fixture()
        {
            Tracker = new WindowTracker(
                () => Now, null, startHook: false,
                frameReader: h => Frames.TryGetValue(h, out var f) ? f : null,
                shellClassifier: _ => Shell,
                foregroundReader: () => Foreground);
            Tracker.PendingChanged += () => Pending++;
        }

        public bool IsDue => Tracker.UntilDue(Now) is not null;
    }

    private static readonly PxRect A = new(100, 100, 500, 400);
    private static readonly PxRect B = new(130, 120, 530, 420);

    [Fact]
    public void Foreground_MarksPending_AndRaisesOnce()
    {
        var f = new Fixture();
        f.Shell = WindowShellKind.Desktop;
        var calls = new List<(long, bool)>();
        f.Tracker.ForegroundChanged += (id, d) => calls.Add((id, d));
        f.Tracker.OnWindowEvent(WinEventIds.SystemForeground, 77);
        calls.ShouldBe(new[] { (77L, true) });
        f.IsDue.ShouldBeTrue();
    }

    [Fact]
    public void MinimizeStart_RaisesAndMarksPending()
    {
        var f = new Fixture();
        var n = 0;
        f.Tracker.MinimizeStarted += () => n++;
        f.Tracker.OnWindowEvent(WinEventIds.SystemMinimizeStart, 1);
        n.ShouldBe(1);
        f.IsDue.ShouldBeTrue();
    }

    [Theory]
    [InlineData(WinEventIds.SystemMinimizeEnd)]
    [InlineData(WinEventIds.ObjectShow)]
    public void ReturnEvents_RaiseWindowsReturned(uint id)
    {
        var f = new Fixture();
        var n = 0;
        f.Tracker.WindowsReturned += () => n++;
        f.Tracker.OnWindowEvent(id, 1);
        n.ShouldBe(1);
        f.IsDue.ShouldBeTrue();
    }

    [Theory]
    [InlineData(WinEventIds.ObjectDestroy)]
    [InlineData(WinEventIds.ObjectHide)]
    [InlineData(WinEventIds.ObjectCloaked)]
    [InlineData(WinEventIds.ObjectUncloaked)]
    [InlineData(WinEventIds.SystemMoveSizeEnd)]
    public void DirtyEvents_MarkPending_AndRaisePendingChanged(uint id)
    {
        var f = new Fixture();
        f.Tracker.OnWindowEvent(id, 1);
        f.IsDue.ShouldBeTrue();
        f.Pending.ShouldBe(1);
    }

    [Fact]
    public void Destroy_RaisesWindowClosed_WithTheId_AndStillMarksDirty()
    {
        var f = new Fixture();
        var ids = new List<long>();
        f.Tracker.WindowClosed += ids.Add;
        f.Tracker.OnWindowEvent(WinEventIds.ObjectDestroy, 7);
        ids.ShouldBe(new long[] { 7 });
        f.IsDue.ShouldBeTrue();
        f.Pending.ShouldBe(1);
    }

    [Theory]
    [InlineData(WinEventIds.ObjectHide)]
    [InlineData(WinEventIds.ObjectCloaked)]
    [InlineData(WinEventIds.ObjectUncloaked)]
    [InlineData(WinEventIds.SystemMinimizeStart)]
    [InlineData(WinEventIds.SystemMinimizeEnd)]
    [InlineData(WinEventIds.ObjectShow)]
    [InlineData(WinEventIds.SystemMoveSizeEnd)]
    public void OtherEvents_NeverRaiseWindowClosed(uint id)
    {
        var f = new Fixture();
        var n = 0;
        f.Tracker.WindowClosed += _ => n++;
        f.Tracker.OnWindowEvent(id, 7);
        n.ShouldBe(0);
    }

    [Fact]
    public void ThrowingWindowClosedSubscriber_DoesNotStopOthersOrDirty()
    {
        var f = new Fixture();
        var good = 0;
        f.Tracker.WindowClosed += _ => throw new InvalidOperationException("boom");
        f.Tracker.WindowClosed += _ => good++;
        f.Tracker.OnWindowEvent(WinEventIds.ObjectDestroy, 7);
        good.ShouldBe(1);
        f.IsDue.ShouldBeTrue();
    }

    [Fact]
    public void RiddenMove_RaisesOnce_AndIdenticalFrameIgnored()
    {
        var f = new Fixture();
        f.Frames[5] = A;
        f.Tracker.SetRiddenWindow(5);
        var moves = new List<(long, PxRect, PxRect)>();
        f.Tracker.RiddenWindowMoved += (id, o, n) => moves.Add((id, o, n));

        f.Frames[5] = B;
        f.Tracker.OnWindowEvent(WinEventIds.ObjectLocationChange, 5);
        f.Tracker.OnWindowEvent(WinEventIds.ObjectLocationChange, 5);

        moves.ShouldBe(new[] { (5L, A, B) });
        f.IsDue.ShouldBeFalse();
    }

    [Fact]
    public void RiddenResize_AlsoMarksPending()
    {
        var f = new Fixture();
        f.Frames[5] = A;
        f.Tracker.SetRiddenWindow(5);
        f.Frames[5] = new PxRect(100, 100, 600, 400);
        f.Tracker.OnWindowEvent(WinEventIds.ObjectLocationChange, 5);
        f.IsDue.ShouldBeTrue();
    }

    [Fact]
    public void OtherMove_BandFilter()
    {
        var f = new Fixture();
        f.Tracker.SetPetBand(new PxRect(0, 0, 1000, 50));
        f.Frames[9] = new PxRect(0, 500, 200, 700);
        f.Tracker.OnWindowEvent(WinEventIds.ObjectLocationChange, 9);
        f.Frames[9] = new PxRect(10, 510, 210, 710);
        f.Tracker.OnWindowEvent(WinEventIds.ObjectLocationChange, 9);
        f.IsDue.ShouldBeFalse();

        f.Frames[9] = new PxRect(10, 20, 210, 220);
        f.Tracker.OnWindowEvent(WinEventIds.ObjectLocationChange, 9);
        f.IsDue.ShouldBeTrue();
    }

    [Fact]
    public void OtherMove_LeavingBand_MarksPending()
    {
        var f = new Fixture();
        f.Tracker.SetPetBand(new PxRect(0, 0, 1000, 50));
        f.Frames[9] = new PxRect(10, 20, 210, 220);
        f.Tracker.OnWindowEvent(WinEventIds.ObjectLocationChange, 9);
        f.Tracker.ClearPending();
        f.Frames[9] = new PxRect(10, 600, 210, 800);
        f.Tracker.OnWindowEvent(WinEventIds.ObjectLocationChange, 9);
        f.IsDue.ShouldBeTrue();
    }

    [Fact]
    public void UnreadableFrame_Ignored()
    {
        var f = new Fixture();
        f.Tracker.SetPetBand(new PxRect(0, 0, 1000, 1000));
        f.Tracker.OnWindowEvent(WinEventIds.ObjectLocationChange, 12345);
        f.IsDue.ShouldBeFalse();
    }

    [Fact]
    public void Cache_StaysBounded_AndKeepsWorking()
    {
        var f = new Fixture();
        f.Tracker.SetPetBand(new PxRect(0, 0, 10, 10));
        for (var i = 1; i <= 600; i++)
        {
            f.Frames[i] = new PxRect(1000 + i, 1000, 1100 + i, 1100);
            Should.NotThrow(() => f.Tracker.OnWindowEvent(WinEventIds.ObjectLocationChange, i));
        }
        f.IsDue.ShouldBeFalse();
    }

    [Fact]
    public void Debounce_Delegation()
    {
        var f = new Fixture();
        f.Tracker.MarkDirty();
        f.Tracker.UntilDue(f.Now).ShouldBe(EnumerationDebounce.Quiet);
        f.Tracker.TakeDue(f.Now).ShouldBeFalse();
        f.Now += TimeSpan.FromMilliseconds(100);
        f.Tracker.TakeDue(f.Now).ShouldBeTrue();
        f.Tracker.UntilDue(f.Now).ShouldBeNull();

        var before = f.Pending;
        f.Tracker.RequestAfter(f.Now, TimeSpan.FromMilliseconds(40));
        f.Pending.ShouldBe(before + 1);
        f.Tracker.UntilDue(f.Now).ShouldBe(TimeSpan.FromMilliseconds(40));
    }

    [Fact]
    public void RealHook_CreateDispose_AndNoOpAfter()
    {
        var t = new WindowTracker(() => TimeSpan.Zero);
        t.Dispose();
        Should.NotThrow(() => t.Dispose());
        var n = 0;
        t.PendingChanged += () => n++;
        t.WindowClosed += _ => n++;
        t.OnWindowEvent(WinEventIds.ObjectDestroy, 1);
        n.ShouldBe(0);
        t.UntilDue(TimeSpan.Zero).ShouldBeNull();
    }

    [Fact]
    public void ThrowingSubscriber_DoesNotBreakLaterEvents()
    {
        var f = new Fixture();
        var good = 0;
        f.Tracker.PendingChanged += () => throw new InvalidOperationException("boom");
        f.Tracker.PendingChanged += () => good++;
        f.Tracker.OnWindowEvent(WinEventIds.ObjectDestroy, 1);
        f.Tracker.OnWindowEvent(WinEventIds.ObjectHide, 1);
        good.ShouldBe(2);
    }
}
