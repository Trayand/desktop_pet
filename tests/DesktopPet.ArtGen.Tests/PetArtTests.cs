using ArtGen.Core;
using Shouldly;
using SkiaSharp;
using Xunit;

namespace DesktopPet.ArtGen.Tests;

/// <summary>Preview art for the new species (hamster, dog, gecko, goose): frame shape, palette, binary alpha, margins and facing.</summary>
public class PetArtTests
{
    private static IReadOnlyList<char[,]> Frames(string species, string name) =>
        species switch { "hamster" => HamsterArt.FramesFor(name), "gecko" => GeckoArt.FramesFor(name), "goose" => GooseArt.FramesFor(name), "pig" => PigArt.FramesFor(name), "elephant" => ElephantArt.FramesFor(name), "turtle" => TurtleArt.FramesFor(name), "duck" => DuckArt.FramesFor(name), "rabbit" => RabbitArt.FramesFor(name), "frog" => FrogArt.FramesFor(name), "penguin" => PenguinArt.FramesFor(name), "owl" => OwlArt.FramesFor(name), "fox" => FoxArt.FramesFor(name), "redpanda" => RedPandaArt.FramesFor(name), "panda" => PandaArt.FramesFor(name), "monkey" => MonkeyArt.FramesFor(name), "capybara" => CapybaraArt.FramesFor(name), "hedgehog" => HedgehogArt.FramesFor(name), "sheep" => SheepArt.FramesFor(name), "otter" => OtterArt.FramesFor(name), "axolotl" => AxolotlArt.FramesFor(name), "dragon" => DragonArt.FramesFor(name), "snake" => SnakeArt.FramesFor(name), _ => DogArt.FramesFor(name) };

    private static IReadOnlyDictionary<string, byte[]> Generate(string species) =>
        species switch { "hamster" => HamsterArt.Generate(), "gecko" => GeckoArt.Generate(), "goose" => GooseArt.Generate(), "pig" => PigArt.Generate(), "elephant" => ElephantArt.Generate(), "turtle" => TurtleArt.Generate(), "duck" => DuckArt.Generate(), "rabbit" => RabbitArt.Generate(), "frog" => FrogArt.Generate(), "penguin" => PenguinArt.Generate(), "owl" => OwlArt.Generate(), "fox" => FoxArt.Generate(), "redpanda" => RedPandaArt.Generate(), "panda" => PandaArt.Generate(), "monkey" => MonkeyArt.Generate(), "capybara" => CapybaraArt.Generate(), "hedgehog" => HedgehogArt.Generate(), "sheep" => SheepArt.Generate(), "otter" => OtterArt.Generate(), "axolotl" => AxolotlArt.Generate(), "dragon" => DragonArt.Generate(), "snake" => SnakeArt.Generate(), _ => DogArt.Generate() };

    private static string DisplayName(string species) =>
        species switch { "hamster" => HamsterArt.DisplayName, "gecko" => GeckoArt.DisplayName, "goose" => GooseArt.DisplayName, "pig" => PigArt.DisplayName, "elephant" => ElephantArt.DisplayName, "turtle" => TurtleArt.DisplayName, "duck" => DuckArt.DisplayName, "rabbit" => RabbitArt.DisplayName, "frog" => FrogArt.DisplayName, "penguin" => PenguinArt.DisplayName, "owl" => OwlArt.DisplayName, "fox" => FoxArt.DisplayName, "redpanda" => RedPandaArt.DisplayName, "panda" => PandaArt.DisplayName, "monkey" => MonkeyArt.DisplayName, "capybara" => CapybaraArt.DisplayName, "hedgehog" => HedgehogArt.DisplayName, "sheep" => SheepArt.DisplayName, "otter" => OtterArt.DisplayName, "axolotl" => AxolotlArt.DisplayName, "dragon" => DragonArt.DisplayName, "snake" => SnakeArt.DisplayName, _ => DogArt.DisplayName };

    /// <summary>ADR 0023: the four winged pets add fly and glide after the cat's 32 strips.</summary>
    private static readonly string[] Winged = ["owl", "dragon", "duck", "goose"];

