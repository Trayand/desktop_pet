namespace DesktopPet.Core;

/// <summary>CursorDx is cursor X minus pet centre X in physical pixels; CurrentFacing is -1, 0 or +1.</summary>
public readonly record struct LookInputs(
    double CursorDx, bool SkinHasLook, bool ExpressiveOn, bool RestingAwake, bool ActivityCalm, int CurrentFacing);

/// <summary>Face: -1 left, +1 right, 0 leave as is. Glance: request a fidget_look clip.</summary>
public readonly record struct LookDecision(int Face, bool Glance);

/// <summary>
/// D-06: look toward the cursor by flipping facing only. Evaluates at most every 500 ms, 150 px dead zone,
/// at most one glance per 8 s. Pure Core: keeps only two timestamps, never a cursor coordinate.
/// </summary>
public sealed class LookPolicy
{
    public const int DeadZonePx = 150, EvaluateEveryMs = 500;
    public const double GlanceGapSeconds = 8;

    private TimeSpan? _lastEval;
    private TimeSpan? _lastGlance;

    public LookDecision Evaluate(LookInputs input, TimeSpan now)
    {
        if (!input.SkinHasLook || !input.ExpressiveOn || !input.RestingAwake || input.ActivityCalm
            || !double.IsFinite(input.CursorDx))
            return default;
        if (_lastEval is { } last && now - last < TimeSpan.FromMilliseconds(EvaluateEveryMs)) return default;
        _lastEval = now;

        if (Math.Abs(input.CursorDx) <= DeadZonePx) return default;
        var want = input.CursorDx < 0 ? -1 : 1;
        if (want == input.CurrentFacing) return default;

        var glance = _lastGlance is not { } g || now - g >= TimeSpan.FromSeconds(GlanceGapSeconds);
        if (glance) _lastGlance = now;
        return new LookDecision(want, glance);
    }

    public void Reset()
    {
        _lastEval = null;
        _lastGlance = null;
    }
}
