using System.Text.Json;
using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class PrankJournalTests
{
    private static readonly PxRect Screen = new(0, 0, 1920, 1080);
    private static readonly string H1 = IconNameHash.Compute("a");
    private static readonly string H2 = IconNameHash.Compute("b");

    private static PrankJournal Sample() => new(
        1, JournalPhase.Applying, "2026-11-06T00:00:00Z", new string('a', 64),
        new[] { new IconJournalEntry(H1, 10, 20, 300, 400, EntryState.Moved), new IconJournalEntry(H2, 50, 60, 70, 80, EntryState.Planned) },
        new[] { new WindowJournalEntry(1234, 55, new PxRect(0, 0, 100, 100), new PxRect(5, 5, 105, 105), EntryState.Moved) });

    private static bool Parse(string json, out PrankJournal? j, out string? reason, long? len = null) =>
        PrankJournalCodec.TryParse(json, len ?? json.Length, Screen, out j, out reason);

    private static string Mutate(Action<Dictionary<string, object?>> edit)
    {
        var json = PrankJournalCodec.Serialize(Sample());
        var d = JsonSerializer.Deserialize<Dictionary<string, object?>>(json)!;
        edit(d);
        return JsonSerializer.Serialize(d);
    }

    private static string WithIcons(IEnumerable<object> icons) => Mutate(d => d["icons"] = icons.ToArray());

    private static object Icon(string hash, int x = 1, int y = 1, string state = "Moved") =>
        new { nameHash = hash, fromX = x, fromY = y, toX = 2, toY = 2, state };

    [Fact]
    public void RoundTrip_ReturnsEqualJournal()
    {
        var src = Sample();
        Parse(PrankJournalCodec.Serialize(src), out var j, out var reason).ShouldBeTrue(reason);
        j!.Phase.ShouldBe(src.Phase);
        j.Layout.ShouldBe(src.Layout);
        j.Icons.ShouldBe(src.Icons);
        j.Windows.ShouldBe(src.Windows);
    }

    [Fact]
    public void Rejects_Oversize()
    {
        Parse(PrankJournalCodec.Serialize(Sample()), out _, out var r, 65537).ShouldBeFalse();
        r.ShouldBe("too-large");
    }

    [Fact]
    public void Rejects_WrongSchema() =>
        Parse(Mutate(d => d["schemaVersion"] = 2), out _, out _).ShouldBeFalse();

    [Fact]
    public void Rejects_UnknownPhase() =>
        Parse(Mutate(d => d["phase"] = "Exploding"), out _, out _).ShouldBeFalse();

    [Fact]
    public void Rejects_NumericPhase() =>
        Parse(Mutate(d => d["phase"] = "1"), out _, out _).ShouldBeFalse();

    [Fact]
    public void Rejects_UnknownEntryState() =>
        Parse(WithIcons(new[] { Icon(H1, state: "Teleported") }), out _, out _).ShouldBeFalse();

    [Fact]
    public void Rejects_301Icons() =>
        Parse(WithIcons(Enumerable.Range(0, 301).Select(_ => Icon(H1))), out _, out var r, 1000).ShouldBeFalse();

    [Fact]
    public void Accepts_300Icons() =>
        Parse(WithIcons(Enumerable.Range(0, 300).Select(_ => Icon(H1))), out _, out _, 1000).ShouldBeTrue();

    [Fact]
    public void Rejects_9Windows() =>
        Parse(Mutate(d => d["windows"] = Enumerable.Range(0, 9).Select(i => new
        {
            hwnd = i, pid = 1,
            original = new { left = 0, top = 0, right = 10, bottom = 10 },
            nudged = new { left = 1, top = 1, right = 11, bottom = 11 },
            state = "Moved",
        }).ToArray()), out _, out _).ShouldBeFalse();

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    public void Rejects_ShortHash(string hash) =>
        Parse(WithIcons(new[] { Icon(hash) }), out _, out _).ShouldBeFalse();

    [Fact]
    public void Rejects_UppercaseHash() =>
        Parse(WithIcons(new[] { Icon(H1.ToUpperInvariant()) }), out _, out _).ShouldBeFalse();

    [Theory]
    [InlineData(3921, 0)]
    [InlineData(-2001, 0)]
    [InlineData(0, 3081)]
    [InlineData(0, -2001)]
    public void Rejects_OutOfRangeCoordinate_NotClamped(int x, int y)
    {
        Parse(WithIcons(new[] { Icon(H1, x, y) }), out var j, out var r).ShouldBeFalse();
        j.ShouldBeNull();
        r.ShouldBe("coordinate");
    }

    [Fact]
    public void Accepts_CoordinateWithinSlack() =>
        Parse(WithIcons(new[] { Icon(H1, -2000, 3080) }), out _, out _).ShouldBeTrue();

    [Fact]
    public void Rejects_WindowRectOutOfRange() =>
        Parse(Mutate(d => d["windows"] = new[]
        {
            new { hwnd = 1, pid = 1,
                  original = new { left = 0, top = 0, right = 99999, bottom = 10 },
                  nudged = new { left = 1, top = 1, right = 11, bottom = 11 }, state = "Moved" },
        }), out _, out _).ShouldBeFalse();

    [Fact]
    public void Rejects_NegativePid() =>
        Parse(Mutate(d => d["windows"] = new[]
        {
            new { hwnd = 1, pid = -4,
                  original = new { left = 0, top = 0, right = 10, bottom = 10 },
                  nudged = new { left = 1, top = 1, right = 11, bottom = 11 }, state = "Moved" },
        }), out _, out _).ShouldBeFalse();

    [Theory]
    [InlineData("{not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    public void Rejects_Malformed(string json) =>
        Parse(json, out _, out _).ShouldBeFalse();

    [Fact]
    public void Rejects_FractionalCoordinate() =>
        Parse("{\"schemaVersion\":1,\"phase\":\"Planned\",\"icons\":[{\"nameHash\":\"" + H1 + "\",\"fromX\":1.5,\"fromY\":1,\"toX\":2,\"toY\":2,\"state\":\"Moved\"}]}",
            out _, out _).ShouldBeFalse();

    [Fact]
    public void Rejects_LongLayout() =>
        Parse(Mutate(d => d["layout"] = new string('x', 65)), out _, out _).ShouldBeFalse();

    [Fact]
    public void IgnoresUnknownProperties() =>
        Parse(Mutate(d => d["futureField"] = "hello"), out var j, out _).ShouldBeTrue();

    [Fact]
    public void Serialized_HasNoNameOrTitleFields()
    {
        var json = PrankJournalCodec.Serialize(Sample());
        var names = new HashSet<string>();
        void Walk(JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.Object)
                foreach (var p in e.EnumerateObject()) { names.Add(p.Name); Walk(p.Value); }
            else if (e.ValueKind == JsonValueKind.Array)
                foreach (var x in e.EnumerateArray()) Walk(x);
        }
        Walk(JsonDocument.Parse(json).RootElement);
        names.ShouldBe(new[]
        {
            "schemaVersion", "phase", "createdUtc", "layout", "icons", "windows",
            "nameHash", "fromX", "fromY", "toX", "toY", "state",
            "hwnd", "pid", "original", "nudged", "left", "top", "right", "bottom",
        }, ignoreOrder: true);
    }

    private static MonitorInfo Mon(int i, int w, int dpi) =>
        new(i, new PxRect(i * w, 0, (i + 1) * w, 1080), new PxRect(i * w, 0, (i + 1) * w, 1040), dpi, i == 0);

    [Fact]
    public void LayoutSignature_StableAcrossOrder_AndSensitiveToChange()
    {
        var a = new[] { Mon(0, 1920, 96), Mon(1, 1920, 120) };
        var b = new[] { a[1], a[0] };
        var vs = new PxRect(0, 0, 3840, 1080);
        LayoutSignature.Compute(a, vs).ShouldBe(LayoutSignature.Compute(b, vs));
        LayoutSignature.Compute(a, vs).Length.ShouldBe(64);
        LayoutSignature.Compute(new[] { Mon(0, 1920, 96), Mon(1, 1920, 144) }, vs).ShouldNotBe(LayoutSignature.Compute(a, vs));
        LayoutSignature.Compute(new[] { Mon(0, 1920, 96), Mon(1, 1280, 120) }, vs).ShouldNotBe(LayoutSignature.Compute(a, vs));
    }
}
