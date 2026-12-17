namespace DesktopPet.Core;

/// <summary>0.4.0: how far the balloon house has risen (0 = on the ground, 1 = fully up). One eased move per change,
/// no bobbing, so a floating house costs nothing while it hangs there.</summary>
public sealed class BalloonLift
{
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(1.6);

    private double _from, _to;
    private TimeSpan _start;

    public double At(TimeSpan now)
    {
        var t = Math.Clamp((now - _start) / Duration, 0, 1);
        return _from + (_to - _from) * t * t * (3 - 2 * t);
    }

    public void SetUp(bool up, TimeSpan now)
    {
        var to = up ? 1.0 : 0.0;
        if (to == _to) return;
        _from = At(now);
        _to = to;
        _start = now;
    }

    public bool IsMoving(TimeSpan now) => _from != _to && now - _start < Duration;

    /// <summary>Height in pixels: one and a quarter house sizes, less if the top of the monitor is nearer.</summary>
    public static double Altitude(double lift, int size, double feetY, double monitorTop) =>
        lift * Math.Clamp(feetY - monitorTop - 2.0 * size, 0, 1.25 * size);
}
