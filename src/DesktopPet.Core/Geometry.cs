namespace DesktopPet.Core;

/// <summary>Point in physical virtual-screen pixels (may be negative).</summary>
public readonly record struct PxPoint(int X, int Y);

/// <summary>Half-open rectangle in physical virtual-screen pixels.</summary>
public readonly record struct PxRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
    public PxPoint Center => new((Left + Right) / 2, (Top + Bottom) / 2);

    public bool Contains(PxPoint p) => Left <= p.X && p.X < Right && Top <= p.Y && p.Y < Bottom;

    public bool Contains(PxRect r) => Left <= r.Left && Top <= r.Top && r.Right <= Right && r.Bottom <= Bottom;

    public static PxRect FromTopLeft(PxPoint tl, int w, int h) => new(tl.X, tl.Y, tl.X + w, tl.Y + h);

    public PxRect Offset(int dx, int dy) => new(Left + dx, Top + dy, Right + dx, Bottom + dy);
}
