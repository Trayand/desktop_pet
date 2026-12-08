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
}
