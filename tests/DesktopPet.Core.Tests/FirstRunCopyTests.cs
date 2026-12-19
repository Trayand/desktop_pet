using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class FirstRunCopyTests
{
    [Fact]
    public void Heading_and_buttons()
    {
        FirstRunCopy.Heading.ShouldBe("Hi, I'm your Desktop Pet!");
        FirstRunCopy.GotIt.ShouldBe("Got it");
        FirstRunCopy.OpenSettings.ShouldBe("Open settings");
        FirstRunCopy.DelaySeconds.ShouldBe(1.5);
    }

    [Fact]
    public void Bullets_verbatim()
    {
        FirstRunCopy.Bullets("Ctrl+Alt+Shift+P").ShouldBe(new[]
        {
            "Click me to say hello, drag me to carry me around, and click my bowl to feed me.",
            "Click my tray icon (bottom right, maybe under the ^ arrow) for Pause, Hide, Feed and Settings.",
            "To quit, use the tray menu, then Quit. I'll ask first.",
            "Pranks are opt-in and off by default.",
            "Sometimes I'll dodge a click for fun. Turn that off in Settings.",
            "I check for updates in the background; you can turn that off in Settings.",
            "Want me gone right now? Press Ctrl+Alt+Shift+P and I hide instantly.",
        });
    }

    [Fact]
    public void Other_combo_is_substituted()
    {
        FirstRunCopy.Bullets("Ctrl+F12")[6].ShouldBe("Want me gone right now? Press Ctrl+F12 and I hide instantly.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Missing_combo_fallback(string? combo)
    {
        FirstRunCopy.Bullets(combo)[6].ShouldBe("Want me gone right now? Open Settings to set a panic hotkey.");
    }

    [Fact]
    public void Update_disclosure_is_short_and_points_to_settings()
    {
        var b = FirstRunCopy.Bullets("Ctrl+P");
        b.Count.ShouldBe(7);
        var s = FirstRunCopy.UpdateBullet;
        b.ShouldContain(s);
        s.Length.ShouldBeLessThanOrEqualTo(110);
        s.Count(c => c is '.' or '!' or '?').ShouldBeLessThanOrEqualTo(2);
        s.ShouldContain("update");
        s.ShouldContain("Settings");
        s.ShouldNotContain("http");
        s.ShouldNotContain("://");
        s.ShouldNotContain("www");
    }

    [Fact]
    public void Dodge_bullet_is_short_ascii_and_sits_at_index_4()
    {
        var b = FirstRunCopy.Bullets("Ctrl+P");
        var s = b[4];
        s.ShouldBe("Sometimes I'll dodge a click for fun. Turn that off in Settings.");
        s.Length.ShouldBeLessThanOrEqualTo(110);
        s.Count(c => c is '.' or '!' or '?').ShouldBeLessThanOrEqualTo(2);
        s.ShouldAllBe(c => c >= 0x20 && c <= 0x7E);
        b[5].ShouldBe(FirstRunCopy.UpdateBullet);
    }

    [Fact]
    public void Sound_checkbox_copy_is_short_ascii_and_not_a_bullet()
    {
        var s = FirstRunCopy.SoundCheckbox;
        s.ShouldBe("Let your pets make little sounds");
        s.Length.ShouldBeLessThanOrEqualTo(110);
        s.ShouldAllBe(c => c >= 0x20 && c <= 0x7E);
        FirstRunCopy.Bullets("Ctrl+P").ShouldNotContain(s);
    }

    [Fact]
    public void Policy()
    {
        FirstRunPolicy.ShouldShow(false).ShouldBeTrue();
        FirstRunPolicy.ShouldShow(true).ShouldBeFalse();
    }

    [Fact]
    public void No_dashes()
    {
        foreach (var s in FirstRunCopy.Bullets("Ctrl+P").Append(FirstRunCopy.Heading).Concat(FirstRunCopy.Bullets(null)).Append(FirstRunCopy.SoundCheckbox))
        {
            s.ShouldNotContain("—");
            s.ShouldNotContain("--");
        }
    }
}
