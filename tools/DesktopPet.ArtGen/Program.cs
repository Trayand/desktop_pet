// Thin wrapper over ArtGen.Core (D-21). All art, encoding and hashing lives in the library.
// Usage: dotnet run --project tools/DesktopPet.ArtGen -- [outDir] [--packs <repoRoot>] [--preview <path>] [--update-goldens <path>]
//   outDir (default assets/placeholder) keeps the Phase 1 placeholder output; --packs additionally writes
//   <repoRoot>/assets/builtin-pack and <repoRoot>/examples/example-pack (strips + pack.json). The example pack's
//   README.md is hand-maintained and is never written. --update-goldens <path> is the ONLY way the golden JSON
//   is rewritten (D-20); it writes just that file. --contact-sheet <path> renders every v2 pack frame to one preview
//   PNG (D-19) and writes just that file.
using ArtGen.Core;

internal static class Program
{
    private static int Main(string[] args)
    {
        // README images: --readme-art <dir> writes pets-lineup.png and scene.png (the house and bowl come from the app's own
        // PropSprites). Writes nothing else.
        var readmeIdx = Array.IndexOf(args, "--readme-art");
        if (readmeIdx >= 0 && readmeIdx + 1 < args.Length)
        {
            var props = new ReadmeProps(
                size => ToBitmap(DesktopPet.Platform.Windows.PropSprites.House(size, occupied: true, DesktopPet.Core.HouseGuest.Hamster)),
                size => ToBitmap(DesktopPet.Platform.Windows.PropSprites.Bowl(size, full: true)));
            foreach (var path in ReadmeArt.Write(args[readmeIdx + 1], props)) Console.WriteLine("written: " + path + " (" + new FileInfo(path).Length + " bytes)");
            return 0;
        }

        // New species. --pet-packs <repoRoot> writes <repoRoot>/assets/builtin-pack-hamster, -dog, -gecko and -goose (strips +
        // pack.json). --pet-preview <dir> writes <species>-full.png (4x, one labelled row per strip), <species>-full-2x-a/b.png
        // (2x halves for a quick look) and <species>-actual.png (1x, next to the cat). Writes nothing else.
        var packsIdx = Array.IndexOf(args, "--pet-packs");
        var petIdx = Array.IndexOf(args, "--pet-preview");
        if ((packsIdx >= 0 && packsIdx + 1 < args.Length) || (petIdx >= 0 && petIdx + 1 < args.Length))
        {
            var species = new (string Name, string PackDir, Func<IReadOnlyDictionary<string, byte[]>> Generate, Func<IReadOnlyList<(string, IReadOnlyList<char[,]>)>> All)[]
            {
                ("hamster", HamsterArt.PackDir, HamsterArt.Generate, HamsterArt.All),
                ("dog", DogArt.PackDir, DogArt.Generate, DogArt.All),
                ("gecko", GeckoArt.PackDir, GeckoArt.Generate, GeckoArt.All),
                ("goose", GooseArt.PackDir, GooseArt.Generate, GooseArt.All),
                ("pig", PigArt.PackDir, PigArt.Generate, PigArt.All),
                ("elephant", ElephantArt.PackDir, ElephantArt.Generate, ElephantArt.All),
                ("turtle", TurtleArt.PackDir, TurtleArt.Generate, TurtleArt.All),
                ("duck", DuckArt.PackDir, DuckArt.Generate, DuckArt.All),
                ("rabbit", RabbitArt.PackDir, RabbitArt.Generate, RabbitArt.All),
                ("frog", FrogArt.PackDir, FrogArt.Generate, FrogArt.All),
                ("penguin", PenguinArt.PackDir, PenguinArt.Generate, PenguinArt.All),
                ("owl", OwlArt.PackDir, OwlArt.Generate, OwlArt.All),
                ("fox", FoxArt.PackDir, FoxArt.Generate, FoxArt.All),
                ("redpanda", RedPandaArt.PackDir, RedPandaArt.Generate, RedPandaArt.All),
                ("panda", PandaArt.PackDir, PandaArt.Generate, PandaArt.All),
                ("monkey", MonkeyArt.PackDir, MonkeyArt.Generate, MonkeyArt.All),
                ("capybara", CapybaraArt.PackDir, CapybaraArt.Generate, CapybaraArt.All),
                ("hedgehog", HedgehogArt.PackDir, HedgehogArt.Generate, HedgehogArt.All),
                ("sheep", SheepArt.PackDir, SheepArt.Generate, SheepArt.All),
                ("otter", OtterArt.PackDir, OtterArt.Generate, OtterArt.All),
                ("axolotl", AxolotlArt.PackDir, AxolotlArt.Generate, AxolotlArt.All),
                ("dragon", DragonArt.PackDir, DragonArt.Generate, DragonArt.All),
                ("snake", SnakeArt.PackDir, SnakeArt.Generate, SnakeArt.All),
            };
            if (packsIdx >= 0)
                foreach (var s in species)
                {
                    var dir = Path.Combine(args[packsIdx + 1], s.PackDir);
                    Directory.CreateDirectory(dir);
                    IReadOnlyDictionary<string, byte[]> files;
                    try { files = s.Generate(); }
                    catch (InvalidOperationException ex) { Console.Error.WriteLine(s.Name + ": " + ex.Message); return 1; }
                    foreach (var (name, bytes) in files) File.WriteAllBytes(Path.Combine(dir, name), bytes);
                    Console.WriteLine(s.Name + " pack written: " + dir + " (" + files.Count + " files)");
                }
            if (petIdx >= 0)
            {
                var dir = args[petIdx + 1];
                Directory.CreateDirectory(dir);
                var cat = CatV3Art.FramesFor("idle")[0];
                // --only a,b,c (optional): writes just <species>-only.png (4x) and <species>-only-actual.png for those strips.
                var onlyIdx = Array.IndexOf(args, "--only");
                var onlyNames = onlyIdx >= 0 && onlyIdx + 1 < args.Length ? args[onlyIdx + 1].Split(',') : null;
                foreach (var s in species)
                {
                    var rows = s.All();
                    if (onlyNames != null)
                    {
                        var picked = rows.Where(r => onlyNames.Contains(r.Item1)).ToList();
                        if (picked.Count == 0) continue;
                        File.WriteAllBytes(Path.Combine(dir, s.Name + "-only.png"), PetSheets.Sheet(s.Name + " (4x)", picked, 4));
                        File.WriteAllBytes(Path.Combine(dir, s.Name + "-only-actual.png"), PetSheets.ActualSize(picked, cat));
                        Console.WriteLine(s.Name + " focused preview written: " + dir);
                        continue;
                    }
                    File.WriteAllBytes(Path.Combine(dir, s.Name + "-full.png"), PetSheets.Sheet(s.Name + " (4x)", rows, 4));
                    File.WriteAllBytes(Path.Combine(dir, s.Name + "-full-2x-a.png"), PetSheets.Sheet(s.Name + " (2x, 1/2)", rows.Take(16).ToList(), 2));
                    File.WriteAllBytes(Path.Combine(dir, s.Name + "-full-2x-b.png"), PetSheets.Sheet(s.Name + " (2x, 2/2)", rows.Skip(16).ToList(), 2));
                    File.WriteAllBytes(Path.Combine(dir, s.Name + "-actual.png"), PetSheets.ActualSize(rows, cat));
                    Console.WriteLine(s.Name + " preview written: " + dir);
                }
            }
            return 0;
        }

        // v3 side-view cat: --cat-v3 <packDir> and/or --cat-v3-sheet <png> [--only a,b] [--scale n]. Writes nothing else.
        string? v3Dir = null, v3Sheet = null, only = null;
        var scale = 4;
        for (var i = 0; i + 1 < args.Length; i++)
        {
            if (args[i] == "--cat-v3") v3Dir = args[i + 1];
            else if (args[i] == "--cat-v3-sheet") v3Sheet = args[i + 1];
            else if (args[i] == "--only") only = args[i + 1];
            else if (args[i] == "--scale") scale = int.Parse(args[i + 1]);
        }
        if (v3Dir != null || v3Sheet != null)
        {
            if (v3Dir != null)
            {
                Directory.CreateDirectory(v3Dir);
                foreach (var (name, bytes) in CatV3Art.Generate()) File.WriteAllBytes(Path.Combine(v3Dir, name), bytes);
                Console.WriteLine("v3 pack written: " + v3Dir + " (" + CatV3Art.Strips().Sum(s => s.Frames) + " frames)");
            }
            if (v3Sheet != null)
            {
                var names = only?.Split(',');
                File.WriteAllBytes(v3Sheet, CatV3Art.Sheet(scale, 9, names == null ? null : names.Contains));
                Console.WriteLine("v3 sheet written: " + v3Sheet);
            }
            return 0;
        }

        string? outDir = null, previewPath = null, packsRoot = null, goldensPath = null, contactPath = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--contact-sheet" && i + 1 < args.Length) contactPath = args[++i];
            else if (args[i] == "--packs" && i + 1 < args.Length) packsRoot = args[++i];
            else if (args[i] == "--preview" && i + 1 < args.Length) previewPath = args[++i];
            else if (args[i] == "--update-goldens" && i + 1 < args.Length) goldensPath = args[++i];
            else if (!args[i].StartsWith("--") && outDir == null) outDir = args[i];
        }

