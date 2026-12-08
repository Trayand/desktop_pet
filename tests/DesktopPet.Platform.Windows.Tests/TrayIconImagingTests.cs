using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

public class TrayIconImagingTests
{
    [Fact]
    public void Dim_OpaqueOrange_IsHalfAlphaGrayPremultiplied()
    {
        // #F2B26B opaque, premultiplied BGRA.
        var src = new FrameBuffer { Width = 1, Height = 1, Bgra = [0x6B, 0xB2, 0xF2, 0xFF] };
        var d = TrayIconImaging.Dim(src);
        d.Bgra[3].ShouldBeInRange((byte)127, (byte)128);
        d.Bgra[0].ShouldBe(d.Bgra[1]);
        d.Bgra[1].ShouldBe(d.Bgra[2]);
        d.Bgra[0].ShouldBeLessThanOrEqualTo(d.Bgra[3]);
        d.Bgra[0].ShouldBeGreaterThan((byte)0);
    }

    [Fact]
    public void Dim_TransparentPixel_StaysAllZero()
    {
        var src = new FrameBuffer { Width = 1, Height = 1, Bgra = [0, 0, 0, 0] };
        TrayIconImaging.Dim(src).Bgra.ShouldBe(new byte[] { 0, 0, 0, 0 });
    }

    [Theory]
    [InlineData(16, "tray_face_16.png")]
    [InlineData(20, "tray_face_24.png")]
    [InlineData(24, "tray_face_24.png")]
    [InlineData(40, "tray_face_32.png")]
    public void PickFaceFile_PicksSmallestAtLeastRequested(int px, string expected) =>
        TrayIconImaging.PickFaceFile(px).ShouldBe(expected);

    [Fact]
    public void LoadFace_ScalesToExactSize()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "assets", "placeholder");
        var f = TrayIconImaging.LoadFace(dir, 20);
        f.Width.ShouldBe(20);
        f.Height.ShouldBe(20);
    }
}
