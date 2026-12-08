using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;

namespace DesktopPet.PackTool;

/// <summary>One manifest variant entry.</summary>
public sealed record PreviewVariant(string Action, string Emotion, string Animation, int Weight);

/// <summary>What the pet plays for one action and emotion. Choice null means the clip is skipped.</summary>
public sealed record PreviewCell(
    string Action,
    Emotion Emotion,
    AnimationChoice? Choice,
    string Label,
    IReadOnlyList<PreviewVariant> Candidates);

public sealed record PreviewData(IReadOnlyList<PreviewCell> Cells, IReadOnlyList<PreviewVariant> Variants);

/// <summary>
/// The resolution table behind preview (D-06). Every choice comes from the runtime resolver; this class never walks
/// the fallback chain itself. Labels and candidates are read from the manifest only.
/// </summary>
public static class PreviewModel
{
    private const string Neutral = "neutral";

    public static PreviewData Build(LoadedPack pack)
    {
        var variants = ManifestVariants(pack);
        var cells = new List<PreviewCell>();
        foreach (var action in ActionNames.All.Order(StringComparer.Ordinal))
        {
            var own = variants.Where(v => v.Action == action).ToList();
            foreach (var emotion in Enum.GetValues<Emotion>())
            {
                // A fresh seeded picker per cell: the same pack always gives the same page.
                var choice = AnimationChains.ForAction(pack, action, emotion, new VariantPicker(new Random(0)));

                var name = emotion.ToString().ToLowerInvariant();
                var emotional = name == Neutral ? new List<PreviewVariant>() : own.Where(v => v.Emotion == name).ToList();
                var neutral = own.Where(v => v.Emotion == Neutral).ToList();
                var candidates = emotional.Count > 0 ? emotional : neutral;

                var label = choice is not { } c ? "skipped"
                    : emotional.Count > 0 ? "emotion variant"
                    : neutral.Count > 0 ? "neutral variant"
                    : c.Animation == action && c.Hold == HoldKind.None ? "own strip"
                    : Fallback(c);

                cells.Add(new PreviewCell(action, emotion, choice, label, candidates));
            }
        }
        return new PreviewData(cells, variants);
    }

    // Declared entries only, in action order and then manifest order.
    private static List<PreviewVariant> ManifestVariants(LoadedPack pack)
    {
        var list = new List<PreviewVariant>();
        if (pack.Manifest.Variants is not { } all) return list;
        foreach (var (action, entries) in all.OrderBy(p => p.Key, StringComparer.Ordinal))
            foreach (var v in entries)
                if (v is not null && pack.Manifest.Animations.ContainsKey(v.Animation))
                    list.Add(new PreviewVariant(action, v.Emotion, v.Animation, v.Weight));
        return list;
    }

    private static string Fallback(AnimationChoice choice)
    {
        var label = "fallback: " + choice.Animation;
        if (choice.Hold == HoldKind.FirstFrame) label += " (held first frame)";
        if (choice.Hold == HoldKind.LastFrame) label += " (held last frame)";
        if (choice.FpsMultiplier != 1.0)
            label += FormattableString.Invariant($" (x{choice.FpsMultiplier} fps)");
        return label;
    }
}
