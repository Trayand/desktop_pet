using SkiaSharp;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>Synthetic packs drawn in test code (D-15): solid or patterned rectangles, nothing third-party.</summary>
internal static class PackFixtures
{
    public static string NewTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dpet-tool-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static void Delete(string dir)
    {
        try { Directory.Delete(dir, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("DesktopPet.sln not found above " + AppContext.BaseDirectory);
    }

    /// <summary>A transparent border around an opaque, varied-colour block: alpha is only 0 or 255.</summary>
    public static SKColor Block(int x, int y) =>
        y < 8 ? new SKColor(0, 0, 0, 0) : new SKColor((byte)(x * 7 + y * 3), (byte)(x * 13 + y), (byte)(x + y * 11), 255);

    public static void WritePng(string path, int width, int height, Func<int, int, SKColor>? pixel = null)
    {
        pixel ??= Block;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Unpremul));
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                bitmap.SetPixel(x, y, pixel(x, y));
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
    }

    public static string Anim(string file, string fps = "8") => $"{{ \"file\": \"{file}\", \"fps\": {fps} }}";

    public static string StandardAnimations(string idleFps = "8") =>
        $"{{ \"idle\": {Anim("idle.png", idleFps)}, \"walk\": {Anim("walk.png")}, \"held\": {Anim("held.png")} }}";

    public static string Manifest(string animations, int schemaVersion = 1, int frameWidth = 64, int frameHeight = 64, string extra = "") =>
        $"{{ \"schemaVersion\": {schemaVersion}, \"frameWidth\": {frameWidth}, \"frameHeight\": {frameHeight}, {extra} \"animations\": {animations} }}";

    public static void WriteManifest(string dir, string json) => File.WriteAllText(Path.Combine(dir, "pack.json"), json);

    public static void WriteValidPack(string dir, int schemaVersion = 1)
    {
        WriteManifest(dir, Manifest(StandardAnimations(), schemaVersion));
        WritePng(Path.Combine(dir, "idle.png"), 128, 64);
        WritePng(Path.Combine(dir, "walk.png"), 256, 64);
        WritePng(Path.Combine(dir, "held.png"), 64, 64);
    }

    /// <summary>Cuts a file short, keeping at least the first 40 bytes so the PNG header stays readable.</summary>
    public static void Truncate(string path, int bytesToKeep)
    {
        var bytes = File.ReadAllBytes(path);
        var keep = Math.Max(40, bytesToKeep);
        if (keep >= bytes.Length) throw new InvalidOperationException($"{path} has only {bytes.Length} bytes");
        File.WriteAllBytes(path, bytes[..keep]);
    }
}