    public static TheoryData<string, string> Strips()
    {
        var d = new TheoryData<string, string>();
        foreach (var n in HamsterArt.Names) d.Add("hamster", n);
        foreach (var n in DogArt.Names) d.Add("dog", n);
        foreach (var n in GeckoArt.Names) d.Add("gecko", n);
        foreach (var n in GooseArt.Names) d.Add("goose", n);
        foreach (var n in PigArt.Names) d.Add("pig", n);
        foreach (var n in ElephantArt.Names) d.Add("elephant", n);
        foreach (var n in TurtleArt.Names) d.Add("turtle", n);
        foreach (var n in DuckArt.Names) d.Add("duck", n);
        foreach (var n in RabbitArt.Names) d.Add("rabbit", n);
        foreach (var n in FrogArt.Names) d.Add("frog", n);
        foreach (var n in PenguinArt.Names) d.Add("penguin", n);
        foreach (var n in OwlArt.Names) d.Add("owl", n);
        foreach (var n in FoxArt.Names) d.Add("fox", n);
        foreach (var n in RedPandaArt.Names) d.Add("redpanda", n);
        foreach (var n in PandaArt.Names) d.Add("panda", n);
        foreach (var n in MonkeyArt.Names) d.Add("monkey", n);
        foreach (var n in CapybaraArt.Names) d.Add("capybara", n);
        foreach (var n in HedgehogArt.Names) d.Add("hedgehog", n);
        foreach (var n in SheepArt.Names) d.Add("sheep", n);
        foreach (var n in OtterArt.Names) d.Add("otter", n);
        foreach (var n in AxolotlArt.Names) d.Add("axolotl", n);
        foreach (var n in DragonArt.Names) d.Add("dragon", n);
        foreach (var n in SnakeArt.Names) d.Add("snake", n);
        return d;
    }

    [Fact]
    public void Every_species_ships_the_cats_32_strip_names_with_the_same_fps_and_loop()
    {
        var cat = CatV3Art.Strips();
        HamsterArt.Names.ShouldBe(cat.Select(s => s.Name));
        DogArt.Names.ShouldBe(cat.Select(s => s.Name));
        GeckoArt.Names.ShouldBe(cat.Select(s => s.Name));
        GooseArt.Names.ShouldBe(cat.Select(s => s.Name).Concat(["fly", "glide"]));
        HamsterArt.Names.Count.ShouldBe(32);
        foreach (var strips in new[] { HamsterArt.Strips(), DogArt.Strips(), GeckoArt.Strips() })
            strips.Select(s => (s.Name, s.Fps, s.Loop)).ShouldBe(cat.Select(s => (s.Name, s.Fps, s.Loop)));
        Should.Throw<ArgumentException>(() => HamsterArt.FramesFor("nope"));
        Should.Throw<ArgumentException>(() => DogArt.FramesFor("nope"));
        Should.Throw<ArgumentException>(() => GeckoArt.FramesFor("nope"));
        Should.Throw<ArgumentException>(() => GooseArt.FramesFor("nope"));
        foreach (var strips in new[] { PigArt.Strips(), ElephantArt.Strips(), TurtleArt.Strips(), RabbitArt.Strips(), FrogArt.Strips(), PenguinArt.Strips(), FoxArt.Strips(), RedPandaArt.Strips(), PandaArt.Strips(), MonkeyArt.Strips(), CapybaraArt.Strips(), HedgehogArt.Strips(), SheepArt.Strips(), OtterArt.Strips(), AxolotlArt.Strips(), SnakeArt.Strips() })
            strips.Select(x => (x.Name, x.Fps, x.Loop)).ShouldBe(cat.Select(x => (x.Name, x.Fps, x.Loop)));
        foreach (var strips in new[] { OwlArt.Strips(), DragonArt.Strips(), DuckArt.Strips(), GooseArt.Strips() })
        {
            strips.Take(32).Select(x => (x.Name, x.Fps, x.Loop)).ShouldBe(cat.Select(x => (x.Name, x.Fps, x.Loop)));
            strips.Skip(32).Select(x => (x.Name, x.Frames, x.Fps, x.Loop)).ShouldBe([("fly", 4, 10d, true), ("glide", 2, 4d, true)]);
        }
    }

