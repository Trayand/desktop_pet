// Strip, manifest, placeholder and pack output of the generator, produced in memory (09-04, D-21).
// GenerateAll returns relative output path -> file bytes. examples/example-pack/README.md is deliberately NOT
// a key: it is hand-maintained and no code path here writes or overwrites it.
using System.Text;
using SkiaSharp;

namespace ArtGen.Core;

public static class PackArt
{
    public const string PlaceholderDir = "assets/placeholder";
    public const string BuiltinPackDir = "assets/builtin-pack";
    /// <summary>D-33: candidate v2 pack (not the default, not referenced by any csproj).</summary>
    public const string CandidatePackDir = "assets/builtin-pack-v2";
    public const string ExamplePackDir = "examples/example-pack";

    /// <summary>The seven placeholder frames/faces in their original order (name, grid).</summary>
    public static (string name, char[,] grid)[] PlaceholderGrids() =>
    [
        ("idle_0.png", GridArt.ToGrid("idle_0", GridArt.Idle0, 32, 2)),
        ("idle_1.png", GridArt.ToGrid("idle_1", GridArt.Idle1, 32, 2)),
        ("idle_blink.png", GridArt.ToGrid("idle_blink", GridArt.Blink, 32, 2)),
        ("held.png", GridArt.ToGrid("held", GridArt.Held, 32, 2)),
        ("tray_face_16.png", GridArt.ToGrid("face16", GridArt.Face16, 16, 1)),
        ("tray_face_24.png", GridArt.ToGrid("face24", GridArt.Face24, 24, 1)),
        ("tray_face_32.png", GridArt.ToGrid("face32", GridArt.Face32, 32, 1)),
    ];

    /// <summary>Every generated output file, keyed by repo-relative path with forward slashes.</summary>
    public static IReadOnlyDictionary<string, byte[]> GenerateAll()
    {
        var all = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);

        var icoEntries = new List<(int size, byte[] png)>();
        foreach (var (name, grid) in PlaceholderGrids())
        {
            var png = GridArt.EncodePng(grid, 1);
            all[PlaceholderDir + "/" + name] = png;
            if (name.StartsWith("tray_face_")) icoEntries.Add((grid.GetLength(1), png));
            var problems = AlphaProblems(name, png, grid.GetLength(1) == 64);
            if (problems.Count > 0) throw new InvalidOperationException(string.Join("; ", problems));
        }
        icoEntries.Sort((a, b) => a.size.CompareTo(b.size));
        all[PlaceholderDir + "/app.ico"] = GridArt.BuildIco(icoEntries);

        var g0 = GridArt.ToGrid("idle0", GridArt.Idle0, 32, 2); var g1 = GridArt.ToGrid("idle1", GridArt.Idle1, 32, 2);
        var gb = GridArt.ToGrid("blink", GridArt.Blink, 32, 2); var gh = GridArt.ToGrid("held", GridArt.Held, 32, 2);
        var walk = new List<char[,]>();
        for (var i = 0; i < GridArt.WalkRows.Length; i++) walk.Add(GridArt.ToGrid("walk" + i, GridArt.WalkRows[i], 32, 2));
        for (var i = 0; i < walk.Count; i++)
        {
            var feet = false;
            for (var x = 0; x < walk[i].GetLength(1); x++) if (walk[i][63, x] != '.') feet = true;
            if (feet != GridArt.WalkTouches[i]) throw new InvalidOperationException($"walk{i}: ground-line expectation violated");
        }

        var idle = new List<char[,]>();
        for (var rep = 0; rep < 4; rep++) for (var k = 0; k < 4; k++) idle.Add(rep % 2 == 0 ? g0 : g1);
        idle.Add(gb);
        all[BuiltinPackDir + "/idle.png"] = Strip("idle.png", idle);
        all[BuiltinPackDir + "/walk.png"] = Strip("walk.png", walk);
        all[BuiltinPackDir + "/held.png"] = Strip("held.png", [gh]);
        all[BuiltinPackDir + "/pack.json"] = Manifest("Calico", false, [("idle", 4), ("walk", 8), ("held", 1)]);

        all[ExamplePackDir + "/idle.png"] = Strip("idle.png", [GridArt.Flip(g0), GridArt.Flip(g1)]);
        all[ExamplePackDir + "/walk.png"] = Strip("walk.png", walk.Take(4).Select(GridArt.Flip).ToList());
        all[ExamplePackDir + "/held.png"] = Strip("held.png", [GridArt.Flip(gh)]);
        all[ExamplePackDir + "/sleep.png"] = Strip("sleep.png", [GridArt.Flip(gb), GridArt.Flip(g0)]);
        all[ExamplePackDir + "/pack.json"] = Manifest("Example Pack", true, [("idle", 2), ("walk", 6), ("held", 1), ("sleep", 1)]);

