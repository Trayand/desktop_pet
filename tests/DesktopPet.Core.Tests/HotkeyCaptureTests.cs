using DesktopPet.Core.Settings;
using Xunit;

namespace DesktopPet.Core.Tests;

public class HotkeyCaptureTests
{
    private const HotkeyModifiers All = HotkeyModifiers.Ctrl | HotkeyModifiers.Alt | HotkeyModifiers.Shift;

    [Fact]
    public void NewCaptureIsIdle()
    {
        var c = new HotkeyCapture();
        Assert.False(c.IsActive);
        Assert.Equal(CaptureStatus.Idle, c.Status);
        Assert.Null(c.Candidate);
    }

    [Fact]
    public void BeginWaits()
    {
        var c = new HotkeyCapture();
        c.Begin();
        Assert.True(c.IsActive);
        Assert.Equal(CaptureStatus.Waiting, c.Status);
    }

    [Fact]
    public void ModifierOnlyKeepsWaiting()
    {
        var c = new HotkeyCapture();
        c.Begin();
        Assert.Equal(CaptureStatus.Waiting, c.Feed(All, null));
        Assert.Null(c.Candidate);
    }

    [Fact]
    public void ValidComboIsReady()
    {
        var c = new HotkeyCapture();
        c.Begin();
        Assert.Equal(CaptureStatus.Ready, c.Feed(All, "P"));
        Assert.Equal(HotkeyCombo.Default, c.Candidate);
        Assert.Null(c.Message);
    }

    [Fact]
    public void TooFewModifiersInvalidThenRetryReady()
    {
        var c = new HotkeyCapture();
        c.Begin();
        Assert.Equal(CaptureStatus.Invalid, c.Feed(HotkeyModifiers.Ctrl, "P"));
        Assert.Null(c.Candidate);
        Assert.Equal("Use at least two of Ctrl, Alt, Shift.", c.Message);
        Assert.Equal(CaptureStatus.Ready, c.Feed(All, "P"));
    }

    [Fact]
    public void BadKeyInvalid()
    {
        var c = new HotkeyCapture();
        c.Begin();
        Assert.Equal(CaptureStatus.Invalid, c.Feed(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, "F12"));
        Assert.Equal("That key cannot be used.", c.Message);
    }

    [Fact]
    public void AcceptWhenReadyReturnsCandidate()
    {
        var c = new HotkeyCapture();
        c.Begin();
        c.Feed(All, "P");
        Assert.Equal(HotkeyCombo.Default, c.Accept());
        Assert.False(c.IsActive);
        Assert.Equal(CaptureStatus.Idle, c.Status);
    }

    [Fact]
    public void AcceptWhenNotReadyReturnsNullAndKeepsState()
    {
        var c = new HotkeyCapture();
        c.Begin();
        Assert.Null(c.Accept());
        Assert.True(c.IsActive);
        Assert.Equal(CaptureStatus.Waiting, c.Status);
    }

    [Fact]
    public void CancelThenBeginIsFresh()
    {
        var c = new HotkeyCapture();
        c.Begin();
        c.Feed(All, "P");
        c.Cancel();
        Assert.False(c.IsActive);
        Assert.Equal(CaptureStatus.Cancelled, c.Status);
        Assert.Null(c.Candidate);
        c.Begin();
        Assert.Equal(CaptureStatus.Waiting, c.Status);
    }

    [Fact]
    public void FeedWhenInactiveDoesNothing()
    {
        var c = new HotkeyCapture();
        Assert.Equal(CaptureStatus.Idle, c.Feed(All, "P"));
        Assert.Null(c.Candidate);
    }
}
