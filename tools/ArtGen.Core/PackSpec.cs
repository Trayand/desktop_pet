// The v2 built-in pack description (09-09, LIFE-02/03, D-11, D-17, D-18): 32 strips, 132 frames, 21 variant entries.
// Nothing here is written to assets/; 09-16 consumes Strips, Variants, ManifestJson and FramesFor.
// B1/D-03: no plain run/sit/sleep/jump/struggle (nor nap/eat/climb/fall/happy/annoyed) is declared, so
// AnimationChains.For keeps resolving them exactly as in Phase 8 (expressive OFF is unchanged). The strips named exactly
// as a new action (grabbed, dangling, thrown, turn, land, land_hard, jump_ant, fidget_*) have no variant entry.
using System.Globalization;
using System.Text;

namespace ArtGen.Core;

public sealed record StripSpec(string Name, int Frames, double Fps, bool Loop);

public sealed record VariantSpec(string Action, string Animation, string Emotion, int Weight);

public static class PackSpec
{
    public static readonly IReadOnlyList<StripSpec> Strips =
    [
        // Phase 8 base strips: names, frame counts and fps are unchanged.
        new("idle", 17, 4, true), new("walk", 6, 8, true), new("held", 1, 1, true),
        new("idle_a", 4, 4, true),
        new("idle_happy", 4, 4, true), new("idle_sad", 4, 4, true), new("idle_sleepy", 4, 4, true), new("idle_excited", 4, 4, true),
        new("idle_grumpy", 4, 4, true), new("idle_scared", 4, 4, true), new("idle_curious", 4, 4, true), new("idle_lonely", 4, 4, true),
        new("walk_a", 6, 8, true),
        new("run_a", 6, 12, true), new("run_b", 6, 12, true),
        new("jump_a", 4, 10, true), new("jump_b", 4, 10, true),
        new("jump_ant", 2, 12, false), new("land", 2, 12, false), new("land_hard", 3, 10, false),
        new("sit_a", 2, 3, true), new("sit_b", 2, 3, true),
        new("sleep_a", 4, 3, true), new("sleep_b", 4, 3, true),
        new("struggle_a", 4, 12, true),
        new("fidget_look", 4, 8, false), new("fidget_yawn", 4, 6, false), new("fidget_stretch", 4, 6, false),
        new("grabbed", 2, 8, false), new("dangling", 3, 6, true), new("thrown", 4, 12, true), new("turn", 2, 12, false),
    ];

    public static readonly IReadOnlyList<VariantSpec> Variants =
    [
        new("idle", "idle", "neutral", 70), new("idle", "idle_a", "neutral", 30),
        new("idle", "idle_happy", "happy", 100), new("idle", "idle_sad", "sad", 100),
        new("idle", "idle_sleepy", "sleepy", 100), new("idle", "idle_excited", "excited", 100),
        new("idle", "idle_grumpy", "grumpy", 100), new("idle", "idle_scared", "scared", 100),
        new("idle", "idle_curious", "curious", 100), new("idle", "idle_lonely", "lonely", 100),
        new("walk", "walk", "neutral", 60), new("walk", "walk_a", "neutral", 40),
        new("run", "run_a", "neutral", 50), new("run", "run_b", "neutral", 50),
        new("jump", "jump_a", "neutral", 50), new("jump", "jump_b", "neutral", 50),
        new("sit", "sit_a", "neutral", 50), new("sit", "sit_b", "neutral", 50),
        new("sleep", "sleep_a", "neutral", 50), new("sleep", "sleep_b", "neutral", 50),
        new("struggle", "struggle_a", "neutral", 100),
    ];

    /// <summary>The 32x32 logical frames of one strip (the generator scales them 2x onto 64x64).</summary>
    public static IReadOnlyList<string[]> FramesFor(string animation)
    {
        switch (animation)
        {
            case "idle":
                var idle = new List<string[]>();
                for (var rep = 0; rep < 4; rep++) for (var k = 0; k < 4; k++) idle.Add(rep % 2 == 0 ? GridArt.Idle0 : GridArt.Idle1);
                idle.Add(GridArt.Blink);
                return idle;
            case "walk": return GridArt.WalkRows;
            case "held": return [GridArt.Held];
        }
        if (animation.StartsWith("idle_", StringComparison.Ordinal) && EmotionArt.Emotions.Contains(animation[5..]))
            return EmotionArt.IdleFrames(animation[5..]);
        return ActionArt.Frames(animation); // throws ArgumentException for names that are not in the spec
    }

    /// <summary>pack.json for the v2 built-in pack: stable key order, invariant numbers, LF endings, no BOM.</summary>
    public static string ManifestJson() => ManifestJson("Calico", Strips);

    /// <summary>Same manifest layout and variants for another strip table (v3).</summary>
    public static string ManifestJson(string name, IReadOnlyList<StripSpec> Strips) => ManifestJson(name, Strips, Variants);

    /// <summary>Same manifest layout for another strip table and variant list (v3).</summary>
    public static string ManifestJson(string name, IReadOnlyList<StripSpec> Strips, IReadOnlyList<VariantSpec> Variants)
    {
        var sb = new StringBuilder();
        sb.Append("{\n  \"schemaVersion\": 2,\n  \"name\": \"").Append(name).Append("\",\n  \"frameWidth\": 64,\n  \"frameHeight\": 64,\n  \"facesLeft\": false,\n");
        sb.Append("  \"animations\": {\n");
        for (var i = 0; i < Strips.Count; i++)
        {
            var s = Strips[i];
            sb.Append("    \"").Append(s.Name).Append("\": { \"file\": \"").Append(s.Name).Append(".png\", \"fps\": ")
              .Append(s.Fps.ToString("0.##", CultureInfo.InvariantCulture)).Append(", \"loop\": ").Append(s.Loop ? "true" : "false")
              .Append(" }").Append(i == Strips.Count - 1 ? "" : ",").Append('\n');
        }
        sb.Append("  },\n  \"variants\": {\n");
        var actions = Variants.Select(v => v.Action).Distinct().ToList();
        for (var a = 0; a < actions.Count; a++)
        {
            sb.Append("    \"").Append(actions[a]).Append("\": [\n");
            var list = Variants.Where(v => v.Action == actions[a]).ToList();
            for (var i = 0; i < list.Count; i++)
                sb.Append("      { \"animation\": \"").Append(list[i].Animation).Append("\", \"emotion\": \"").Append(list[i].Emotion)
                  .Append("\", \"weight\": ").Append(list[i].Weight.ToString(CultureInfo.InvariantCulture)).Append(" }")
                  .Append(i == list.Count - 1 ? "" : ",").Append('\n');
            sb.Append("    ]").Append(a == actions.Count - 1 ? "" : ",").Append('\n');
        }
        sb.Append("  }\n}\n");
        return sb.ToString();
    }
}
