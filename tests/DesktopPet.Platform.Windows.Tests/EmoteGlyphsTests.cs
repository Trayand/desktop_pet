using System.Security.Cryptography;
using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class EmoteGlyphsTests
{
    private static FrameBuffer Source(int size)
    {
        var b = new byte[size * size * 4];
        // opaque grey body in the lower-left quarter
        for (var y = size / 2; y < size; y++)
            for (var x = 0; x < size / 2; x++)
            {
                var i = (y * size + x) * 4;
                b[i] = b[i + 1] = b[i + 2] = 100; b[i + 3] = 255;
            }
        return new FrameBuffer { Width = size, Height = size, Bgra = b, OpaqueBounds = new PxRect(0, size / 2, size / 2, size) };
    }

    private static (int diffs, int outsideDiffs) Diff(FrameBuffer a, FrameBuffer b, PxRect rect)
    {
        int d = 0, o = 0;
        for (var y = 0; y < a.Height; y++)
            for (var x = 0; x < a.Width; x++)
            {
                var i = (y * a.Width + x) * 4;
                if (a.Bgra.AsSpan(i, 4).SequenceEqual(b.Bgra.AsSpan(i, 4))) continue;
                d++;
                if (x < rect.Left || x >= rect.Right || y < rect.Top || y >= rect.Bottom) o++;
            }
        return (d, o);
    }

    [Fact]
    public void None_returns_same_instance()
    {
        var f = Source(64);
        ReferenceEquals(new EmoteCompositor().Compose(f, Emote.None), f).ShouldBeTrue();
    }

    [Fact]
    public void Heart_is_new_frame_changed_only_in_top_right()
    {
        var f = Source(64);
        var r = new EmoteCompositor().Compose(f, Emote.Heart);
        ReferenceEquals(r, f).ShouldBeFalse();
        r.Width.ShouldBe(64);
        r.Height.ShouldBe(64);
        var (d, o) = Diff(f, r, EmoteCompositor.GlyphRect(64));
        d.ShouldBeGreaterThan(0);
        o.ShouldBe(0);
    }

    [Fact]
    public void Cache_by_frame_reference_and_emote()
    {
        var c = new EmoteCompositor();
        var f = Source(64);
        ReferenceEquals(c.Compose(f, Emote.Heart), c.Compose(f, Emote.Heart)).ShouldBeTrue();
        ReferenceEquals(c.Compose(f, Emote.Heart), c.Compose(f, Emote.Zz)).ShouldBeFalse();
        ReferenceEquals(c.Compose(f, Emote.Heart), c.Compose(Source(64), Emote.Heart)).ShouldBeFalse();
    }

    [Fact]
    public void Cache_IsBoundedLru_OldestEvictedAndRecomposedEqual()
    {
        var c = new EmoteCompositor();
        var frames = Enumerable.Range(0, 5).Select(_ => Source(64)).ToArray();
        Emote[] emotes = [Emote.Heart, Emote.Zz, Emote.Exclaim, Emote.Hungry];
        var pairs = frames.SelectMany(f => emotes.Select(e => (f, e))).Take(17).ToArray();
        pairs.Length.ShouldBe(17);

        var first = c.Compose(pairs[0].f, pairs[0].e);
        ReferenceEquals(c.Compose(pairs[0].f, pairs[0].e), first).ShouldBeTrue();
        foreach (var (f, e) in pairs.Skip(1)) c.Compose(f, e);
        c.Count.ShouldBeLessThanOrEqualTo(16);

        var again = c.Compose(pairs[0].f, pairs[0].e);
        ReferenceEquals(again, first).ShouldBeFalse();
        again.Bgra.ShouldBe(first.Bgra);
        again.OpaqueBounds.ShouldBe(first.OpaqueBounds);
        c.Count.ShouldBeLessThanOrEqualTo(16);
    }

    [Fact]
    public void Cache_RecentlyUsedEntrySurvivesEviction()
    {
        var c = new EmoteCompositor(2);
        var a = Source(64); var b = Source(64); var d = Source(64);
        var ra = c.Compose(a, Emote.Heart);
        c.Compose(b, Emote.Heart);
        c.Compose(a, Emote.Heart); // touch a
        c.Compose(d, Emote.Heart); // evicts b
        ReferenceEquals(c.Compose(a, Emote.Heart), ra).ShouldBeTrue();
        c.Count.ShouldBe(2);
    }

    [Theory]
    [InlineData(Emote.Heart, 2)]     // R
    [InlineData(Emote.Zz, 0)]        // B
    [InlineData(Emote.Exclaim, 2)]   // R (yellow: R and G high, B low)
    [InlineData(Emote.Hungry, 2)]    // R (orange food bowl)
    public void Glyph_colour_is_dominant_and_premultiplied(Emote e, int channel)
    {
        var f = Source(64);
        var r = new EmoteCompositor().Compose(f, e);
        var rect = EmoteCompositor.GlyphRect(64);
        var counts = new int[3];
        for (var y = rect.Top; y < rect.Bottom; y++)
            for (var x = rect.Left; x < rect.Right; x++)
            {
                var i = (y * 64 + x) * 4;
                var a = r.Bgra[i + 3];
                r.Bgra[i].ShouldBeLessThanOrEqualTo(a);
                r.Bgra[i + 1].ShouldBeLessThanOrEqualTo(a);
                r.Bgra[i + 2].ShouldBeLessThanOrEqualTo(a);
                if (a == 0 || (r.Bgra[i] == 40 && r.Bgra[i + 1] == 30 && r.Bgra[i + 2] == 30)) continue;
                var max = Math.Max(r.Bgra[i], Math.Max(r.Bgra[i + 1], r.Bgra[i + 2]));
                if (r.Bgra[i + channel] == max) counts[channel]++;
                else counts[(channel + 1) % 3]++;
            }
        counts[channel].ShouldBeGreaterThan(0);
        counts[(channel + 1) % 3].ShouldBe(0);
    }

    [Fact]
    public void Glyph_scales_with_frame()
    {
        var c = new EmoteCompositor();
        int Lit(int size)
        {
            var f = Source(size);
            return Diff(f, c.Compose(f, Emote.Heart), EmoteCompositor.GlyphRect(size)).diffs;
        }
        var small = Lit(64);
        var big = Lit(128);
        ((double)big / small).ShouldBeInRange(3.5, 4.5); // area scales with the square of the linear factor
        EmoteCompositor.Unit(128).ShouldBe(2 * EmoteCompositor.Unit(64));
    }

    [Fact]
    public void Source_is_not_mutated()
    {
        var f = Source(64);
        var before = SHA256.HashData(f.Bgra);
        new EmoteCompositor().Compose(f, Emote.Exclaim);
        SHA256.HashData(f.Bgra).ShouldBe(before);
    }

    [Fact]
    public void OpaqueBounds_is_union_with_glyph()
    {
        var f = Source(64);
        var r = new EmoteCompositor().Compose(f, Emote.Zz);
        var g = EmoteCompositor.GlyphRect(64);
        r.OpaqueBounds.Left.ShouldBe(0);
        r.OpaqueBounds.Bottom.ShouldBe(64);
        r.OpaqueBounds.Top.ShouldBe(g.Top);
        r.OpaqueBounds.Right.ShouldBe(g.Right);
    }
}
