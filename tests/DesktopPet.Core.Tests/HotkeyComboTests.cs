using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class HotkeyComboTests
{
    [Fact]
    public void Default_IsCtrlAltShiftP()
    {
        var d = HotkeyCombo.Default;
        d.Modifiers.ShouldBe(HotkeyModifiers.Alt | HotkeyModifiers.Ctrl | HotkeyModifiers.Shift);
        d.VirtualKey.ShouldBe(0x50);
        d.Format().ShouldBe("Ctrl+Alt+Shift+P");
    }

    [Fact]
    public void TryParse_Canonical_Succeeds()
    {
        HotkeyCombo.TryParse("Ctrl+Alt+Shift+P", out var c).ShouldBeTrue();
        c.ShouldBe(HotkeyCombo.Default);
    }

    [Fact]
    public void TryParse_CaseInsensitiveAnyOrderWhitespace_FormatsCanonical()
    {
        HotkeyCombo.TryParse("p + ALT+ctrl", out var c).ShouldBeTrue();
        c.Format().ShouldBe("Ctrl+Alt+P");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Ctrl+P")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Win+Ctrl+Alt+P")]
    [InlineData("Ctrl+Alt+Windows+P")]
    [InlineData("Ctrl+Alt+Super+P")]
    [InlineData("Ctrl+Alt+F12")]
    [InlineData("Ctrl+Alt+Esc")]
    [InlineData("Ctrl+Alt+Escape")]
    [InlineData("Ctrl+Alt+F13")]
    [InlineData("Ctrl+Alt+Tab")]
    [InlineData("Ctrl+Alt+Space")]
    [InlineData("Ctrl+Alt+-")]
    [InlineData("Ctrl+Ctrl+P")]
    [InlineData("Ctrl+Alt+F0")]
    [InlineData("Ctrl+Alt+F01")]
    [InlineData("Ctrl+Alt+P+Q")]
    public void TryParse_Rejects(string? text)
    {
        HotkeyCombo.TryParse(text, out _).ShouldBeFalse();
    }

    [Fact]
    public void TryParse_TooLong_Rejected()
    {
        HotkeyCombo.TryParse("Ctrl+Alt+Shift+" + new string(' ', 30) + "P", out _).ShouldBeFalse();
    }

    [Fact]
    public void TryCreate_F11_HasVk7A()
    {
        HotkeyCombo.TryCreate(HotkeyModifiers.Ctrl | HotkeyModifiers.Shift, "F11", out var c, out var r).ShouldBeTrue();
        r.ShouldBeNull();
        c.VirtualKey.ShouldBe(0x7A);
    }

    [Fact]
    public void TryCreate_OneModifier_Reason()
    {
        HotkeyCombo.TryCreate(HotkeyModifiers.Ctrl, "P", out _, out var r).ShouldBeFalse();
        r.ShouldBe("Use at least two of Ctrl, Alt, Shift.");
    }

    [Fact]
    public void TryCreate_Esc_Reason()
    {
        HotkeyCombo.TryCreate(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, "Esc", out _, out var r).ShouldBeFalse();
        r.ShouldBe("That key cannot be used.");
    }

    [Fact]
    public void VirtualKeys_AreExpected()
    {
        var m = HotkeyModifiers.Ctrl | HotkeyModifiers.Alt;
        HotkeyCombo.TryCreate(m, "A", out var a, out _).ShouldBeTrue();
        a.VirtualKey.ShouldBe(0x41);
        HotkeyCombo.TryCreate(m, "Z", out var z, out _).ShouldBeTrue();
        z.VirtualKey.ShouldBe(0x5A);
        HotkeyCombo.TryCreate(m, "0", out var d0, out _).ShouldBeTrue();
        d0.VirtualKey.ShouldBe(0x30);
        HotkeyCombo.TryCreate(m, "9", out var d9, out _).ShouldBeTrue();
        d9.VirtualKey.ShouldBe(0x39);
        HotkeyCombo.TryCreate(m, "F1", out var f1, out _).ShouldBeTrue();
        f1.VirtualKey.ShouldBe(0x70);
    }

    [Fact]
    public void RoundTrip_AllAllowedKeys()
    {
        var names = new List<string>();
        for (var c = 'A'; c <= 'Z'; c++) names.Add(c.ToString());
        for (var c = '0'; c <= '9'; c++) names.Add(c.ToString());
        for (var i = 1; i <= 11; i++) names.Add("F" + i);
        foreach (var n in names)
        {
            HotkeyCombo.TryCreate(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, n, out var c1, out _).ShouldBeTrue(n);
            HotkeyCombo.TryParse(c1.Format(), out var c2).ShouldBeTrue(n);
            c2.ShouldBe(c1);
        }
    }
}
