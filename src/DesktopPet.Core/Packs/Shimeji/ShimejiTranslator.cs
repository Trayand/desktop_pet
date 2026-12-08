using System.Globalization;

namespace DesktopPet.Core.Packs.Shimeji;

public sealed record ShimejiTranslateInput(
    ShimejiActions Actions,
    ShimejiBehaviors? Behaviors,
    IReadOnlyList<string> ImageNames,
    string PackName,
    int TickMs,
    bool FacesLeft);

/// <summary>One frame slot: an enumerated source image and its anchor; null when the source gave none.</summary>
public sealed record PlannedFrame(string Image, int? AnchorX, int? AnchorY);

/// <summary>One output strip, written as "&lt;Name&gt;.png".</summary>
public sealed record PlannedStrip(string Name, string SourceAction, IReadOnlyList<PlannedFrame> Frames, double Fps, bool Loop);

public sealed record ShimejiTranslation(
    bool Ok,
    string? Failure,
    IReadOnlyList<PlannedStrip> Strips,
    PackManifest? Manifest,
    ShimejiReport Report);

/// <summary>
/// Turns parsed Shimeji-format data into a planned v2 pack (D-02, D-08, D-10, D-11, D-13) along the closed
/// <see cref="ShimejiMapping"/> table. Only direct poses of an unconditioned animation block are used; types and Java
/// classes are never executed or interpreted. Every source action ends up in the report. Pure; never throws for bad data.
/// </summary>
public static class ShimejiTranslator
{
    private const int MaxPackNameLength = 40;
    private const string CodeDriven = "no direct poses (code-driven action)";
    private const string NeedsCondition = "needs a condition (conditions are never run)";
    private const string Neutral = "neutral";

    private sealed record UsablePose(string Image, int? AnchorX, int? AnchorY, int Ticks);

    /// <summary>What one source action gives: its usable poses and the defaults they needed.</summary>
    private sealed record Source(List<UsablePose> Poses, int DefaultDurations, int MissingAnchors);

    /// <summary>One look of a target: the source that fills it.</summary>
    private sealed record Candidate(ShimejiTarget Target, ShimejiSourceMapping Mapping, int Action, Source Source);

    public static ShimejiTranslation Translate(ShimejiTranslateInput input)
    {
        var report = new ShimejiReport();
        var actions = input.Actions.Actions;
        var candidates = new List<Candidate>();
        var examined = new Dictionary<int, Source?>();
        var failures = new List<string>();

        if (input.TickMs is < ShimejiConstants.MinTickMs or > ShimejiConstants.MaxTickMs)
        {
            failures.Add($"tick length must be between {ShimejiConstants.MinTickMs} and {ShimejiConstants.MaxTickMs} ms");
        }
        else
        {
            var images = new ShimejiImageIndex(input.ImageNames);
            foreach (var target in ShimejiMapping.Targets)
            {
                var found = Choose(target, actions, images, report, examined);
                candidates.AddRange(found);
                if (found.Count == 0 && PackLimits.RequiredAnimations.Contains(target.Name))
                    failures.Add($"missing required animation \"{target.Name}\": no usable poses in a source action named " +
                                 string.Join(" or ", target.Sources.Select(s => s.Name)));
            }
        }

        var ok = failures.Count == 0;
        var planned = candidates.Select(c => Plan(c, input.TickMs)).ToList();
        var admitted = Admit(planned, candidates.Select((c, i) => i > 0 && candidates[i - 1].Target == c.Target).ToList());
        var strips = new List<PlannedStrip>();
        var used = new List<Candidate>();
        var looks = new Dictionary<string, int>(StringComparer.Ordinal);
        var described = new HashSet<int>();
        for (var i = 0; i < candidates.Count; i++)
        {
            var candidate = candidates[i];
            var action = actions[candidate.Action];
            var target = candidate.Target.Name;
            var plan = planned[i];
            if (ok && !admitted[i])
            {
                report.Add(ReportKind.Dropped, action.Name,
                    $"not imported as a look of {target}: frame budget ({plan.PoseIndexPerSlot.Count} frames do not fit; " +
                    $"a pack holds at most {PackLimits.MaxV2Frames})");
                continue;
            }
            if (described.Add(candidate.Action)) AddActionLosses(action, candidate.Source, report);
            AddTimingLosses(action.Name, plan, report);
            if (!ok)
            {
                report.Add(ReportKind.Dropped, action.Name, "not imported because the import failed");
                continue;
            }
            looks[target] = looks.GetValueOrDefault(target) + 1;
            var strip = Strip(looks[target] == 1 ? target : $"{target}_{looks[target]}", candidate, action.Name, plan);
            strips.Add(strip);
            used.Add(candidate);
            if (candidate.Mapping.Approximated)
                report.Add(ReportKind.Approximated, action.Name, $"approximated as {target}");
            report.Add(ReportKind.Imported, action.Name, string.Create(CultureInfo.InvariantCulture,
                $"imported as {strip.Name} ({strip.Frames.Count} frames at {strip.Fps:0.###} fps)"));
        }

        for (var i = 0; i < actions.Count; i++)
        {
            if (examined.ContainsKey(i)) continue;
            report.Add(ReportKind.Dropped, actions[i].Name, UnusedReason(actions[i]));
        }
        AddSourceLosses(input, report);
        var (variants, weighted) = Variants(used, strips, actions, input.Behaviors);
        AddBehaviorLines(input.Behaviors, weighted, report);

        if (!ok) return new(false, string.Join("; ", failures), Array.Empty<PlannedStrip>(), null, report);

        return new(true, null, strips, Manifest(input, strips, variants), report);
    }

