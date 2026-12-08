namespace DesktopPet.Core.Expression;

/// <summary>
/// Debounced facing-flip detector. Presentation only (D-14): it reads three values and never feeds physics.
/// </summary>
public sealed class TurnTracker
{
    public const double MinGapSeconds = 0.5;

    private bool? _facingLeft;
    private TimeSpan? _lastTurn;

    public bool Observe(bool facingLeft, bool moving, TimeSpan now)
    {
        if (_facingLeft is not { } prev)
        {
            _facingLeft = facingLeft;
            return false;
        }
        if (prev == facingLeft) return false;

        _facingLeft = facingLeft;
        if (!moving) return false;
        if (_lastTurn is { } lt && (now - lt).TotalSeconds < MinGapSeconds) return false;

        _lastTurn = now;
        return true;
    }
}
