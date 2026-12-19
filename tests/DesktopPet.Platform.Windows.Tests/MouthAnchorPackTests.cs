using DesktopPet.Core;
using DesktopPet.Core.Packs;
using DesktopPet.Core.Prank;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>
/// The cursor prank's mouth anchor on the real built-in art: every shipped pet, the moves the prank uses, at a small and a large
/// scale, both ways round. The mouth must sit at the front of the head (upper half, front part of the sprite) and mirror exactly.
/// ADR-0012 adds the eight 0.4.0 animals, every strip, the species band, and checks that the mouth is on the body itself (not on a
/// whisker stroke, sparkle or "!") and does not leap between the frames of a walk or run strip.
/// </summary>
public class MouthAnchorPackTests
{
    private static LoadedPack Load(string folder) => CursorPrankVisualMatchTests.Load(folder);

    private static MouthBand Band(string folder) => MouthAnchor.BandFor(CursorPrankVisualMatchTests.Species(folder));

    [Theory]
    [InlineData("builtin-pack-v3", 1.0)]
    [InlineData("builtin-pack-v3", 2.5)]
    [InlineData("builtin-pack-hamster", 1.0)]
    [InlineData("builtin-pack-hamster", 2.5)]
    [InlineData("builtin-pack-dog", 1.0)]
    [InlineData("builtin-pack-dog", 2.5)]
    [InlineData("builtin-pack-gecko", 1.0)]
    [InlineData("builtin-pack-gecko", 2.5)]
    [InlineData("builtin-pack-goose", 1.0)]
    [InlineData("builtin-pack-goose", 2.5)]
    [InlineData("builtin-pack-pig", 1.0)]
    [InlineData("builtin-pack-pig", 2.5)]
    [InlineData("builtin-pack-elephant", 1.0)]
    [InlineData("builtin-pack-elephant", 2.5)]
    [InlineData("builtin-pack-turtle", 1.0)]
    [InlineData("builtin-pack-turtle", 2.5)]
    [InlineData("builtin-pack-duck", 1.0)]
    [InlineData("builtin-pack-duck", 2.5)]
    [InlineData("builtin-pack-rabbit", 1.0)]
    [InlineData("builtin-pack-rabbit", 2.5)]
    [InlineData("builtin-pack-frog", 1.0)]
    [InlineData("builtin-pack-frog", 2.5)]
    [InlineData("builtin-pack-penguin", 1.0)]
    [InlineData("builtin-pack-penguin", 2.5)]
    [InlineData("builtin-pack-owl", 1.0)]
    [InlineData("builtin-pack-owl", 2.5)]
    [InlineData("builtin-pack-fox", 1.0)]
    [InlineData("builtin-pack-fox", 2.5)]
    [InlineData("builtin-pack-redpanda", 1.0)]
    [InlineData("builtin-pack-redpanda", 2.5)]
    [InlineData("builtin-pack-panda", 1.0)]
    [InlineData("builtin-pack-panda", 2.5)]
    [InlineData("builtin-pack-monkey", 1.0)]
    [InlineData("builtin-pack-monkey", 2.5)]
    [InlineData("builtin-pack-capybara", 1.0)]
    [InlineData("builtin-pack-capybara", 2.5)]
    [InlineData("builtin-pack-hedgehog", 1.0)]
    [InlineData("builtin-pack-hedgehog", 2.5)]
    [InlineData("builtin-pack-sheep", 1.0)]
    [InlineData("builtin-pack-sheep", 2.5)]
    [InlineData("builtin-pack-otter", 1.0)]
    [InlineData("builtin-pack-otter", 2.5)]
    [InlineData("builtin-pack-axolotl", 1.0)]
    [InlineData("builtin-pack-axolotl", 2.5)]
    [InlineData("builtin-pack-dragon", 1.0)]
    [InlineData("builtin-pack-dragon", 2.5)]
    [InlineData("builtin-pack-snake", 1.0)]
    [InlineData("builtin-pack-snake", 2.5)]
    public void Every_built_in_pet_has_a_mouth_at_the_front_of_its_head(string folder, double scale)
    {
        var pack = Load(folder);
        var band = Band(folder);
        var cache = new FrameCache(pack, new FrameCacheOptions());
        foreach (var anim in new[] { "idle", "walk", "run", "jump", "happy" })
        {
            var name = pack.ResolveAnimation(anim);
            if (!pack.FrameCounts.TryGetValue(name, out var count)) continue;
            for (var i = 0; i < count; i++)
            {
                var f = cache.Get(name, i, false, scale);
                var o = f.OpaqueBounds;
                var m = MouthAnchor.Locate(f.Bgra, f.Width, f.Height, o, pack.Manifest.FacesLeft, band);
                m.ShouldNotBeNull($"{folder} {name}[{i}]");
                var p = m.Value;
                var where = $"{folder} {name}[{i}] x{scale}: mouth {p} in {o}";
                ((double)p.Y).ShouldBeLessThan(o.Top + o.Height * Math.Max(MouthAnchor.HeadBand, band.Bottom) + 1, where);
                var front = pack.Manifest.FacesLeft ? (double)(p.X - o.Left) / o.Width : (double)(o.Right - 1 - p.X) / o.Width;
                front.ShouldBeLessThan(0.45, where);

                var g = cache.Get(name, i, true, scale);
                var mm = MouthAnchor.Locate(g.Bgra, g.Width, g.Height, g.OpaqueBounds, !pack.Manifest.FacesLeft, band);
                mm.ShouldNotBeNull(where);
                mm.Value.X.ShouldBe(f.Width - 1 - p.X, where);
                mm.Value.Y.ShouldBe(p.Y, where);
            }
        }
    }

