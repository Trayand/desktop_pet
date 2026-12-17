using DesktopPet.Core;
using DesktopPet.Platform.Windows;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

[Collection("BubbleTextSerial")]
public class BubbleTextTests
{
    [Fact]
    public void RenderText_ProducesPremultipliedBubbleWithTail()
    {
        var f = BubbleText.RenderText(BubbleKey.WelcomeBack, 1);
        f.Width.ShouldBeGreaterThan(f.Height);
        f.OpaqueBounds.Width.ShouldBeGreaterThan(0);
        for (var i = 0; i < f.Width * f.Height; i++)
        {
            var a = f.Bgra[i * 4 + 3];
            f.Bgra[i * 4].ShouldBeLessThanOrEqualTo(a);
            f.Bgra[i * 4 + 1].ShouldBeLessThanOrEqualTo(a);
            f.Bgra[i * 4 + 2].ShouldBeLessThanOrEqualTo(a);
        }
        // Tail: opaque pixels exist in the bottom rows near the horizontal centre.
        var cx = f.Width / 2;
        var found = false;
        for (var y = f.Height - 4; y < f.Height && !found; y++)
            for (var x = cx - 3; x <= cx + 3; x++)
                if (f.Bgra[(y * f.Width + x) * 4 + 3] != 0) { found = true; break; }
        found.ShouldBeTrue();
    }

    [Fact]
    public void RenderName_DrawsASanitisedNameAndIsNotCached()
    {
        var a = BubbleText.RenderName("Mochi", 1);
        a.OpaqueBounds.Width.ShouldBeGreaterThan(0);
        BubbleText.RenderName("Mochi", 1).ShouldNotBeSameAs(a);
        // Control characters and blank names fall back instead of throwing.
        BubbleText.RenderName("\u0001\n", 1).Width.ShouldBeGreaterThan(0);
        BubbleText.RenderName(new string('x', 500), 1).Width.ShouldBeLessThan(BubbleText.RenderName(new string('W', 24), 1).Width + 40);
    }

    [Fact]
    public void RenderText_CachesPerKeyAndScale()
    {
        BubbleText.RenderText(BubbleKey.Yum, 1).ShouldBeSameAs(BubbleText.RenderText(BubbleKey.Yum, 1));
        BubbleText.RenderText(BubbleKey.Yum, 1).ShouldNotBeSameAs(BubbleText.RenderText(BubbleKey.Yum, 2));
    }

    [Fact]
    public void EveryKeyRenders_AlsoWithMissingTypeface()
    {
        foreach (var k in Enum.GetValues<BubbleKey>()) BubbleText.RenderText(k, 1).Width.ShouldBeGreaterThan(0);
        BubbleText.TypefaceOverride = "No Such Font Family 12345";
        try
        {
            foreach (var k in Enum.GetValues<BubbleKey>()) BubbleText.RenderText(k, 1).OpaqueBounds.Width.ShouldBeGreaterThan(0);
        }
        finally { BubbleText.TypefaceOverride = null; }
    }

    [Fact]
    public void RenderQuit_RegionsInsideAndButtonsDrawn()
    {
        var (f, r) = BubbleText.RenderQuit(1);
        var all = new PxRect(0, 0, f.Width, f.Height);
        all.Contains(r.Bye).ShouldBeTrue();
        all.Contains(r.Stay).ShouldBeTrue();
        uint Px(int x, int y) => BitConverter.ToUInt32(f.Bgra, (y * f.Width + x) * 4);
        // Body colour sampled in the empty band between the label line and the button row, at the far left.
        var body = Px(r.Bye.Left + 3, r.Bye.Top - 2);
        Px(r.Bye.Center.X, r.Bye.Top + 3).ShouldNotBe(body);
        Px(r.Stay.Center.X, r.Stay.Top + 3).ShouldNotBe(body);
    }

    [Fact]
    public void NoPublicMethodAcceptsFreeText()
    {
        foreach (var m in typeof(BubbleText).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            m.GetParameters().ShouldAllBe(p => p.ParameterType != typeof(string));
    }
}