    private static FramePlan Plan(Candidate candidate, int tickMs)
        // Rest-class planning follows the target, so extra looks of a resting target are capped too.
        => ShimejiFramePlanner.Plan(
            candidate.Source.Poses.Select(p => p.Ticks).ToList(), tickMs, ActionNames.IsRestClass(candidate.Target.Name));

    /// <summary>
    /// Hands out the frame budget (D-11): the first look of every target in mapping order, then the extra looks in the
    /// same order. A strip is admitted only with all its slots; repeated slots count and nothing is shared.
    /// </summary>
    private static bool[] Admit(IReadOnlyList<FramePlan> plans, IReadOnlyList<bool> isExtra)
    {
        var admitted = new bool[plans.Count];
        var frames = 0;
        foreach (var i in Enumerable.Range(0, plans.Count).OrderBy(i => isExtra[i]))
        {
            if (frames + plans[i].PoseIndexPerSlot.Count > PackLimits.MaxV2Frames) continue;
            frames += plans[i].PoseIndexPerSlot.Count;
            admitted[i] = true;
        }
        return admitted;
    }

    /// <summary>
    /// Neutral variants for every target with two or more strips (D-13). The weight of a look is the frequency of the
    /// behaviour named like its source action. Also returns the behaviours whose frequency was used.
    /// </summary>
    private static (Dictionary<string, List<VariantDef>>? Variants, HashSet<int> Weighted) Variants(
        IReadOnlyList<Candidate> used, IReadOnlyList<PlannedStrip> strips, IReadOnlyList<ShimejiAction> actions,
        ShimejiBehaviors? behaviors)
    {
        var byName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var list = behaviors?.Behaviors ?? Array.Empty<ShimejiBehavior>();
        for (var i = 0; i < list.Count; i++)
            byName.TryAdd(list[i].Name, i);

        var variants = new Dictionary<string, List<VariantDef>>(StringComparer.Ordinal);
        var weighted = new HashSet<int>();
        foreach (var group in Enumerable.Range(0, used.Count).GroupBy(i => used[i].Target.Name).Where(g => g.Count() > 1))
        {
            var frequencies = new List<long>();
            foreach (var i in group)
            {
                int? frequency = null;
                if (byName.TryGetValue(actions[used[i].Action].Name, out var behavior) && list[behavior].Frequency is { } found)
                {
                    frequency = found;
                    weighted.Add(behavior);
                }
                frequencies.Add(Math.Max(1, frequency ?? 1));
            }
            var largest = frequencies.Max();
            variants[group.Key] = group
                .Select((strip, n) => new VariantDef(strips[strip].Name, Neutral, Weight(frequencies[n], largest)))
                .ToList();
        }
        return (variants.Count == 0 ? null : variants, weighted);
    }

    /// <summary>Scaled down only when the largest frequency of the group is over the limit; half rounds up.</summary>
    private static int Weight(long frequency, long largest)
    {
        const int max = PackLimits.MaxVariantWeight;
        if (largest > max) frequency = (2 * frequency * max + largest) / (2 * largest);
        return (int)Math.Clamp(frequency, 1, max);
    }