    /// <summary>
    /// ADR-0012: every frame of every strip of every built-in pet: the mouth is on the pet's body (the largest solid group of
    /// pixels, within the 2 px muzzle window), so the cursor is never held by a whisker stroke, a sparkle, a "!" or a Zz.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllPacks))]
    public void Every_frame_of_every_strip_puts_the_mouth_on_the_body(string folder)
    {
        var pack = Load(folder);
        var band = Band(folder);
        var cache = new FrameCache(pack, new FrameCacheOptions());
        foreach (var name in pack.Manifest.Animations.Keys)
            for (var i = 0; i < pack.FrameCounts[name]; i++)
            {
                var f = cache.Get(name, i, false, 1.0);
                var m = MouthAnchor.Locate(f.Bgra, f.Width, f.Height, f.OpaqueBounds, pack.Manifest.FacesLeft, band);
                m.ShouldNotBeNull($"{folder} {name}[{i}]");
                DistanceToBody(f, m.Value).ShouldBeLessThanOrEqualTo(2.0, $"{folder} {name}[{i}]: mouth {m.Value} is off the body");
            }
    }

    /// <summary>
    /// ADR-0012: in the strips the pet walks and runs in (every variant), the mouth does not leap from frame to frame: the old
    /// anchor jumped ~20 art px between the rabbit's nose and its forward-leaning ear tip, the owl's face and its spread wing,
    /// and the hamster's nose and its whiskers.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllPacks))]
    public void The_mouth_does_not_leap_between_the_frames_of_a_walk_or_run(string folder)
    {
        var pack = Load(folder);
        var band = Band(folder);
        var cache = new FrameCache(pack, new FrameCacheOptions());
        var strips = new HashSet<string> { pack.ResolveAnimation("walk"), pack.ResolveAnimation("run") };
        foreach (var action in new[] { "walk", "run" })
            if (pack.Manifest.Variants?.TryGetValue(action, out var vs) == true)
                foreach (var v in vs) strips.Add(v.Animation);
        foreach (var name in strips)
        {
            if (!pack.FrameCounts.TryGetValue(name, out var n)) continue;
            PxPoint? prev = null;
            for (var i = 0; i <= n; i++) // wraps round to frame 0: the loop seam counts too
            {
                var f = cache.Get(name, i % n, false, 1.0);
                var m = MouthAnchor.Locate(f.Bgra, f.Width, f.Height, f.OpaqueBounds, pack.Manifest.FacesLeft, band)!.Value;
                if (prev is { } p)
                {
                    var d = Math.Sqrt(Math.Pow(m.X - p.X, 2) + Math.Pow(m.Y - p.Y, 2));
                    d.ShouldBeLessThanOrEqualTo(MaxLeapArt, $"{folder} {name}[{(i - 1) % n}]->[{i % n}]: {p} -> {m}");
                }
                prev = m;
            }
        }
    }

    /// <summary>Art px: the largest frame-to-frame head move in a built-in walk or run (the frog's hop, the dog's gallop).</summary>
    private const double MaxLeapArt = 12;

    public static TheoryData<string> AllPacks()
    {
        var d = new TheoryData<string>();
        foreach (var f in CursorPrankVisualMatchTests.Folders) d.Add(f);
        return d;
    }

    private static double DistanceToBody(FrameBuffer f, PxPoint p)
    {
        // The body: the largest 8-connected group of solid pixels (the same rule MouthAnchor uses), found independently here.
        int w = f.Width, h = f.Height;
        var label = new int[w * h];
        int id = 0, best = 0, bestN = 0;
        var stack = new Stack<int>();
        for (var i = 0; i < w * h; i++)
        {
            if (label[i] != 0 || f.Bgra[i * 4 + 3] < MouthAnchor.SolidAlpha) continue;
            id++;
            var n = 0;
            label[i] = id;
            stack.Push(i);
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                n++;
                for (var dy = -1; dy <= 1; dy++)
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        int x = c % w + dx, y = c / w + dy;
                        if (x < 0 || y < 0 || x >= w || y >= h) continue;
                        var j = y * w + x;
                        if (label[j] != 0 || f.Bgra[j * 4 + 3] < MouthAnchor.SolidAlpha) continue;
                        label[j] = id;
                        stack.Push(j);
                    }
            }
            if (n > bestN) { bestN = n; best = id; }
        }
        var dist = double.MaxValue;
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                if (label[y * w + x] == best) dist = Math.Min(dist, Math.Sqrt((x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y)));
        return dist;
    }
}
