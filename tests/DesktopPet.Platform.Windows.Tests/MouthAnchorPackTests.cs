using DesktopPet.Core.Packs;
using DesktopPet.Core.Prank;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>
/// The cursor prank's mouth anchor on the real built-in art: every shipped pet, the moves the prank uses, at a small and a large
/// scale, both ways round. The mouth must sit at the front of the head (upper half, front part of the sprite) and mirror exactly.
/// </summary>
public class MouthAnchorPackTests
{
    private static LoadedPack Load(string folder)
    {
        var assets = Path.Combine(PackFixtures.RepoRoot(), "assets");
        var cat = Path.Combine(assets, "builtin-pack-v3");
        var r = folder == "builtin-pack-v3" ? PackLoader.Load(cat, null) : PackLoader.Load(cat, Path.Combine(assets, folder));
        r.RejectedPackName.ShouldBeNull();
        return r.Pack!;
    }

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
    public void Every_built_in_pet_has_a_mouth_at_the_front_of_its_head(string folder, double scale)
    {
        var pack = Load(folder);
        var cache = new FrameCache(pack, new FrameCacheOptions());
        foreach (var anim in new[] { "idle", "walk", "run", "jump", "happy" })
        {
            var name = pack.ResolveAnimation(anim);
            if (!pack.FrameCounts.TryGetValue(name, out var count)) continue;
            for (var i = 0; i < count; i++)
            {
                var f = cache.Get(name, i, false, scale);
                var o = f.OpaqueBounds;
                var m = MouthAnchor.Locate(f.Bgra, f.Width, f.Height, o, pack.Manifest.FacesLeft);
                m.ShouldNotBeNull($"{folder} {name}[{i}]");
                var p = m.Value;
                var where = $"{folder} {name}[{i}] x{scale}: mouth {p} in {o}";
                ((double)p.Y).ShouldBeLessThan(o.Top + o.Height * MouthAnchor.HeadBand + 1, where);
                var front = pack.Manifest.FacesLeft ? (double)(p.X - o.Left) / o.Width : (double)(o.Right - 1 - p.X) / o.Width;
                front.ShouldBeLessThan(0.45, where);

                var g = cache.Get(name, i, true, scale);
                var mm = MouthAnchor.Locate(g.Bgra, g.Width, g.Height, g.OpaqueBounds, !pack.Manifest.FacesLeft);
                mm.ShouldNotBeNull(where);
                mm.Value.X.ShouldBe(f.Width - 1 - p.X, where);
                mm.Value.Y.ShouldBe(p.Y, where);
            }
        }
    }
}
