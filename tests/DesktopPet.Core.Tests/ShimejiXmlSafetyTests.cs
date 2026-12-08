using System.Text;
using DesktopPet.Core.Packs.Shimeji;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Hostile Shimeji XML is refused before any translation exists (D-07, D-09). All fixtures are synthetic.</summary>
public class ShimejiXmlSafetyTests
{
    private const string OneAction = "<Mascot><ActionList><Action Name=\"Stand\" Type=\"Stay\"/></ActionList></Mascot>";

    private static byte[] Utf8(string s) => Encoding.UTF8.GetBytes(s);

    private static void Refused(byte[] bytes, string expected)
    {
        var read = ShimejiReader.ReadActions(bytes);
        read.Value.ShouldBeNull();
        read.Error.ShouldNotBeNull().ShouldContain(expected);
        var behaviors = ShimejiReader.ReadBehaviors(bytes);
        behaviors.Value.ShouldBeNull();
        behaviors.Error.ShouldNotBeNull().ShouldContain(expected);
    }

    [Theory]
    [InlineData("<!DOCTYPE Mascot><Mascot><Action Name=\"Stand\"/></Mascot>")]
    [InlineData("<!DOCTYPE Mascot [<!ENTITY a \"secretmarker\"><!ENTITY b \"&a;&a;&a;&a;\">]><Mascot><Action Name=\"&b;\"/></Mascot>")]
    [InlineData("<!DOCTYPE Mascot [<!ENTITY x SYSTEM \"file:///c:/windows/win.ini\">]><Mascot><Action Name=\"Stand\">&x;</Action></Mascot>")]
    [InlineData("<!DOCTYPE Mascot SYSTEM \"http://example.invalid/secretmarker.dtd\"><Mascot><Action Name=\"Stand\"/></Mascot>")]
    public void Doctype_and_entities_are_refused(string xml)
    {
        Refused(Utf8(xml), "DOCTYPE");
        ShimejiReader.ReadActions(Utf8(xml)).Error!.ShouldNotContain("secretmarker");
    }

    [Fact]
    public void Undeclared_entity_and_malformed_xml_are_refused_without_echoing_source()
    {
        foreach (var xml in new[] { "<Mascot><Action Name=\"&secretmarker;\"/></Mascot>", "<Mascot><secretmarker></Mascot>", "" })
        {
            var read = ShimejiReader.ReadActions(Utf8(xml));
            read.Value.ShouldBeNull();
            read.Error.ShouldNotBeNull().ShouldNotContain("secretmarker");
        }
    }

    private static byte[] Padded(int length)
    {
        const string head = "<Mascot><Action Name=\"Stand\"/>";
        const string tail = "</Mascot>";
        return Utf8(head + new string(' ', length - head.Length - tail.Length) + tail);
    }

    [Fact]
    public void Byte_limit_is_inclusive()
    {
        var atLimit = Padded(ShimejiConstants.MaxXmlBytes);
        atLimit.Length.ShouldBe(262144);
        ShimejiReader.ReadActions(atLimit).Error.ShouldBeNull();
        Refused(Padded(ShimejiConstants.MaxXmlBytes + 1), "262144");
    }

    private static byte[] Nested(int depth)
    {
        // root is depth 1, the Action is depth 2, the remaining elements nest below it
        var inner = depth - 2;
        return Utf8("<Mascot><Action Name=\"Stand\">" + string.Concat(Enumerable.Repeat("<n>", inner))
            + string.Concat(Enumerable.Repeat("</n>", inner)) + "</Action></Mascot>");
    }

    [Fact]
    public void Depth_limit_is_inclusive()
    {
        ShimejiReader.ReadActions(Nested(32)).Error.ShouldBeNull();
        Refused(Nested(33), "32");
    }

    [Fact]
    public void Very_deep_document_is_refused()
        => Refused(Utf8(string.Concat(Enumerable.Repeat("<n>", 20000)) + string.Concat(Enumerable.Repeat("</n>", 20000))), "32");

    private static byte[] Wide(int elements)
        => Utf8("<Mascot><Action Name=\"Stand\"/>" + string.Concat(Enumerable.Repeat("<n/>", elements - 2)) + "</Mascot>");

    [Fact]
    public void Element_limit_is_inclusive()
    {
        ShimejiReader.ReadActions(Wide(20000)).Error.ShouldBeNull();
        Refused(Wide(20001), "20000");
    }

    [Fact]
    public void Utf8_with_and_without_bom_and_utf16_with_bom_are_accepted()
    {
        var inputs = new[]
        {
            Utf8(OneAction),
            Utf8("<?xml version=\"1.0\" encoding=\"UTF-8\"?>" + OneAction),
            Utf8("<?xml version='1.0' encoding='us-ascii'?>" + OneAction),
            Utf8("<?xml version=\"1.0\"?>" + OneAction),
            Encoding.UTF8.GetPreamble().Concat(Utf8(OneAction)).ToArray(),
            Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("<?xml version=\"1.0\" encoding=\"UTF-16\"?>" + OneAction)).ToArray(),
            Encoding.BigEndianUnicode.GetPreamble().Concat(Encoding.BigEndianUnicode.GetBytes(OneAction)).ToArray(),
        };
        foreach (var bytes in inputs)
        {
            var read = ShimejiReader.ReadActions(bytes);
            read.Error.ShouldBeNull();
            read.Value!.Actions.ShouldHaveSingleItem().Name.ShouldBe("Stand");
        }
    }

    [Fact]
    public void Unknown_encodings_are_refused()
    {
        Refused(Utf8("<?xml version=\"1.0\" encoding=\"Shift_JIS\"?>" + OneAction), "unsupported or unknown encoding");
        Refused(Utf8("<?xml version=\"1.0\" encoding = 'windows-1252' ?>" + OneAction), "unsupported or unknown encoding");
        var invalid = Utf8("<Mascot><Action Name=\"Stand").Concat(new byte[] { 0x82, 0xA0 }).Concat(Utf8("\"/></Mascot>")).ToArray();
        Refused(invalid, "unsupported or unknown encoding");
        Refused(Encoding.Unicode.GetBytes(OneAction), "unsupported or unknown encoding"); // UTF-16 without BOM
    }

    [Fact]
    public void Invalid_utf16_after_a_bom_is_refused()
    {
        var lone = new byte[] { 0xFF, 0xFE, (byte)'<', 0, (byte)'a', 0, 0x00, 0xD8, (byte)'/', 0, (byte)'>', 0 };
        ShimejiReader.ReadActions(lone).Value.ShouldBeNull();
    }
}
