using DesktopPet.Core.Packs;

namespace DesktopPet.Core.Expression;

/// <summary>One entry of a clip plan: play <paramref name="Animation"/> for <paramref name="Seconds"/>.</summary>
public readonly record struct ClipStep(string Animation, double Seconds, bool FitToDuration = false, bool Loop = false);

/// <summary>
/// What to show at an instant: an animation name and frame index plus timing. Never pixels (D-14), so the
/// shown frame is always a whole strip frame and the hit-test shape equals the visible shape.
/// </summary>
public readonly record struct ClipPose(string Animation, int Index, bool Finished, TimeSpan UntilNext);

/// <summary>
/// Pure ordered-step clip timing over <see cref="AnimationPlayer.FrameAt"/>. Every time value is an argument.
/// </summary>
public static class ClipSequencer
{
    public static TimeSpan TotalDuration(IReadOnlyList<ClipStep> steps)
    {
        long total = 0;
        foreach (var s in steps) total += StepTicks(s);
        return TimeSpan.FromTicks(total);
    }

    public static ClipPose At(IReadOnlyList<ClipStep> steps, TimeSpan elapsed, Func<string, (int FrameCount, double Fps)> info)
    {
        long t = Math.Max(0, elapsed.Ticks);
        long start = 0;
        int lastPlayable = -1;

        for (int i = 0; i < steps.Count; i++)
        {
            long len = StepTicks(steps[i]);
            if (len <= 0) continue;
            lastPlayable = i;
            if (t < start + len)
                return Pose(steps[i], t - start, len, info, finishedClip: false);
            start += len;
        }

        if (lastPlayable < 0)
            return new ClipPose(steps.Count > 0 ? steps[^1].Animation : string.Empty, 0, true, TimeSpan.Zero);

        // Past the end: hold the last frame of the last playable step.
        var last = steps[lastPlayable];
        var (count, fps) = info(last.Animation);
        bool bad = count <= 0 || fps <= 0 || double.IsNaN(fps) || double.IsInfinity(fps);
        int idx = bad ? 0 : count - 1;
        return new ClipPose(last.Animation, idx, true, TimeSpan.Zero);
    }

    private static ClipPose Pose(ClipStep step, long localTicks, long stepTicks, Func<string, (int FrameCount, double Fps)> info, bool finishedClip)
    {
        var (count, fps) = info(step.Animation);
        long left = stepTicks - localTicks;
        if (count <= 0 || fps <= 0 || double.IsNaN(fps) || double.IsInfinity(fps))
            return new ClipPose(step.Animation, 0, finishedClip, TimeSpan.FromTicks(left));

        double effFps = step.FitToDuration ? count / step.Seconds : fps;
        var f = AnimationPlayer.FrameAt(TimeSpan.FromTicks(localTicks), count, effFps, step.Loop);
        long until = f.Finished ? left : Math.Min(f.UntilNext.Ticks, left);
        return new ClipPose(step.Animation, f.Index, finishedClip, TimeSpan.FromTicks(Math.Max(1, until)));
    }

    private static long StepTicks(ClipStep s)
        => double.IsNaN(s.Seconds) || double.IsInfinity(s.Seconds) || s.Seconds <= 0 ? 0 : TimeSpan.FromSeconds(s.Seconds).Ticks;
}
