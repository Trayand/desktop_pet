using DesktopPet.Core.Settings;
using DesktopPet.Platform.Windows;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class AudioProbeTests
{
    [Fact]
    public void Read_returns_what_the_reader_gives()
    {
        var state = new AudioOutputState(true, "Speakers", true, 0.2f, false, 1f);
        Assert.Same(state, AudioProbe.Read(() => state));
    }

    [Fact]
    public void A_failing_read_is_unknown()
    {
        Assert.Null(AudioProbe.Read(() => throw new InvalidOperationException()));
        Assert.Null(AudioProbe.Read(() => throw new System.Runtime.InteropServices.COMException()));
    }

    /// <summary>Read-only call on this PC (no sound, nothing changed). The device name is never asserted or printed.</summary>
    [Fact]
    public void The_real_read_gives_values_in_range_when_there_is_a_device()
    {
        var s = AudioProbe.Read();
        if (s is not { HasDevice: true }) return; // a machine without audio
        Assert.False(string.IsNullOrWhiteSpace(s.DeviceName));
        Assert.NotNull(s.DeviceMuted);
        Assert.InRange(s.DeviceVolume!.Value, 0f, 1f);
        Assert.NotNull(s.AppMuted);
        Assert.InRange(s.AppVolume!.Value, 0f, 1f);
    }
}
