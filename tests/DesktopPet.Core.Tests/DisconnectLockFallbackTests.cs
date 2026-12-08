using DesktopPet.Core.Prank;
using Xunit;

namespace DesktopPet.Core.Tests;

public class DisconnectLockFallbackTests
{
    private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    [Theory]
    [InlineData(2, 1)]
    [InlineData(2, 3)]
    [InlineData(4, 1)]
    [InlineData(4, 3)]
    public void Clears_after_ten_minutes_from_connect(int disc, int conn)
    {
        var f = new DisconnectLockFallback();
        f.NoteCode(disc, S(0));
        f.NoteCode(conn, S(100));
        Assert.False(f.ShouldClear(S(100 + 599)));
        Assert.True(f.ShouldClear(S(100 + 600)));
    }

    [Fact]
    public void Nine_minutes_59_does_not_clear_ten_does()
    {
        var f = new DisconnectLockFallback();
        f.NoteCode(2, S(0)); f.NoteCode(1, S(0));
        Assert.False(f.ShouldClear(new TimeSpan(0, 9, 59)));
        Assert.True(f.ShouldClear(TimeSpan.FromMinutes(10)));
    }

    [Fact]
    public void Returns_true_once_then_disarms()
    {
        var f = new DisconnectLockFallback();
        f.NoteCode(4, S(0)); f.NoteCode(3, S(1));
        Assert.True(f.ShouldClear(S(1000)));
        Assert.False(f.ShouldClear(S(2000)));
        Assert.Null(f.Deadline);
    }

    [Fact]
    public void Disconnect_without_connect_never_clears()
    {
        var f = new DisconnectLockFallback();
        f.NoteCode(2, S(0));
        Assert.False(f.ShouldClear(S(100000)));
        Assert.Null(f.Deadline);
    }

    [Fact]
    public void Connect_without_disconnect_does_nothing()
    {
        var f = new DisconnectLockFallback();
        f.NoteCode(1, S(0));
        Assert.False(f.ShouldClear(S(100000)));
        Assert.Null(f.Deadline);
    }

    [Fact]
    public void Console_lock_disarms_and_blocks_rearm_until_unlock()
    {
        var f = new DisconnectLockFallback();
        f.NoteCode(2, S(0)); f.NoteCode(1, S(1));
        f.NoteCode(7, S(2));
        Assert.False(f.ShouldClear(S(100000)));
        f.NoteCode(2, S(3)); f.NoteCode(1, S(4));
        Assert.False(f.ShouldClear(S(100000)));
        f.NoteCode(8, S(5));
        f.NoteCode(2, S(6)); f.NoteCode(1, S(7));
        Assert.True(f.ShouldClear(S(7 + 600)));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(5)]
    public void Unlock_and_logon_disarm(int code)
    {
        var f = new DisconnectLockFallback();
        f.NoteCode(2, S(0)); f.NoteCode(1, S(1));
        f.NoteCode(code, S(2));
        Assert.False(f.ShouldClear(S(100000)));
        Assert.Null(f.Deadline);
    }

    [Fact]
    public void Only_first_connect_time_counts()
    {
        var f = new DisconnectLockFallback();
        f.NoteCode(2, S(0)); f.NoteCode(1, S(10)); f.NoteCode(3, S(500));
        Assert.Equal(S(610), f.Deadline);
        Assert.True(f.ShouldClear(S(610)));
    }

    [Fact]
    public void Deadline_only_while_armed_and_connected()
    {
        var f = new DisconnectLockFallback();
        Assert.Null(f.Deadline);
        f.NoteCode(2, S(0));
        Assert.Null(f.Deadline);
        f.NoteCode(1, S(5));
        Assert.Equal(S(605), f.Deadline);
    }

    [Fact]
    public void Reset_disarms_and_clears_console_lock_memory()
    {
        var f = new DisconnectLockFallback();
        f.NoteCode(7, S(0));
        f.Reset();
        f.NoteCode(2, S(1)); f.NoteCode(1, S(2));
        Assert.Equal(S(602), f.Deadline);
        f.Reset();
        Assert.Null(f.Deadline);
        Assert.False(f.ShouldClear(S(100000)));
    }

    [Fact]
    public void Connect_codes_alone_never_clear()
    {
        var f = new DisconnectLockFallback();
        f.NoteCode(1, S(0)); f.NoteCode(3, S(1));
        Assert.False(f.ShouldClear(S(99999)));
    }
}