        if (contactPath != null)
        {
            // D-19: preview artefact only. Writes exactly this file and nothing else (no assets/ or examples/ output).
            ContactSheet.WriteTo(contactPath);
            Console.WriteLine("contact sheet written: " + contactPath);
            return 0;
        }

        IReadOnlyDictionary<string, byte[]> all;
        try { all = PackArt.GenerateAll(); }
        catch (InvalidOperationException ex) { Console.Error.WriteLine(ex.Message); return 1; }

        if (goldensPath != null)
        {
            File.WriteAllText(goldensPath, GoldenHashes.ToJson(all), new System.Text.UTF8Encoding(false));
            Console.WriteLine("goldens written: " + goldensPath + " (" + all.Count + " entries)");
            return 0;
        }

        outDir ??= "assets/placeholder";
        Directory.CreateDirectory(outDir);

        foreach (var (name, _) in PackArt.PlaceholderGrids())
        {
            var png = all[PackArt.PlaceholderDir + "/" + name];
            File.WriteAllBytes(Path.Combine(outDir, name), png);
            Console.WriteLine($"{name}: alpha-check OK ({PackArt.OpaquePixels(png)} opaque px)");
        }
        File.WriteAllBytes(Path.Combine(outDir, "app.ico"), all[PackArt.PlaceholderDir + "/app.ico"]);
        Console.WriteLine("app.ico written (16/24/32)");

        if (previewPath != null)
        {
            PackArt.WritePreview(previewPath);
            Console.WriteLine("preview written: " + previewPath);
        }

        if (packsRoot != null)
        {
            foreach (var (rel, bytes) in all)
            {
                if (rel.StartsWith(PackArt.PlaceholderDir + "/")) continue;
                var path = Path.Combine(packsRoot, rel.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, bytes);
                if (rel.EndsWith(".png")) Console.WriteLine($"{Path.GetFileName(rel)}: alpha-check OK ({PackArt.OpaquePixels(bytes)} opaque px)");
            }
        }
        return 0;
    }

    /// <summary>Copies a premultiplied BGRA prop frame into a SkiaSharp bitmap.</summary>
    private static SkiaSharp.SKBitmap ToBitmap(DesktopPet.Platform.Windows.FrameBuffer f)
    {
        var bmp = new SkiaSharp.SKBitmap(new SkiaSharp.SKImageInfo(f.Width, f.Height, SkiaSharp.SKColorType.Bgra8888, SkiaSharp.SKAlphaType.Premul));
        System.Runtime.InteropServices.Marshal.Copy(f.Bgra, 0, bmp.GetPixels(), f.Bgra.Length);
        return bmp;
    }
}
