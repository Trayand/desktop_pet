namespace DesktopPet.Core.Packs;

public sealed record AnimationFrame(int Index, TimeSpan UntilNext, bool Finished);

public static class AnimationPlayer
{
    // Tick-based math: step = floor(ticks * fps / ticksPerSecond). A double has 53 bits of mantissa, so
    // precision is ample for hours of runtime (1 h = 3.6e10 ticks) and 12 fps never drifts.
    public static AnimationFrame FrameAt(TimeSpan elapsed, int frameCount, double fps, bool loop)
    {
        if (frameCount <= 0 || fps <= 0 || double.IsNaN(fps) || double.IsInfinity(fps))
            return new AnimationFrame(0, TimeSpan.Zero, true);

        long ticks = Math.Max(0, elapsed.Ticks);
        double step = Math.Floor(ticks * fps / TimeSpan.TicksPerSecond);

        if (!loop && step >= frameCount - 1)
            return new AnimationFrame(frameCount - 1, TimeSpan.Zero, true);

        int index = loop ? (int)(step % frameCount) : (int)step;

        double nextBoundary = (step + 1) * TimeSpan.TicksPerSecond / fps;
        long until = Math.Max(1, (long)Math.Ceiling(nextBoundary - ticks));
        return new AnimationFrame(index, TimeSpan.FromTicks(until), false);
    }
}
