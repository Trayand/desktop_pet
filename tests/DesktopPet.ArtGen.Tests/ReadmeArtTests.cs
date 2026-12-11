using ArtGen.Core;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace DesktopPet.ArtGen.Tests;

/// <summary>README images (--readme-art): both files are written, with the expected sizes, small, and built from pet pixels.</summary>
public class ReadmeArtTests
{
    private static SKBitmap Stub(int size, SKColor color)
    {
        var bmp = new SKBitmap(new SKImageInfo(size, size, SKColorType.Bgra8888, SKAlphaType.Premul));
        bmp.Erase(color);
        return bmp;
    }

    [Fact]
    public void Readme_art_writes_the_lineup_and_the_scene_at_the_expected_sizes()
    {
        var dir = Path.Combine(Path.GetTempPath(), "readme-art-" + Guid.NewGuid().ToString("N"));
        try
        {
            var props = new ReadmeProps(s => Stub(s, SKColors.Red), s => Stub(s, SKColors.Blue));
            var written = ReadmeArt.Write(dir, props);

            written.Select(Path.GetFileName).ShouldBe([ReadmeArt.LineupFile, ReadmeArt.SceneFile]);
            Directory.GetFiles(dir).Length.ShouldBe(2);
            foreach (var (file, w, h) in new[] { (ReadmeArt.LineupFile, ReadmeArt.LineupWidth, ReadmeArt.LineupHeight), (ReadmeArt.SceneFile, ReadmeArt.SceneWidth, ReadmeArt.SceneHeight) })
            {
                var path = Path.Combine(dir, file);
                new FileInfo(path).Length.ShouldBeLessThan(300 * 1024);
                using var bmp = SKBitmap.Decode(path);
                bmp.ShouldNotBeNull();
                bmp.Width.ShouldBe(w);
                bmp.Height.ShouldBe(h);
                bmp.Width.ShouldBeLessThanOrEqualTo(1200);
            }
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Lineup_shows_every_built_in_pet_from_its_real_frames()
    {
        ReadmeArt.Pets.Select(p => p.Name).ShouldBe(["Cat", "Hamster", "Dog", "Gecko", "Goose"]);
        using var bmp = SKBitmap.Decode(ReadmeArt.Lineup());
        // each pet's palette colours appear in the image: the cat's orange patch and the goose's beak orange, for example
        var colours = new HashSet<uint>();
        for (var y = 0; y < bmp.Height; y++)
            for (var x = 0; x < bmp.Width; x++) colours.Add((uint)bmp.GetPixel(x, y));
        foreach (var (_, frames) in ReadmeArt.Pets)
        {
            var f = frames("idle_happy")[0];
            var used = new HashSet<char>();
            foreach (var c in f) if (c != '.') used.Add(c);
            used.ShouldAllBe(c => colours.Contains(PetPalette.Colors[c]));
        }
        bmp.GetPixel(0, 0).Alpha.ShouldBe((byte)0); // transparent outside the rounded card
    }

    [Fact]
    public void Scene_draws_the_props_it_is_given_and_still_works_without_them()
    {
        using var with = SKBitmap.Decode(ReadmeArt.Scene(new ReadmeProps(s => Stub(s, SKColors.Red), s => Stub(s, SKColors.Blue))));
        using var without = SKBitmap.Decode(ReadmeArt.Scene(null));
        static int Count(SKBitmap b, SKColor c)
        {
            var n = 0;
            for (var y = 0; y < b.Height; y++)
                for (var x = 0; x < b.Width; x++) if (b.GetPixel(x, y) == c) n++;
            return n;
        }
        Count(with, SKColors.Red).ShouldBeGreaterThan(1000);
        Count(with, SKColors.Blue).ShouldBeGreaterThan(1000);
        Count(without, SKColors.Red).ShouldBe(0);
        without.Width.ShouldBe(ReadmeArt.SceneWidth);
    }
}
