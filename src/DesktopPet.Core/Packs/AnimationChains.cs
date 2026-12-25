using DesktopPet.Core.Expression;

namespace DesktopPet.Core.Packs;

public enum HoldKind { None, FirstFrame, LastFrame }

/// <summary>Animation to draw, fps scale to apply to the manifest fps, and whether to hold a single frame (no timer).</summary>
public readonly record struct AnimationChoice(string Animation, double FpsMultiplier, HoldKind Hold);

/// <summary>Pack-first fallback resolution for logical animations (D-07, PR-24). Always returns a name declared by the pack.</summary>
public static class AnimationChains
{
    public const double RunFpsMultiplier = 1.6;

    /// <summary>The 11 action names introduced in Phase 9; only these use the neutral base-name rule (D-25 reachability).</summary>
    private static readonly HashSet<string> NewActionNames = new(StringComparer.Ordinal)
    {
        "jump_ant", "land", "land_hard", "turn", "grabbed", "dangling", "thrown",
        "fidget_look", "fidget_yawn", "fidget_stretch", "fidget_tail",
    };

    /// <summary>
    /// v2 entry point (LIFE-02, LIFE-05). Order: emotion variants, neutral variants, base-name strip (11 new names only),
    /// v1 <see cref="For"/> (14 Phase 8 names), closed-set fallbacks, null (deliberate no-op). Null means skip the clip.
    /// Picks once per call; the caller stores the result. <see cref="For"/> is intentionally unchanged.
    /// </summary>
    public static AnimationChoice? ForAction(LoadedPack pack, string action, Emotion emotion, VariantPicker picker, IReadOnlySet<string>? broken = null)
    {
        // D-23: only the closed set is resolved here.
        if (!ActionNames.IsAction(action)) return null;

        var anims = pack.Manifest.Animations;
        bool Has(string n) => anims.ContainsKey(n);

        // Variants (D-06: absent or empty behaves as v1). Unknown emotion strings never match and are skipped.
        if (pack.Manifest.Variants is { } all && all.TryGetValue(action, out var variants) && variants is { Count: > 0 })
        {
            var emo = emotion.ToString().ToLowerInvariant();
            if (emo != "neutral")
            {
                var chosen = picker.Pick(Declared(variants, emo, anims), action, broken);
                if (chosen is not null) return new AnimationChoice(chosen, 1.0, HoldKind.None);
            }
            var neutral = picker.Pick(Declared(variants, "neutral", anims), action, broken);
            if (neutral is not null) return new AnimationChoice(neutral, 1.0, HoldKind.None);
        }

        if (!NewActionNames.Contains(action))
        {
            // 14 Phase 8 names: the unchanged v1 chain (D-25: also the base fallback for a broken variant).
            return For(pack, action);
        }

        // Neutral base variant rule, new names only: a strip named exactly like the action (D-25 reachability).
        if (Has(action) && (broken is null || !broken.Contains(action)))
            return new AnimationChoice(action, 1.0, HoldKind.None);

        // Closed-set fallbacks for names with no v1 entry (D-23, D-25).
        switch (action)
        {
            case "jump_ant":
                return Has("jump") ? new AnimationChoice("jump", 1.0, HoldKind.FirstFrame) : null;
            case "land":
                return For(pack, "idle");
            case "land_hard":
                return ForAction(pack, "land", emotion, picker, broken);
            case "thrown":
                return For(pack, "fall"); // fall -> held (FirstFrame) -> idle (FirstFrame)
            case "grabbed":
            case "dangling":
                return Has("held") ? new AnimationChoice("held", 1.0, HoldKind.FirstFrame) : new AnimationChoice("idle", 1.0, HoldKind.FirstFrame);
            default:
                return null; // turn, fidget_*: deliberate no-op without art
        }
    }

    private static List<VariantDef> Declared(List<VariantDef> variants, string emotion, Dictionary<string, AnimationDef> anims)
    {
        var list = new List<VariantDef>();
        foreach (var v in variants)
            if (v is not null && string.Equals(v.Emotion, emotion, StringComparison.Ordinal) && anims.ContainsKey(v.Animation))
                list.Add(v);
        return list;
    }

    public static AnimationChoice For(LoadedPack pack, string logical)
    {
        var anims = pack.Manifest.Animations;
        bool Has(string n) => anims.ContainsKey(n);

        switch (logical)
        {
            case "idle":
            case "walk":
            case "held":
                return Has(logical) ? new(logical, 1.0, HoldKind.None) : new("idle", 1.0, HoldKind.None);
            case "run":
                if (Has("run")) return new("run", 1.0, HoldKind.None);
                return Has("walk") ? new("walk", RunFpsMultiplier, HoldKind.None) : new("idle", 1.0, HoldKind.None);
            case "sit":
                return Has("sit") ? new("sit", 1.0, HoldKind.None) : new("idle", 1.0, HoldKind.None);
            case "sleep":
            case "jump":
            case "climb":
                // Frame 0 of idle is eyes-open; the last idle frame is the blink, so never LastFrame here (PR-24).
                return Has(logical) ? new(logical, 1.0, HoldKind.None) : new("idle", 1.0, HoldKind.FirstFrame);
            case "cling":
                // A still hold on the wall: the climb strip frozen on its first frame (idle frame 0 without climb art).
                return Has("climb") ? new("climb", 1.0, HoldKind.FirstFrame) : new("idle", 1.0, HoldKind.FirstFrame);
            case "climb_top":
                // ADR 0029: stepping from a window side onto its top; no own art yet, so the climb strip, then idle.
                return Has("climb_top") ? new("climb_top", 1.0, HoldKind.None) : For(pack, "climb");
            case "fly":
                // ADR 0023: only the winged built-ins ship fly and glide; the rest is a safety net.
                return Has("fly") ? new("fly", 1.0, HoldKind.None) : For(pack, "jump");
            case "glide":
                if (Has("glide")) return new("glide", 1.0, HoldKind.None);
                return Has("fly") ? new("fly", 1.0, HoldKind.FirstFrame) : For(pack, "fall");
            case "fall":
            case "struggle":
                if (Has(logical)) return new(logical, 1.0, HoldKind.None);
                return Has("held") ? new("held", 1.0, HoldKind.FirstFrame) : new("idle", 1.0, HoldKind.FirstFrame);
            case "happy":
                return Has("happy") ? new("happy", 1.0, HoldKind.None) : new("idle", 1.0, HoldKind.None);
            case "annoyed":
                if (Has("annoyed")) return new("annoyed", 1.0, HoldKind.None);
                if (Has("struggle")) return new("struggle", 1.0, HoldKind.None);
                return Has("held") ? new("held", 1.0, HoldKind.FirstFrame) : new("idle", 1.0, HoldKind.FirstFrame);
            case "nap":
                if (Has("nap")) return new("nap", 1.0, HoldKind.None);
                return Has("sleep") ? new("sleep", 1.0, HoldKind.None) : new("idle", 1.0, HoldKind.FirstFrame);
            case "eat":
                if (Has("eat")) return new("eat", 1.0, HoldKind.None);
                return Has("sit") ? new("sit", 1.0, HoldKind.None) : new("idle", 1.0, HoldKind.None);
            default:
                return new("idle", 1.0, HoldKind.None);
        }
    }
}
