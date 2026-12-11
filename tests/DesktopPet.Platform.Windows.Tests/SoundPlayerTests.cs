using DesktopPet.Core.Settings;
using DesktopPet.Platform.Windows;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class SoundPlayerTests
{
    private static (SoundPlayer P, List<byte[]?> Calls) Make()
    {
        var calls = new List<byte[]?>();
        return (new SoundPlayer(calls.Add), calls);
    }

    [Fact]
    public void Defaults_off_and_silent()
    {
        var (p, calls) = Make();
        Assert.False(p.Enabled);
        Assert.Equal(50, p.Volume);
        p.Play(ToneKind.Bubble);
        Assert.Empty(calls);
    }

    [Theory]
    [InlineData(ToneKind.Bubble)]
    [InlineData(ToneKind.Eat)]
    [InlineData(ToneKind.Petting)]
    public void Play_passes_matching_tone(ToneKind kind)
    {
        var (p, calls) = Make();
        p.Configure(true, 50);
        p.Play(kind);
        var c = Assert.Single(calls);
        Assert.Equal(ToneSynth.Build(kind, 50), c);
    }

    [Fact]
    public void Volume_zero_plays_nothing()
    {
        var (p, calls) = Make();
        p.Configure(true, 0);
        calls.Clear();
        p.Play(ToneKind.Eat);
        Assert.Empty(calls);
    }

    [Fact]
    public void Disable_stops_once_and_blocks_play()
    {
        var (p, calls) = Make();
        p.Configure(true, 50);
        p.Configure(false, 50);
        Assert.Null(Assert.Single(calls));
        p.Play(ToneKind.Bubble);
        Assert.Single(calls);
    }

    [Fact]
    public void Volume_change_stops_then_rebuilds()
    {
        var (p, calls) = Make();
        p.Configure(true, 50);
        p.Configure(true, 80);
        Assert.Null(Assert.Single(calls));
        p.Play(ToneKind.Bubble);
        Assert.Equal(ToneSynth.Build(ToneKind.Bubble, 80), calls[1]);
    }

    [Fact]
    public void Unchanged_configure_is_silent()
    {
        var (p, calls) = Make();
        p.Configure(true, 50);
        p.Configure(true, 50);
        Assert.Empty(calls);
    }

    [Fact]
    public void Volume_clamps()
    {
        var (p, _) = Make();
        p.Configure(true, 250);
        Assert.Equal(100, p.Volume);
        p.Configure(true, -5);
        Assert.Equal(0, p.Volume);
    }

    [Fact]
    public void Stop_and_dispose_send_null_and_dispose_is_idempotent()
    {
        var (p, calls) = Make();
        p.Configure(true, 50);
        p.Stop();
        Assert.Null(Assert.Single(calls));
        p.Dispose();
        p.Dispose();
        p.Play(ToneKind.Bubble);
        Assert.Equal(2, calls.Count);
        Assert.All(calls, Assert.Null);
    }

    [Fact]
    public void Same_instances_on_repeated_play()
    {
        var (p, calls) = Make();
        p.Configure(true, 50);
        p.Play(ToneKind.Eat);
        p.Play(ToneKind.Eat);
        Assert.Same(calls[0], calls[1]);
    }

    [Fact]
    public void Every_sound_plays_its_own_tone_at_the_current_volume()
    {
        var (p, calls) = Make();
        p.Configure(true, 70);
        calls.Clear(); // the stop sent by the volume change
        foreach (var kind in Enum.GetValues<ToneKind>())
        {
            p.Play(kind);
            Assert.Equal(ToneSynth.Build(kind, 70), calls[^1]);
        }
        Assert.Equal(Enum.GetValues<ToneKind>().Length, calls.Count);
    }

    [Fact]
    public void Off_builds_and_plays_nothing_for_new_sounds()
    {
        var (p, calls) = Make();
        foreach (var kind in Enum.GetValues<ToneKind>()) p.Play(kind);
        Assert.Empty(calls);
        p.Configure(true, 0);
        foreach (var kind in Enum.GetValues<ToneKind>()) p.Play(kind);
        Assert.All(calls, Assert.Null); // only the stop from the volume change
    }

    [Fact]
    public void Out_of_range_kind_is_ignored()
    {
        var (p, calls) = Make();
        p.Configure(true, 50);
        p.Play((ToneKind)999);
        p.Play((ToneKind)(-1));
        Assert.Empty(calls);
    }

    [Fact]
    public void Throwing_backend_never_propagates()
    {
        var p = new SoundPlayer(_ => throw new InvalidOperationException("boom"));
        p.Configure(true, 50);
        p.Play(ToneKind.Bubble);
        p.Configure(true, 70);
        p.Stop();
        p.Dispose();
    }
}
