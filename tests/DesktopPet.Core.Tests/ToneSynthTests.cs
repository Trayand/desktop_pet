using System.Text;
using DesktopPet.Core.Settings;
using Xunit;

namespace DesktopPet.Core.Tests;

public class ToneSynthTests
{
    public static IEnumerable<object[]> Kinds() => Enum.GetValues<ToneKind>().Select(k => new object[] { k });
    private static short S(byte[] b, int i) => BitConverter.ToInt16(b, 44 + i * 2);
    private static int Peak(byte[] b) { int p = 0; for (int i = 0; i < (b.Length - 44) / 2; i++) p = Math.Max(p, Math.Abs((int)S(b, i))); return p; }

    [Fact]
    public void SampleCounts_match()
    {
        Assert.Equal(2205, ToneSynth.SampleCount(ToneKind.Bubble));
        Assert.Equal(2646, ToneSynth.SampleCount(ToneKind.Eat));
        Assert.Equal(3307, ToneSynth.SampleCount(ToneKind.Petting));
    }

    [Theory, MemberData(nameof(Kinds))]
    public void Header_is_valid(ToneKind k)
    {
        var b = ToneSynth.Build(k, 100);
        int n = ToneSynth.SampleCount(k);
        Assert.Equal(44 + 2 * n, b.Length);
        Assert.Equal("RIFF", Encoding.ASCII.GetString(b, 0, 4));
        Assert.Equal("WAVE", Encoding.ASCII.GetString(b, 8, 4));
        Assert.Equal("fmt ", Encoding.ASCII.GetString(b, 12, 4));
        Assert.Equal(1, BitConverter.ToInt16(b, 20));
        Assert.Equal(1, BitConverter.ToInt16(b, 22));
        Assert.Equal(22050, BitConverter.ToInt32(b, 24));
        Assert.Equal(16, BitConverter.ToInt16(b, 34));
        Assert.Equal("data", Encoding.ASCII.GetString(b, 36, 4));
        Assert.Equal(b.Length - 8, BitConverter.ToInt32(b, 4));
        Assert.Equal(2 * n, BitConverter.ToInt32(b, 40));
    }

    [Theory, MemberData(nameof(Kinds))]
    public void Volume_zero_is_silent(ToneKind k)
    {
        var b = ToneSynth.Build(k, 0);
        for (int i = 44; i < b.Length; i++) Assert.Equal(0, b[i]);
    }

    [Theory, MemberData(nameof(Kinds))]
    public void Volume_scales_linearly(ToneKind k)
    {
        int p100 = Peak(ToneSynth.Build(k, 100));
        int p50 = Peak(ToneSynth.Build(k, 50));
        Assert.InRange(p100, 1, 32767);
        Assert.InRange(p50, (int)Math.Round(p100 / 2.0) - 2, (int)Math.Round(p100 / 2.0) + 2);
    }

    [Theory, MemberData(nameof(Kinds))]
    public void Fades_at_edges(ToneKind k)
    {
        var b = ToneSynth.Build(k, 100);
        int n = ToneSynth.SampleCount(k);
        Assert.Equal(0, S(b, 0));
        Assert.Equal(0, S(b, n - 1));
        int steady = 0;
        for (int i = 220; i < n - 220; i++) steady = Math.Max(steady, Math.Abs((int)S(b, i)));
        for (int i = 0; i < 220; i++) Assert.True(Math.Abs((int)S(b, i)) <= steady);
    }

    [Theory, MemberData(nameof(Kinds))]
    public void Volume_clamps_and_is_deterministic(ToneKind k)
    {
        Assert.Equal(ToneSynth.Build(k, 0), ToneSynth.Build(k, -5));
        Assert.Equal(ToneSynth.Build(k, 100), ToneSynth.Build(k, 250));
        Assert.Equal(ToneSynth.Build(k, 70), ToneSynth.Build(k, 70));
    }

    [Fact]
    public void Kinds_differ()
    {
        var a = ToneSynth.Build(ToneKind.Bubble, 100);
        var e = ToneSynth.Build(ToneKind.Eat, 100);
        var p = ToneSynth.Build(ToneKind.Petting, 100);
        Assert.NotEqual(a, e);
        Assert.NotEqual(a, p);
        Assert.NotEqual(e, p);
    }
}