        // D-33: the v2 pack is a CANDIDATE next to the shipped pack. It does not replace assets/builtin-pack.
        foreach (var s in PackSpec.Strips)
        {
            var frames = PackSpec.FramesFor(s.Name)
                .Select((rows, i) => GridArt.ToGrid(s.Name + i, rows, 32, 2)).ToList();
            if (frames.Count != s.Frames) throw new InvalidOperationException($"{s.Name}: spec says {s.Frames} frames, art has {frames.Count}");
            all[CandidatePackDir + "/" + s.Name + ".png"] = Strip(s.Name + ".png", frames);
        }
        all[CandidatePackDir + "/pack.json"] = new UTF8Encoding(false).GetBytes(PackSpec.ManifestJson());
        return all;
    }

    private static byte[] Strip(string file, IReadOnlyList<char[,]> frames)
    {
        var strip = GridArt.EncodeStrip(frames);
        if (strip.GetLength(1) > GridArt.MaxStripWidth || frames.Count > GridArt.MaxFrames)
            throw new InvalidOperationException($"{file}: exceeds strip limits");
        var png = GridArt.EncodePng(strip, 1);
        if (png.Length > GridArt.MaxBytes) throw new InvalidOperationException($"{file}: exceeds 1MB");
        var problems = AlphaProblems(file, png, false);
        if (problems.Count > 0) throw new InvalidOperationException(string.Join("; ", problems));
        foreach (var f in frames)
            for (var y = 0; y < f.GetLength(0); y++)
                for (var x = 0; x < f.GetLength(1); x++)
                    if ((x < 8 || x >= f.GetLength(1) - 8) && f[y, x] != '.') throw new InvalidOperationException($"{file}: margin violated");
        return png;
    }

    private static byte[] Manifest(string name, bool facesLeft, (string anim, int fps)[] anims)
    {
        var sb = new StringBuilder();
        sb.Append("{\n  \"schemaVersion\": 1,\n");
        sb.Append($"  \"name\": \"{name}\",\n  \"frameWidth\": 64,\n  \"frameHeight\": 64,\n");
        sb.Append($"  \"facesLeft\": {(facesLeft ? "true" : "false")},\n  \"animations\": {{\n");
        for (var i = 0; i < anims.Length; i++)
            sb.Append($"    \"{anims[i].anim}\": {{ \"file\": \"{anims[i].anim}.png\", \"fps\": {anims[i].fps}, \"loop\": true }}{(i == anims.Length - 1 ? "" : ",")}\n");
        sb.Append("  }\n}\n");
        return new UTF8Encoding(false).GetBytes(sb.ToString());
    }

    /// <summary>Alpha must be strictly 0 or 255; frames additionally need feet on the bottom row and an 8 px margin.</summary>
    public static List<string> AlphaProblems(string name, byte[] png, bool isFrame)
    {
        var problems = new List<string>();
        using var bmp = SKBitmap.Decode(png);
        for (var y = 0; y < bmp.Height; y++)
            for (var x = 0; x < bmp.Width; x++)
            {
                var a = bmp.GetPixel(x, y).Alpha;
                if (a != 0 && a != 255) { problems.Add($"{name}: alpha-check FAILED"); y = bmp.Height; break; }
            }
        if (isFrame)
        {
            var feet = false;
            for (var x = 0; x < bmp.Width; x++) if (bmp.GetPixel(x, bmp.Height - 1).Alpha == 255) feet = true;
            var margin = true;
            for (var y = 0; y < bmp.Height; y++)
                for (var x = 0; x < bmp.Width; x++)
                    if ((x < 8 || x >= bmp.Width - 8) && bmp.GetPixel(x, y).Alpha != 0) margin = false;
            if (!feet) problems.Add($"{name}: no feet on bottom row");
            if (!margin) problems.Add($"{name}: margin violated");
        }
        return problems;
    }

    /// <summary>Number of fully opaque pixels (for the exe's progress lines).</summary>
    public static int OpaquePixels(byte[] png)
    {
        using var bmp = SKBitmap.Decode(png);
        var opaque = 0;
        for (var y = 0; y < bmp.Height; y++)
            for (var x = 0; x < bmp.Width; x++)
                if (bmp.GetPixel(x, y).Alpha == 255) opaque++;
        return opaque;
    }

    private static void Paint(SKBitmap bmp, char[,] g, int ox, int oy, int scale)
    {
        for (var y = 0; y < g.GetLength(0); y++)
            for (var x = 0; x < g.GetLength(1); x++)
            {
                var c = g[y, x];
                if (c == '.') continue;
                var col = new SKColor(GridArt.Palette[c]);
                for (var dy = 0; dy < scale; dy++)
                    for (var dx = 0; dx < scale; dx++)
                        bmp.SetPixel(ox + x * scale + dx, oy + y * scale + dy, col);
            }
    }

    /// <summary>Mid-grey contact sheet: frames at 4x (256 px each), tray faces at 8x on a second row.</summary>
    public static void WritePreview(string path)
    {
        var files = PlaceholderGrids();
        const int pad = 16;
        using var bmp = new SKBitmap(4 * 256 + 5 * pad, 256 + 256 + 3 * pad);
        bmp.Erase(new SKColor(0x80, 0x80, 0x80));
        var x0 = pad;
        for (var i = 0; i < 4; i++) { Paint(bmp, files[i].grid, x0, pad, 4); x0 += 256 + pad; }
        x0 = pad;
        for (var i = 4; i < 7; i++)
        {
            var size = files[i].grid.GetLength(0);
            Paint(bmp, files[i].grid, x0, 256 + 2 * pad, 8);
            x0 += size * 8 + pad;
        }
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
    }
}