    /// <summary>Exactly one line per behaviour. Conditions and next-behaviour lists are only counted (D-10).</summary>
    private static void AddBehaviorLines(ShimejiBehaviors? behaviors, HashSet<int> weighted, ShimejiReport report)
    {
        var list = behaviors?.Behaviors ?? Array.Empty<ShimejiBehavior>();
        for (var i = 0; i < list.Count; i++)
        {
            var used = weighted.Contains(i);
            var reason = used
                ? "behaviour: frequency used as the weight of this look"
                : "behaviour not imported; behaviour order comes from Desktop Pet";
            if (list[i].HasCondition) reason += "; condition removed (never run)";
            if (list[i].NextCount > 0) reason += $"; {list[i].NextCount} next-behaviour reference(s) removed";
            report.Add(used ? ReportKind.Approximated : ReportKind.Dropped, list[i].Name, reason);
        }
    }

    /// <summary>
    /// The looks of one target, in source order. An action is examined once, so a source that serves two targets is
    /// reported unusable only once.
    /// </summary>
    private static List<Candidate> Choose(
        ShimejiTarget target, IReadOnlyList<ShimejiAction> actions, ShimejiImageIndex images, ShimejiReport report,
        Dictionary<int, Source?> examined)
    {
        var found = new List<Candidate>();
        foreach (var mapping in target.Sources)
        {
            for (var i = 0; i < actions.Count; i++)
            {
                if (!Named(actions[i], mapping.Name)) continue;
                if (!examined.TryGetValue(i, out var source))
                    examined[i] = source = Examine(actions[i], images, report);
                if (source is null) continue;
                found.Add(new Candidate(target, mapping, i, source));
                break;
            }
            if (found.Count > 0 && !target.Looks) break;
        }
        return found;
    }

    private static bool Named(ShimejiAction action, string name)
        => action.Name.Equals(name, StringComparison.OrdinalIgnoreCase);

    private static bool IsEmbedded(ShimejiAction action)
        => action.Type.Equals("Embedded", StringComparison.OrdinalIgnoreCase);

    /// <summary>The only block poses are taken from: the first one without a condition (D-10).</summary>
    private static ShimejiAnimation? UsableBlock(ShimejiAction action)
        => action.Animations.FirstOrDefault(a => !a.HasCondition);

    /// <summary>Why the action has no poses to take, or null when it has some.</summary>
    private static string? BlockProblem(ShimejiAction action)
    {
        var block = UsableBlock(action);
        if (block is { Poses.Count: > 0 }) return null;
        if (block is null && action.Animations.Any(a => a.Poses.Count > 0))
            return $"{NeedsCondition}; only conditioned animation blocks ({action.Animations.Count})";
        return IsEmbedded(action) ? CodeDriven : "no animation poses of its own";
    }

    /// <summary>The usable poses of an action, or null with the reason in the report.</summary>
    private static Source? Examine(ShimejiAction action, ShimejiImageIndex images, ShimejiReport report)
    {
        if (BlockProblem(action) is { } blockProblem)
        {
            report.Add(ReportKind.Dropped, action.Name, blockProblem);
            return null;
        }

        var usable = new List<UsablePose>();
        var defaultDurations = 0;
        var missingAnchors = 0;
        var number = 0;
        foreach (var pose in UsableBlock(action)!.Poses)
        {
            number++;
            if (pose.Image is null)
            {
                report.Add(ReportKind.Dropped, action.Name, $"pose {number} dropped: it has no image");
                continue;
            }
            if (!images.TryResolve(pose.Image, out var image, out var problem))
            {
                report.Add(ReportKind.Dropped, action.Name, $"pose {number} dropped: {problem}");
                continue;
            }
            var ticks = pose.DurationTicks is > 0 ? Math.Min(pose.DurationTicks.Value, ShimejiConstants.MaxDurationTicks) : 0;
            if (ticks == 0)
            {
                ticks = ShimejiConstants.DefaultDurationTicks;
                defaultDurations++;
            }
            if (pose.AnchorX is null || pose.AnchorY is null) missingAnchors++;
            usable.Add(new UsablePose(image, pose.AnchorX, pose.AnchorY, ticks));
        }

        if (usable.Count > 0) return new Source(usable, defaultDurations, missingAnchors);
        report.Add(ReportKind.Dropped, action.Name, "no usable poses");
        return null;
    }

