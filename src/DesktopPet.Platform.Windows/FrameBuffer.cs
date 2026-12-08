namespace DesktopPet.Platform.Windows;

/// <summary>Premultiplied BGRA pixels, top-down, stride = Width * 4.</summary>
public sealed class FrameBuffer
{
    public int Width;
    public int Height;
    public byte[] Bgra = [];

    /// <summary>Bounding box of pixels with alpha &gt; 0, relative to the frame (Right/Bottom exclusive).</summary>
    public DesktopPet.Core.PxRect OpaqueBounds { get; init; }
}
