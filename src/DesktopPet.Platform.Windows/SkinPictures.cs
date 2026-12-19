using System.Collections.Concurrent;
using DesktopPet.Core.Packs;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// ADR 0021: the small picture of a pet in the Settings picker: the first frame of its pack's idle strip. Read only when
/// asked for and cached until the strip file changes, so startup and idle time pay nothing.
/// </summary>
public static class SkinPictures
{
    private static readonly ConcurrentDictionary<string, (string File, DateTime Written, FrameBuffer Frame)> s_cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The first idle frame of the pack in <paramref name="packDir"/>, or null when the pack cannot be read.</summary>
    public static FrameBuffer? First(string packDir)
    {
        try
        {
            if (s_cache.TryGetValue(packDir, out var hit) && System.IO.File.GetLastWriteTimeUtc(hit.File) == hit.Written) return hit.Frame;
            var check = PackValidator.Validate(packDir);
            if (!check.IsValid || check.Manifest is not { } m || !m.Animations.TryGetValue("idle", out var idle)) return null;
            var path = Path.Combine(packDir, idle.File);
            var frame = FrameLoader.LoadFirstFrame(path, m.FrameWidth, m.FrameHeight);
            s_cache[packDir] = (path, System.IO.File.GetLastWriteTimeUtc(path), frame);
            return frame;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }
}
