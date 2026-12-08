using System.Reflection;
using System.Text.Json.Nodes;
using DesktopPet.Core.Packs;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class PackSchemaTests
{
    private static JsonObject LoadSchema()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "schema", "pack.schema.json");
        File.Exists(path).ShouldBeTrue();
        return JsonNode.Parse(File.ReadAllText(path))!.AsObject();
    }

    private static string CamelCase(string s) => char.ToLowerInvariant(s[0]) + s[1..];

    private static string[] CtorNames(Type t) =>
        t.GetConstructors().Single(c => c.GetParameters().Length > 0)
            .GetParameters().Select(p => CamelCase(p.Name!)).OrderBy(x => x, StringComparer.Ordinal).ToArray();

    private static string[] Keys(JsonNode? node) =>
        node!.AsObject().Select(kv => kv.Key).OrderBy(x => x, StringComparer.Ordinal).ToArray();

    [Fact]
    public void Root_properties_match_manifest_parameters()
    {
        var schema = LoadSchema();
        Keys(schema["properties"]).ShouldBe(CtorNames(typeof(PackManifest)));
    }

    [Fact]
    public void Animation_definition_properties_match_AnimationDef()
    {
        var def = LoadSchema()["$defs"]!["animation"]!;
        Keys(def["properties"]).ShouldBe(CtorNames(typeof(AnimationDef)));
    }

    [Fact]
    public void Required_arrays_are_as_documented()
    {
        var schema = LoadSchema();
        schema["required"]!.AsArray().Select(n => n!.GetValue<string>()).OrderBy(x => x, StringComparer.Ordinal)
            .ShouldBe(new[] { "animations", "frameHeight", "frameWidth", "schemaVersion" });
        var def = schema["$defs"]!["animation"]!;
        def["required"]!.AsArray().Select(n => n!.GetValue<string>()).OrderBy(x => x, StringComparer.Ordinal)
            .ShouldBe(new[] { "file", "fps" });
        schema["properties"]!["animations"]!["required"]!.AsArray().Select(n => n!.GetValue<string>())
            .ShouldBe(PackLimits.RequiredAnimations, ignoreOrder: true);
        schema["properties"]!["animations"]!["additionalProperties"].ShouldNotBeNull();
    }

    [Fact]
    public void Numeric_limits_match_PackLimits()
    {
        var schema = LoadSchema();
        var props = schema["properties"]!;
        props["frameWidth"]!["maximum"]!.GetValue<int>().ShouldBe(PackLimits.MaxFrameSize);
        props["frameHeight"]!["maximum"]!.GetValue<int>().ShouldBe(PackLimits.MaxFrameSize);
        props["schemaVersion"]!.AsObject().ContainsKey("const").ShouldBeFalse();
        props["schemaVersion"]!["enum"]!.AsArray().Select(n => n!.GetValue<int>())
            .ShouldBe(Enumerable.Range(PackLimits.SupportedSchemaVersion, PackLimits.MaxSupportedSchemaVersion - PackLimits.SupportedSchemaVersion + 1));
        props["animations"]!["maxProperties"]!.GetValue<int>().ShouldBe(PackLimits.MaxAnimations);
        schema["$defs"]!["animation"]!["properties"]!["fps"]!["maximum"]!.GetValue<int>().ShouldBe(PackLimits.MaxFps);

        var weight = schema["$defs"]!["variant"]!["properties"]!["weight"]!;
        weight["minimum"]!.GetValue<int>().ShouldBe(1);
        weight["maximum"]!.GetValue<int>().ShouldBe(PackLimits.MaxVariantWeight);
        props["variants"]!["additionalProperties"]!["maxItems"]!.GetValue<int>().ShouldBe(PackLimits.MaxVariantsPerAction);
    }

    [Fact]
    public void Variant_definition_properties_match_VariantDef()
    {
        var def = LoadSchema()["$defs"]!["variant"]!;
        Keys(def["properties"]).ShouldBe(CtorNames(typeof(VariantDef)));
        def["required"]!.AsArray().Select(n => n!.GetValue<string>()).ShouldBe(new[] { "animation" });
    }

    [Fact]
    public void Known_values_are_advisory_lists_equal_to_the_closed_sets()
    {
        var schema = LoadSchema();
        var variants = schema["properties"]!["variants"]!.AsObject();
        var emotion = schema["$defs"]!["variant"]!["properties"]!["emotion"]!.AsObject();

        variants["x-knownValues"]!.AsArray().Select(n => n!.GetValue<string>())
            .ShouldBe(ActionNames.All, ignoreOrder: true);
        emotion["x-knownValues"]!.AsArray().Select(n => n!.GetValue<string>())
            .ShouldBe(EmotionNames.All, ignoreOrder: true);

        // D-06 / W7: unknown action keys and emotion strings must not be rejected by the schema.
        variants.ContainsKey("propertyNames").ShouldBeFalse();
        variants.ContainsKey("enum").ShouldBeFalse();
        variants["additionalProperties"]!["type"]!.GetValue<string>().ShouldBe("array");
        emotion.ContainsKey("enum").ShouldBeFalse();
        emotion.ContainsKey("const").ShouldBeFalse();
    }

    [Theory]
    [InlineData("assets", "builtin-pack")]
    [InlineData("examples", "example-pack")]
    public void Shipped_pack_json_only_uses_declared_keys(string a, string b)
    {
        var schema = LoadSchema();
        var rootKeys = Keys(schema["properties"]);
        var animKeys = Keys(schema["$defs"]!["animation"]!["properties"]);
        var pack = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, a, b, "pack.json")))!.AsObject();
        foreach (var k in pack.Select(kv => kv.Key)) rootKeys.ShouldContain(k);
        foreach (var (_, anim) in pack["animations"]!.AsObject())
            foreach (var k in anim!.AsObject().Select(kv => kv.Key)) animKeys.ShouldContain(k);
    }
}