    /// <summary>What a used action loses besides single poses.</summary>
    private static void AddActionLosses(ShimejiAction action, Source source, ShimejiReport report)
    {
        if (source.DefaultDurations > 0)
            report.Add(ReportKind.Approximated, action.Name,
                $"{source.DefaultDurations} pose(s) had no duration; the default of {ShimejiConstants.DefaultDurationTicks} ticks was used");
        if (source.MissingAnchors > 0)
            report.Add(ReportKind.Approximated, action.Name,
                $"{source.MissingAnchors} pose(s) had no anchor; the default anchor is used");
        var conditioned = action.Animations.Count(a => a.HasCondition);
        if (conditioned > 0)
            report.Add(ReportKind.Dropped, action.Name, $"{conditioned} conditioned animation block(s) not used; conditions are never run");
        var further = action.Animations.Count - conditioned - 1;
        if (further > 0)
            report.Add(ReportKind.Dropped, action.Name, $"{further} further animation block(s) not used; only the first is imported");
        if (action.HasCondition)
            report.Add(ReportKind.Approximated, action.Name, "condition on the action ignored, frames used");
        if (IsEmbedded(action) || action.HasJavaClass)
            report.Add(ReportKind.Approximated, action.Name, "Java code ignored, frames used");
    }

    private static void AddTimingLosses(string sourceName, FramePlan plan, ShimejiReport report)
    {
        if (plan.TimingApproximated)
            report.Add(ReportKind.Approximated, sourceName, "timing resampled to fit one frame rate");
        if (plan.DroppedPoses > 0)
            report.Add(ReportKind.Dropped, sourceName,
                $"{plan.DroppedPoses} pose(s) did not fit in {PackLimits.MaxFramesPerAnimation} frame slots");
    }

    private static PlannedStrip Strip(string name, Candidate candidate, string sourceName, FramePlan plan)
    {
        var poses = candidate.Source.Poses;
        var frames = plan.PoseIndexPerSlot
            .Select(i => new PlannedFrame(poses[i].Image, poses[i].AnchorX, poses[i].AnchorY))
            .ToList();
        return new PlannedStrip(name, sourceName, frames, plan.Fps, candidate.Target.Loop);
    }

    /// <summary>Why an action that no target examined is not imported.</summary>
    private static string UnusedReason(ShimejiAction action)
    {
        if (ShimejiMapping.Dropped.TryGetValue(action.Name, out var reason)) return reason;
        if (!ShimejiMapping.IsSource(action.Name)) return ShimejiMapping.NoMatch;
        return BlockProblem(action) ?? "not used; another source was used";
    }

    private static void AddSourceLosses(ShimejiTranslateInput input, ShimejiReport report)
    {
        var expressions = (long)input.Actions.ExpressionCount + (input.Behaviors?.ExpressionCount ?? 0);
        if (expressions > 0)
            report.Add(ReportKind.Dropped, "expressions", $"{expressions} expression(s) found; none was run or imported");
        if (input.Actions.DuplicateNames > 0)
            report.Add(ReportKind.Dropped, "duplicate actions",
                $"{input.Actions.DuplicateNames} duplicate action name(s) ignored; the first definition is used");
    }

    private static PackManifest Manifest(
        ShimejiTranslateInput input, List<PlannedStrip> strips, Dictionary<string, List<VariantDef>>? variants)
        => new(
            PackLimits.MaxSupportedSchemaVersion,
            ShimejiConstants.OutputFrameSize,
            ShimejiConstants.OutputFrameSize,
            strips.ToDictionary(s => s.Name, s => new AnimationDef(s.Name + ".png", s.Fps, s.Loop), StringComparer.Ordinal),
            input.FacesLeft,
            PackName(input.PackName),
            variants);

    /// <summary>The cleaned name cut to 40 characters without splitting a surrogate pair; null when empty.</summary>
    private static string? PackName(string name)
    {
        var clean = ShimejiText.Display(name);
        if (clean.Length > MaxPackNameLength)
            clean = clean[..(char.IsHighSurrogate(clean[MaxPackNameLength - 1]) ? MaxPackNameLength - 1 : MaxPackNameLength)];
        return clean.Length == 0 ? null : clean;
    }
}
