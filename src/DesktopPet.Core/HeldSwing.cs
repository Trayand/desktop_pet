namespace DesktopPet.Core;

/// <summary>D-23 / PR-30: damped spring giving a horizontal window translation while the pet is held.</summary>
public sealed class HeldSwing
{
    public const double MaxFraction = 0.25;
    private const double Omega0 = 14.0;
    private const double Zeta = 0.45;
    private const double VelocityGain = 0.05;
    private const double MaxSubStep = 0.008;
    private const double FlipThresholdPx = 2.0;

    private double _offset;
    private double _velocity;
    private double _target;

    /// <summary>Window translation in physical px, positive = right.</summary>
    public double OffsetPx => _offset;

    /// <summary>Mirror: true when OffsetPx &lt; -2, false when &gt; 2, otherwise unchanged.</summary>
    public bool FacingLeft { get; private set; }

    public bool IsSettled => Math.Abs(_offset) < 0.25 && Math.Abs(_velocity) < 2.0 && Math.Abs(_target) < 0.25;

    public void Step(double dtSeconds, double cursorVxPxPerSec, int windowSizePx)
    {
        if (!(dtSeconds > 0) || double.IsInfinity(dtSeconds)) return;
        if (double.IsNaN(cursorVxPxPerSec) || double.IsInfinity(cursorVxPxPerSec)) cursorVxPxPerSec = 0;

        double bound = MaxFraction * Math.Max(windowSizePx, 0);
        _target = Math.Clamp(-cursorVxPxPerSec * VelocityGain, -bound, bound);

        double remaining = dtSeconds;
        while (remaining > 1e-12)
        {
            double h = Math.Min(remaining, MaxSubStep);
            remaining -= h;
            double accel = Omega0 * Omega0 * (_target - _offset) - 2 * Zeta * Omega0 * _velocity;
            _velocity += accel * h;
            _offset += _velocity * h;
            if (_offset > bound) { _offset = bound; if (_velocity > 0) _velocity = 0; }
            else if (_offset < -bound) { _offset = -bound; if (_velocity < 0) _velocity = 0; }
        }

        if (_offset < -FlipThresholdPx) FacingLeft = true;
        else if (_offset > FlipThresholdPx) FacingLeft = false;
    }

    public void Reset()
    {
        _offset = 0;
        _velocity = 0;
        _target = 0;
    }
}
