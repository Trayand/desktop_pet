namespace DesktopPet.Platform.Windows;

/// <summary>Tray icon pixels (D-11): face selection and the runtime-derived paused (dimmed) variant.</summary>
public static class TrayIconImaging
{
    /// <summary>Premultiplied BGRA to grayscale (Rec.601 luma) at half alpha, re-premultiplied. Transparent stays all-zero.</summary>
    public static FrameBuffer Dim(FrameBuffer src)
    {
        var n = src.Width * src.Height * 4;
        var dst = new byte[n];
        for (var i = 0; i < n; i += 4)
        {
            int a = src.Bgra[i + 3];
            if (a == 0) continue;

            // Un-premultiply to straight color first so the luma is the real color's luma.
            int b = Math.Min(255, src.Bgra[i] * 255 / a);
            int g = Math.Min(255, src.Bgra[i + 1] * 255 / a);
            int r = Math.Min(255, src.Bgra[i + 2] * 255 / a);
            var luma = (299 * r + 587 * g + 114 * b) / 1000;

            var newA = (a + 1) / 2;          // 255 -> 128
            var c = (byte)(luma * newA / 255); // premultiplied gray, always <= newA
            dst[i] = dst[i + 1] = dst[i + 2] = c;
            dst[i + 3] = (byte)newA;
        }
        return new FrameBuffer { Width = src.Width, Height = src.Height, Bgra = dst, OpaqueBounds = src.OpaqueBounds };
    }

    /// <summary>Smallest authored face (16/24/32) that is at least the system small-icon size, else 32.</summary>
    public static string PickFaceFile(int smallIconPx) => smallIconPx switch
    {
        <= 16 => "tray_face_16.png",
        <= 24 => "tray_face_24.png",
        <= 32 => "tray_face_32.png",
        _ => "tray_face_32.png",
    };

    /// <summary>Loads the face for the given small-icon size, nearest-neighbor scaled to exactly that size when it differs.</summary>
    public static FrameBuffer LoadFace(string assetDir, int smallIconPx)
    {
        var path = Path.Combine(assetDir, PickFaceFile(smallIconPx));
        var native = FrameLoader.Load(path, 1.0);
        return native.Width == smallIconPx
            ? native
            : FrameLoader.Load(path, (double)smallIconPx / native.Width);
    }
}
