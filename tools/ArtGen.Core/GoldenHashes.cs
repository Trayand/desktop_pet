// Golden hashing (D-20, B4 contract). Rules by extension:
//   .png        SHA-256 (lowercase hex) of the DECODED RGBA8888 pixel bytes, never the PNG bytes
//   .json/.md   SHA-256 of the UTF-8 text after normalising CRLF to LF (no other change)
//   .ico        SHA-256 of the RAW file bytes
//   other       throws
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SkiaSharp;

namespace ArtGen.Core;

public static class GoldenHashes
{
    public static string DecodedRgbaSha256(byte[] png)
    {
        using var codec = SKCodec.Create(new SKMemoryStream(png)) ?? throw new InvalidOperationException("not a decodable image");
        var target = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var bmp = new SKBitmap(target);
        var result = codec.GetPixels(target, bmp.GetPixels());
        if (result != SKCodecResult.Success && result != SKCodecResult.IncompleteInput)
            throw new InvalidOperationException("PNG decode failed: " + result);
        return Hex(SHA256.HashData(bmp.GetPixelSpan()));
    }

    public static string TextSha256(byte[] utf8)
    {
        var text = new UTF8Encoding(false).GetString(utf8).Replace("\r\n", "\n");
        return Hex(SHA256.HashData(new UTF8Encoding(false).GetBytes(text)));
    }

    public static string RawSha256(byte[] bytes) => Hex(SHA256.HashData(bytes));

    public static string HashFor(string relativePath, byte[] bytes)
    {
        var ext = Path.GetExtension(relativePath).ToLowerInvariant();
        return ext switch
        {
            ".png" => DecodedRgbaSha256(bytes),
            ".json" or ".md" => TextSha256(bytes),
            ".ico" => RawSha256(bytes),
            _ => throw new ArgumentException("no golden rule for extension '" + ext + "': " + relativePath),
        };
    }

    public static string ToJson(IReadOnlyDictionary<string, byte[]> files)
    {
        var sb = new StringBuilder();
        sb.Append("{\n  \"files\": [\n");
        var keys = files.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
        for (var i = 0; i < keys.Count; i++)
            sb.Append($"    {{ \"path\": \"{keys[i]}\", \"sha256\": \"{HashFor(keys[i], files[keys[i]])}\" }}{(i == keys.Count - 1 ? "" : ",")}\n");
        sb.Append("  ]\n}\n");
        return sb.ToString();
    }

    public static IReadOnlyDictionary<string, string> Parse(string json)
    {
        var map = new SortedDictionary<string, string>(StringComparer.Ordinal);
        using var doc = JsonDocument.Parse(json);
        foreach (var e in doc.RootElement.GetProperty("files").EnumerateArray())
            map.Add(e.GetProperty("path").GetString()!, e.GetProperty("sha256").GetString()!);
        return map;
    }

    private static string Hex(byte[] hash) => Convert.ToHexString(hash).ToLowerInvariant();
}
