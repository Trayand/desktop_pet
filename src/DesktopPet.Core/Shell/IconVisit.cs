namespace DesktopPet.Core.Shell;

public enum IconVisitPhase { Approaching, Hopping, Sitting, Pushing, Dismounting, Done }

public enum IconVisitEnd { Completed, IconLost, GateDenied, Timeout }

/// <summary>Per-step facts the controller feeds in. Allowed is the gate (hidden, paused, panic, fullscreen).</summary>
public sealed record IconVisitInput(bool Arrived, bool TargetStillValid, bool Allowed);

/// <summary>What the controller should do this step. Anim uses existing animation names only.</summary>
public sealed record IconVisitStep(
    IconVisitPhase Phase,
    string Anim,
    bool FacingLeft,
    PxPoint? GlideTo,
    bool FastFrames,
    bool ReleaseToPhysics,
    IconVisitEnd? Ended);

/// <summary>
/// Passive icon visit (ICON-01): Approach, Hop up, Sit 5-8 s, pretend push, Dismount. Pure: driven only by the
/// now argument, never references a writer, shell reader or the Platform. Every failure ends cleanly (no errors).
/// </summary>
public sealed class IconVisit
{
    public const double HopSeconds = 0.5;
    public const double SitMinSeconds = 5.0;
    public const double SitMaxSeconds = 8.0;
    public const double PushSeconds = 1.5;
    public const double ApproachTimeoutSeconds = 30.0;

    private readonly IconTarget _target;
    private readonly bool _facingLeft;
    private readonly double _sitSeconds;

    private IconVisitPhase _phase = IconVisitPhase.Approaching;
    private IconVisitEnd? _ended;
    private TimeSpan? _phaseStart;

    public IconVisit(IconTarget target, bool petIsLeftOfIcon, Random rng)
    {
        _target = target;
        // The pet walks toward the icon, so it faces right when it starts on the left.
        _facingLeft = !petIsLeftOfIcon;
        _sitSeconds = SitMinSeconds + rng.NextDouble() * (SitMaxSeconds - SitMinSeconds);
    }

    public IconVisitStep Step(TimeSpan now, IconVisitInput input)
    {
        if (_phase == IconVisitPhase.Done)
            return Make(IconVisitPhase.Done, "idle", release: true);

        if (_phase == IconVisitPhase.Dismounting)
        {
            // The dismount already released the pet on the previous step; finish with the recorded outcome.
            _phase = IconVisitPhase.Done;
            _ended ??= IconVisitEnd.Completed;
            return Make(IconVisitPhase.Done, "idle", release: true);
        }

        if (!input.Allowed)
            return End(IconVisitEnd.GateDenied, IconVisitPhase.Done);

        _phaseStart ??= now;

        if (_phase != IconVisitPhase.Approaching && !input.TargetStillValid)
            return End(IconVisitEnd.IconLost, IconVisitPhase.Dismounting);

        double elapsed = (now - _phaseStart.Value).TotalSeconds;

        switch (_phase)
        {
            case IconVisitPhase.Approaching:
                if (input.Arrived)
                {
                    Enter(IconVisitPhase.Hopping, now);
                    return Make(IconVisitPhase.Hopping, "jump", glide: new PxPoint(_target.CentreX, _target.TopY));
                }
                if (elapsed > ApproachTimeoutSeconds)
                    return End(IconVisitEnd.Timeout, IconVisitPhase.Done);
                if (!input.TargetStillValid)
                    return End(IconVisitEnd.IconLost, IconVisitPhase.Done);
                return Make(IconVisitPhase.Approaching, "walk");

            case IconVisitPhase.Hopping:
                if (elapsed >= HopSeconds)
                {
                    Enter(IconVisitPhase.Sitting, now);
                    return Make(IconVisitPhase.Sitting, "sit");
                }
                return Make(IconVisitPhase.Hopping, "jump", glide: new PxPoint(_target.CentreX, _target.TopY));

            case IconVisitPhase.Sitting:
                if (elapsed >= _sitSeconds)
                {
                    Enter(IconVisitPhase.Pushing, now);
                    return Make(IconVisitPhase.Pushing, "walk", fast: true);
                }
                return Make(IconVisitPhase.Sitting, "sit");

            case IconVisitPhase.Pushing:
                if (elapsed >= PushSeconds)
                {
                    _phase = IconVisitPhase.Dismounting;
                    _ended = IconVisitEnd.Completed;
                    return Make(IconVisitPhase.Dismounting, "idle", release: true);
                }
                return Make(IconVisitPhase.Pushing, "walk", fast: true);

            default:
                return Make(IconVisitPhase.Done, "idle", release: true);
        }
    }

    private void Enter(IconVisitPhase phase, TimeSpan now)
    {
        _phase = phase;
        _phaseStart = now;
    }

    private IconVisitStep End(IconVisitEnd why, IconVisitPhase shown)
    {
        _ended = why;
        // Dismounting is shown once, then the machine is Done.
        _phase = shown == IconVisitPhase.Dismounting ? IconVisitPhase.Dismounting : IconVisitPhase.Done;
        return Make(shown, "idle", release: true);
    }

    private IconVisitStep Make(IconVisitPhase phase, string anim, PxPoint? glide = null, bool fast = false, bool release = false) =>
        new(phase, anim, _facingLeft, glide, fast, release, _ended);
}