    [Theory]
    [InlineData("owl")]
    [InlineData("dragon")]
    [InlineData("duck")]
    [InlineData("goose")]
    public void Winged_packs_stay_inside_the_v2_frame_budget(string species) =>
        CatV3Art.Strips().Select(s => s.Name).Concat(["fly", "glide"]).Sum(n => Frames(species, n).Count).ShouldBeLessThanOrEqualTo(384);

    [Fact]
    public void Signature_moves_are_reached_through_variants()
    {
        HamsterArt.Variants().Single(v => v.Action == "happy").Animation.ShouldBe("idle_excited");
        HamsterArt.Variants().Single(v => v.Action == "idle" && v.Animation == "idle_excited").Emotion.ShouldBe("excited");
        DogArt.Variants().Single(v => v.Action == "happy").Animation.ShouldBe("idle_happy");
        GeckoArt.Variants().Single(v => v.Action == "happy").Animation.ShouldBe("idle_happy");
        GooseArt.Variants().Single(v => v.Action == "happy").Animation.ShouldBe("idle_happy");
        // the excited strip is the cheek-pouch stuffing: the cheek grows, so the last frame has more white than the first
        var stuff = HamsterArt.FramesFor("idle_excited");
        Count(stuff[^1], 'W').ShouldBeGreaterThan(Count(stuff[0], 'W'));
    }

    [Theory]
    [InlineData("hamster")]
    [InlineData("dog")]
    [InlineData("gecko")]
    [InlineData("goose")]
    [InlineData("pig")]
    [InlineData("elephant")]
    [InlineData("turtle")]
    [InlineData("duck")]
    [InlineData("rabbit")]
    [InlineData("frog")]
    [InlineData("penguin")]
    [InlineData("owl")]
    [InlineData("fox")]
    [InlineData("redpanda")]
    [InlineData("panda")]
    [InlineData("monkey")]
    [InlineData("capybara")]
    [InlineData("hedgehog")]
    [InlineData("sheep")]
    [InlineData("otter")]
    [InlineData("axolotl")]
    [InlineData("dragon")]
    [InlineData("snake")]
    public void Generate_writes_32_strips_and_a_manifest_inside_the_pack_limits(string species)
    {
        var files = Generate(species);
        string[] flight = Winged.Contains(species) ? ["fly", "glide"] : [];
        files.Count.ShouldBe(33 + flight.Length);
        files.Keys.Where(k => k.EndsWith(".png")).Select(k => k[..^4]).OrderBy(k => k, StringComparer.Ordinal)
            .ShouldBe(CatV3Art.Strips().Select(s => s.Name).Concat(flight).OrderBy(k => k, StringComparer.Ordinal));
        foreach (var (name, bytes) in files) bytes.Length.ShouldBeLessThanOrEqualTo(GridArt.MaxBytes, name);
        var json = System.Text.Encoding.UTF8.GetString(files["pack.json"]);
        json.ShouldContain("\"name\": \"" + DisplayName(species) + "\"");
        json.ShouldContain("\"climb\": { \"file\": \"climb.png\"");
    }

