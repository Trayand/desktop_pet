using DesktopPet.Core.Packs.Shimeji;
using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Cleaning of untrusted source text, folder slugs and image references (D-09).</summary>
public class ShimejiTextTests
{
    [Fact]
    public void Display_replaces_control_format_and_unpaired_surrogate_characters()
    {
        ShimejiText.Display("a\0b\r\n\tc\u007f\u0085d").ShouldBe("a?b???c??d");
        ShimejiText.Display("x\u202Egnp.exe\u2066\u200B\uFEFF").ShouldBe("x?gnp.exe???");
        ShimejiText.Display("a\u2028b\u2029").ShouldBe("a?b?");
        ShimejiText.Display("a" + '\uD800' + "b" + '\uDC00').ShouldBe("a?b?");
        ShimejiText.Display("t" + char.ConvertFromUtf32(0xE0001) + "u").ShouldBe("t?u");
        ShimejiText.Display("ok \u00e9 " + char.ConvertFromUtf32(0x1F600)).ShouldBe("ok \u00e9 " + char.ConvertFromUtf32(0x1F600));
        ShimejiText.Display(null).ShouldBe("");
    }

    [Fact]
    public void Display_truncates_to_80_characters()
    {
        ShimejiText.Display(new string('a', 80)).ShouldBe(new string('a', 80));
        ShimejiText.Display(new string('a', 81)).ShouldBe(new string('a', 80) + "...");
        // a surrogate pair is never cut in half
        ShimejiText.Display(new string('a', 79) + char.ConvertFromUtf32(0x1F600)).ShouldBe(new string('a', 79) + "...");
    }

    [Theory]
    [InlineData("Shime Taro", "shime-taro")]
    [InlineData("  My_Pack (v2)!  ", "my_pack-v2")]
    [InlineData("..\\..\\evil/name", "evil-name")]
    [InlineData("", "imported-pack")]
    [InlineData(null, "imported-pack")]
    [InlineData("!!! ???", "imported-pack")]
    [InlineData("___---", "imported-pack")]
    [InlineData("CON", "skin-con")]
    [InlineData("nul", "skin-nul")]
    [InlineData("com1", "skin-com1")]
    [InlineData("lpt9", "skin-lpt9")]
    [InlineData("Aux ", "skin-aux")]
    [InlineData("PRN.", "skin-prn")]
    [InlineData("console", "console")]
    public void Slug_is_valid(string? input, string expected)
    {
        var slug = ShimejiText.Slug(input);
        slug.ShouldBe(expected);
        SkinNames.IsValid(slug).ShouldBeTrue();
        ShimejiText.IsAllowedSlug(slug).ShouldBeTrue();
    }

    [Fact]
    public void Slug_is_at_most_32_characters_without_a_trailing_separator()
    {
        ShimejiText.Slug(new string('A', 100)).ShouldBe(new string('a', 32));
        ShimejiText.Slug(new string('a', 31) + " b").ShouldBe(new string('a', 31));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Shime")]
    [InlineData("a b")]
    [InlineData("con")]
    [InlineData("com7")]
    [InlineData("lpt0")]
    [InlineData("abc\n")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456")]
    public void Disallowed_slugs(string? slug) => ShimejiText.IsAllowedSlug(slug).ShouldBeFalse();

    private static readonly ShimejiImageIndex Index = new(new[] { "shime1.png", "Sub\\Shime2.PNG", "a.jpg" });

    [Theory]
    [InlineData("/shime1.png", "shime1.png")]
    [InlineData("shime1.PNG", "shime1.png")]
    [InlineData("SHIME1.png", "shime1.png")]
    [InlineData("sub/shime2.png", "Sub/Shime2.PNG")]
    [InlineData("/sub\\shime2.png", "Sub/Shime2.PNG")]
    public void Image_references_resolve_to_the_enumerated_name(string reference, string expected)
    {
        Index.TryResolve(reference, out var name, out var problem).ShouldBeTrue();
        name.ShouldBe(expected);
        problem.ShouldBe("");
    }

    [Theory]
    [InlineData("..\\x.png", "'..'")]
    [InlineData("sub/../shime1.png", "'..'")]
    [InlineData("/../shime1.png", "'..'")]
    [InlineData("C:\\x.png", "':'")]
    [InlineData("shime1.png:stream", "':'")]
    [InlineData("//server/x.png", "relative")]
    [InlineData("///shime1.png", "UNC")]
    [InlineData("\\\\server\\x.png", "UNC")]
    [InlineData("\\shime1.png", "relative")]
    [InlineData("a.jpg", ".png")]
    [InlineData("", ".png")]
    [InlineData("shime1\n.png", "control character")]
    [InlineData("missing.png", "no matching image")]
    [InlineData("./shime1.png", "no matching image")]
    public void Image_references_are_refused_with_a_reason(string reference, string reason)
    {
        Index.TryResolve(reference, out var name, out var problem).ShouldBeFalse();
        name.ShouldBe("");
        problem.ShouldContain(reason);
    }

    [Fact]
    public void Overlong_reference_is_refused()
    {
        Index.TryResolve(new string('a', 300) + ".png", out _, out var problem).ShouldBeFalse();
        problem.ShouldContain("260");
    }
}
