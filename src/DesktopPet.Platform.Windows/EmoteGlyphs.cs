using System.Runtime.CompilerServices;
using DesktopPet.Core;

namespace DesktopPet.Platform.Windows;

/// <summary>Hard-coded 5x5 glyph bitmaps (D-10, D-21): no assets, no new windows.</summary>
internal static class EmoteGlyphs
{
    public const int Size = 5;

    // (B, G, R) of each glyph; outline is dark.
    public static readonly (byte B, byte G, byte R) Outline = (40, 30, 30);

    public static bool TryGet(Emote emote, out string[] rows, out (byte B, byte G, byte R) color)
    {
        switch (emote)
        {
            case Emote.Heart:
                rows = ["01010", "11111", "11111", "01110", "00100"];
                color = (60, 40, 220);
                return true;
            case Emote.Zz:
                rows = ["11111", "00010", "00100", "01000", "11111"];
                color = (255, 230, 210);
                return true;
            case Emote.Exclaim:
                rows = ["00100", "00100", "00100", "00000", "00100"];
                color = (30, 220, 255);
                return true;
            case Emote.Hungry:
                rows = ["01010", "00000", "11111", "11111", "01110"]; // food bowl (ADR 0020)
                color = (40, 140, 230);
                return true;
            default:
                rows = [];
                color = default;
                return false;
        }
    }
}

/// <summary>
/// Draws an emote glyph top-right on a COPY of the pet frame. Composites are cached per (base frame reference,
/// emote) so the Present ReferenceEquals dedupe keeps working (Pitfall 4, TECH-11).
/// </summary>
public sealed class EmoteCompositor
{
    public const int DefaultCapacity = 16;

    private readonly record struct CompositeKey(FrameBuffer Frame, Emote Emote)
    {
        public bool Equals(CompositeKey other) => ReferenceEquals(Frame, other.Frame) && Emote == other.Emote;
        public override int GetHashCode() => HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Frame), Emote);
    }

    private readonly object _gate = new();
    private readonly int _capacity;
    private readonly Dictionary<CompositeKey, LinkedListNode<(CompositeKey Key, FrameBuffer Value)>> _map = new();
    private readonly LinkedList<(CompositeKey Key, FrameBuffer Value)> _order = new();

    public EmoteCompositor(int capacity = DefaultCapacity)
    {
        if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
        _capacity = capacity;
    }

    /// <summary>Number of cached composites (bounded LRU, D-16).</summary>
    internal int Count { get { lock (_gate) return _map.Count; } }

    /// <summary>Art-pixel scale for a frame width: max(1, round(width / 16)).</summary>
    internal static int Unit(int frameWidth) => Math.Max(1, (int)Math.Round(frameWidth / 16.0, MidpointRounding.AwayFromZero));

    /// <summary>Glyph box including outline, in frame pixels: x [W-8u, W-u), y [u, 8u).</summary>
    internal static PxRect GlyphRect(int frameWidth)
    {
        var u = Unit(frameWidth);
        return new PxRect(frameWidth - 8 * u, u, frameWidth - u, 8 * u);
    }

    public FrameBuffer Compose(FrameBuffer baseFrame, Emote emote)
    {
        ArgumentNullException.ThrowIfNull(baseFrame);
        if (emote == Emote.None || !EmoteGlyphs.TryGet(emote, out var rows, out var color)) return baseFrame;

        var key = new CompositeKey(baseFrame, emote);
        lock (_gate)
        {
            if (_map.TryGetValue(key, out var node))
            {
                _order.Remove(node);
                _order.AddFirst(node);
                return node.Value.Value;
            }
            var made = Draw(baseFrame, rows, color);
            _map[key] = _order.AddFirst((key, made));
            while (_map.Count > _capacity)
            {
                var last = _order.Last!;
                _order.RemoveLast();
                _map.Remove(last.Value.Key);
            }
            return made;
        }
    }

    private static FrameBuffer Draw(FrameBuffer src, string[] rows, (byte B, byte G, byte R) color)
    {
        int w = src.Width, h = src.Height;
        var bgra = new byte[w * h * 4];
        Array.Copy(src.Bgra, bgra, Math.Min(src.Bgra.Length, bgra.Length));

        var u = Unit(w);
        var rect = GlyphRect(w);

        // Unit grid 7x7: 1 outline cell around the 5x5 glyph.
        for (var gy = 0; gy < 7; gy++)
            for (var gx = 0; gx < 7; gx++)
            {
                var lit = IsLit(rows, gx - 1, gy - 1);
                var edge = !lit && (IsLit(rows, gx - 2, gy - 1) || IsLit(rows, gx, gy - 1) || IsLit(rows, gx - 1, gy - 2) ||
                                    IsLit(rows, gx - 1, gy) || IsLit(rows, gx - 2, gy - 2) || IsLit(rows, gx, gy - 2) ||
                                    IsLit(rows, gx - 2, gy) || IsLit(rows, gx, gy));
                if (!lit && !edge) continue;
                var c = lit ? color : EmoteGlyphs.Outline;
                for (var py = 0; py < u; py++)
                    for (var px = 0; px < u; px++)
                    {
                        int x = rect.Left + gx * u + px, y = rect.Top + gy * u + py;
                        if (x < 0 || y < 0 || x >= w || y >= h) continue;
                        Over(bgra, (y * w + x) * 4, c);
                    }
            }

        var glyphBounds = new PxRect(Math.Max(0, rect.Left), Math.Max(0, rect.Top), Math.Min(w, rect.Right), Math.Min(h, rect.Bottom));
        return new FrameBuffer
        {
            Width = w,
            Height = h,
            Bgra = bgra,
            OpaqueBounds = Union(src.OpaqueBounds, glyphBounds),
        };
    }

    private static bool IsLit(string[] rows, int x, int y) =>
        x >= 0 && y >= 0 && x < EmoteGlyphs.Size && y < EmoteGlyphs.Size && rows[y][x] == '1';

    // Source-over of an opaque source on premultiplied data: the destination pixel becomes the source.
    private static void Over(byte[] bgra, int i, (byte B, byte G, byte R) c)
    {
        bgra[i] = c.B;
        bgra[i + 1] = c.G;
        bgra[i + 2] = c.R;
        bgra[i + 3] = 255;
    }

    private static PxRect Union(PxRect a, PxRect b)
    {
        if (a.Right <= a.Left || a.Bottom <= a.Top) return b;
        return new PxRect(Math.Min(a.Left, b.Left), Math.Min(a.Top, b.Top), Math.Max(a.Right, b.Right), Math.Max(a.Bottom, b.Bottom));
    }
}