    [Theory]
    [InlineData("hamster")]
    [InlineData("dog")]
    [InlineData("gecko")]
    [InlineData("goose")]
    [InlineData("pig")]
    [InlineData("elephant")]
    [InlineData("turtle")]
    [InlineData("duck")]
    [InlineData("rabbit")]
    [InlineData("frog")]
    [InlineData("penguin")]
    [InlineData("owl")]
    [InlineData("fox")]
    [InlineData("redpanda")]
    [InlineData("panda")]
    [InlineData("monkey")]
    [InlineData("capybara")]
    [InlineData("hedgehog")]
    [InlineData("sheep")]
    [InlineData("otter")]
    [InlineData("axolotl")]
    [InlineData("dragon")]
    [InlineData("snake")]
    public void Checked_in_pack_matches_the_generator(string species)
    {
        var files = Generate(species);
        var dir = Path.Combine(RepoRoot(), "assets", "builtin-pack-" + species);
        Directory.GetFiles(dir).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal)
            .ShouldBe(files.Keys.OrderBy(n => n, StringComparer.Ordinal));
        foreach (var (name, bytes) in files) File.ReadAllBytes(Path.Combine(dir, name)).ShouldBe(bytes, $"{species}/{name} is stale: run ArtGen --pet-packs");
    }

    private static string RepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "DesktopPet.sln"))) return d.FullName;
        throw new DirectoryNotFoundException("repo root");
    }

    private static int Count(char[,] f, char c) => f.Cast<char>().Count(x => x == c);

    [Theory]
    [MemberData(nameof(Strips))]
    public void Every_frame_is_64x64_palette_only_non_empty_and_clear_of_the_frame_edges(string species, string name)
    {
        var frames = Frames(species, name);
        frames.Count.ShouldBeInRange(1, GridArt.MaxFrames);
        if (name is "walk" or "walk_a" or "run_a") frames.Count.ShouldBeInRange(4, 8);
        foreach (var f in frames)
        {
            f.GetLength(0).ShouldBe(64); f.GetLength(1).ShouldBe(64);
            var opaque = 0;
            for (var y = 0; y < 64; y++)
                for (var x = 0; x < 64; x++)
                {
                    var c = f[y, x];
                    if (c == '.') continue;
                    PetPalette.Colors.ContainsKey(c).ShouldBeTrue($"{species}/{name}: '{c}'");
                    opaque++;
                }
            opaque.ShouldBeGreaterThan(300, $"{species}/{name}");
            for (var i = 0; i < 64; i++)
            {
                f[0, i].ShouldBe('.', $"{species}/{name} top row");
                f[i, 0].ShouldBe('.', $"{species}/{name} left column");
                f[i, 63].ShouldBe('.', $"{species}/{name} right column");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Strips))]
    public void Every_strip_encodes_to_a_PNG_inside_the_pack_limits_with_alpha_0_or_255(string species, string name)
    {
        var frames = Frames(species, name);
        var strip = GridArt.EncodeStrip(frames);
        strip.GetLength(1).ShouldBe(frames.Count * 64);
        strip.GetLength(1).ShouldBeLessThanOrEqualTo(GridArt.MaxStripWidth);
        var png = PetPalette.EncodePng(strip);
        png.Length.ShouldBeLessThanOrEqualTo(GridArt.MaxBytes);
        using var bmp = SKBitmap.Decode(png);
        for (var y = 0; y < bmp.Height; y++)
            for (var x = 0; x < bmp.Width; x++)
            {
                var a = bmp.GetPixel(x, y).Alpha;
                (a == 0 || a == 255).ShouldBeTrue($"{species}/{name} ({x},{y}) alpha {a}");
                (a == 0).ShouldBe(strip[y, x] == '.');
            }
    }

    [Theory]
    [MemberData(nameof(Strips))]
    public void Multi_frame_strips_actually_animate(string species, string name)
    {
        var keys = Frames(species, name).Select(Key).ToList();
        if (keys.Count > 1) keys.Distinct().Count().ShouldBeGreaterThan(1, $"{species}/{name}");
    }

    [Theory]
    [InlineData("hamster", "idle")]
    [InlineData("hamster", "walk")]
    [InlineData("dog", "idle")]
    [InlineData("dog", "walk")]
    [InlineData("dog", "idle_happy")]
    [InlineData("gecko", "idle")]
    [InlineData("gecko", "walk")]
    [InlineData("gecko", "idle_happy")]
    [InlineData("goose", "idle")]
    [InlineData("goose", "walk")]
    [InlineData("goose", "idle_happy")]
    public void Standing_frames_face_right_and_the_mirror_faces_left(string species, string name)
    {
        foreach (var f in Frames(species, name))
        {
            FacingScore(f).ShouldBeGreaterThan(2, $"{species}/{name}");
            FacingScore(GridArt.Flip(f)).ShouldBeLessThan(-2, $"{species}/{name} mirrored");
        }
    }

    [Theory]
    [InlineData("hamster")]
    [InlineData("dog")]
    [InlineData("gecko")]
    [InlineData("goose")]
    [InlineData("pig")]
    [InlineData("elephant")]
    [InlineData("turtle")]
    [InlineData("duck")]
    [InlineData("rabbit")]
    [InlineData("frog")]
    [InlineData("penguin")]
    [InlineData("owl")]
    [InlineData("fox")]
    [InlineData("redpanda")]
    [InlineData("panda")]
    [InlineData("monkey")]
    [InlineData("capybara")]
    [InlineData("hedgehog")]
    [InlineData("sheep")]
    [InlineData("otter")]
    [InlineData("axolotl")]
    [InlineData("dragon")]
    [InlineData("snake")]
    public void Idle_stands_on_one_ground_row(string species)
    {
        var rows = Frames(species, "idle").Select(LowestRow).Distinct().ToList();
        rows.Count.ShouldBe(1, species);
        rows[0].ShouldBeInRange(60, 63, species);
    }

    [Fact]
    public void The_hamster_is_smaller_than_the_cat_but_readable_and_the_dog_sits_between_them()
    {
        var cat = Width(CatV3Art.FramesFor("idle")[0]);
        var hamster = Width(HamsterArt.FramesFor("idle")[0]);
        var dog = Width(DogArt.FramesFor("idle")[0]);
        hamster.ShouldBeInRange(38, 46);
        hamster.ShouldBeLessThan(cat);
        dog.ShouldBeInRange(hamster + 3, cat, $"dog {dog}, cat {cat}, hamster {hamster}");
        Height(HamsterArt.FramesFor("idle")[0]).ShouldBeLessThan(Height(CatV3Art.FramesFor("idle")[0]));
    }

    [Fact]
    public void Climb_frames_hug_the_right_wall_like_the_cat()
    {
        foreach (var species in new[] { "hamster", "dog", "gecko", "goose" })
            foreach (var f in Frames(species, "climb")) Right(f).ShouldBeGreaterThanOrEqualTo(58, species);
    }

    [Fact]
    public void The_gecko_is_long_and_low_with_a_big_head_and_a_visible_smile()
    {
        var idle = GeckoArt.FramesFor("idle")[0];
        ((double)Width(idle)).ShouldBeGreaterThan(Height(idle) * 1.6, $"width {Width(idle)}, height {Height(idle)}");
        Height(idle).ShouldBeLessThan(Height(CatV3Art.FramesFor("idle")[0]));
        // the smile: a run of outline pixels inside the head, below the eye, at least 8 columns wide
        foreach (var name in new[] { "idle", "idle_happy", "eat" })
            foreach (var f in GeckoArt.FramesFor(name).Take(1))
                LongestInnerOutlineRun(f).ShouldBeGreaterThanOrEqualTo(8, name);
        // gecko flavour: the tongue (pink) leaves the mouth in idle_a and eat
        foreach (var name in new[] { "idle_a", "eat" })
            GeckoArt.FramesFor(name).Max(f => Count(f, 'P')).ShouldBeGreaterThan(8, name);
    }

    [Fact]
    public void The_goose_is_white_with_a_long_neck_and_its_orange_beak_is_the_front_of_its_head()
    {
        var idle = GooseArt.FramesFor("idle")[0];
        Count(idle, 'W').ShouldBeGreaterThan(Count(idle, 'S') * 2); // a white bird, grey only as shading
        Count(idle, 'N').ShouldBeGreaterThan(20);                  // orange beak and feet that read at 1x
        Height(idle).ShouldBeGreaterThanOrEqualTo(40);              // the long neck: a tall standing bird
        // the cursor prank holds the cursor at the front-most solid column of the upper half of the art: on the goose that
        // must be the beak tip (orange within 2 px), in every move the prank uses and with the wings spread
        foreach (var name in new[] { "idle", "walk", "run_a", "jump_a", "idle_happy", "idle_excited" })
            foreach (var (f, i) in GooseArt.FramesFor(name).Select((f, i) => (f, i)))
            {
                var rows = Enumerable.Range(0, 64).Where(y => Enumerable.Range(0, 64).Any(x => f[y, x] != '.')).ToList();
                var band = rows.Min() + (int)Math.Ceiling((rows.Max() - rows.Min() + 1) * 0.5);
                int front = -1, fy = -1;
                for (var y = rows.Min(); y < band; y++)
                    for (var x = 63; x > front; x--)
                        if (f[y, x] != '.') { front = x; fy = y; break; }
                var beak = false;
                for (var y = rows.Min(); y < band; y++)
                    for (var x = front - 2; x <= front; x++)
                        beak |= f[y, x] is 'N' or 'n';
                beak.ShouldBeTrue($"{name}[{i}]: front of the head at ({front},{fy}) is not the beak");
            }
        // wings spread in the jump, the excited flap and the throw: grey flight feathers up above the back (idle has none there)
        int Raised(char[,] f) => Enumerable.Range(0, 36).Sum(y => Enumerable.Range(0, 64).Count(x => f[y, x] is 'S' or 's'));
        Raised(idle).ShouldBe(0);
        foreach (var name in new[] { "jump_a", "idle_excited", "thrown" })
            foreach (var f in GooseArt.FramesFor(name))
                Raised(f).ShouldBeGreaterThan(8, name);
    }

    /// <summary>Longest chain of horizontally adjacent (allowing one step up or down) interior 'K' pixels on the right half.</summary>
    private static int LongestInnerOutlineRun(char[,] f)
    {
        bool Inner(int x, int y) => x > 0 && x < 63 && y > 0 && y < 63 && f[y, x] == 'K'
            && f[y - 1, x] != '.' && f[y + 1, x] != '.' && f[y, x - 1] != '.' && f[y, x + 1] != '.';
        var best = 0;
        for (var y = 1; y < 63; y++)
            for (var x = 32; x < 63; x++)
            {
                if (!Inner(x, y)) continue;
                int len = 1, cx = x, cy = y;
                while (true)
                {
                    var next = new[] { cy, cy - 1, cy + 1 }.FirstOrDefault(ny => Inner(cx + 1, ny), -1);
                    if (next < 0) break;
                    cx++; cy = next; len++;
                }
                best = Math.Max(best, len);
            }
        return best;
    }

    [Fact]
    public void The_cat_palette_is_unchanged_and_the_pet_palette_is_a_superset()
    {
        GridArt.Palette.Count.ShouldBe(7);
        foreach (var (k, v) in GridArt.Palette) PetPalette.Colors[k].ShouldBe(v);
        PetPalette.Colors.Values.ShouldAllBe(v => (v >> 24) == 0xFF);
    }

    // ---- helpers -----------------------------------------------------------

    /// <summary>
    /// Face features (eyes, nose, mouth) are outline-coloured pixels inside the art; their centroid sits ahead of the
    /// body's centroid on the side the pet faces. Positive = facing right.
    /// </summary>
    private static double FacingScore(char[,] f)
    {
        double sx = 0, n = 0, kx = 0, kn = 0;
        for (var y = 1; y < 63; y++)
            for (var x = 1; x < 63; x++)
            {
                if (f[y, x] == '.') continue;
                sx += x; n++;
                if (f[y, x] == 'K' && f[y - 1, x] != '.' && f[y + 1, x] != '.' && f[y, x - 1] != '.' && f[y, x + 1] != '.') { kx += x; kn++; }
            }
        return kx / kn - sx / n;
    }

    private static string Key(char[,] f) => string.Concat(f.Cast<char>());

    private static int LowestRow(char[,] f)
    {
        for (var y = 63; y >= 0; y--) for (var x = 0; x < 64; x++) if (f[y, x] != '.') return y;
        return -1;
    }

    private static IEnumerable<int> Cols(char[,] f) =>
        Enumerable.Range(0, 64).Where(x => Enumerable.Range(0, 64).Any(y => f[y, x] != '.'));

    private static int Width(char[,] f) => Cols(f).Max() - Cols(f).Min() + 1;
    private static int Right(char[,] f) => Cols(f).Max();

    private static int Height(char[,] f)
    {
        var rows = Enumerable.Range(0, 64).Where(y => Enumerable.Range(0, 64).Any(x => f[y, x] != '.')).ToList();
        return rows.Max() - rows.Min() + 1;
    }
}
