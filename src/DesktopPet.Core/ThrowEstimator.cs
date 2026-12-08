namespace DesktopPet.Core;

public readonly record struct ThrowResult(double VxArt, double VyArt, bool IsThrow);

/// <summary>D-25: throw velocity from the newest and oldest cursor samples within the last 80 ms.</summary>
public sealed class ThrowEstimator
{
    public const int WindowMs = 80, StaleMs = 50, Capacity = 32;
    public const double MinArtSpeed = 150, MaxArtSpeed = 1500;

    private readonly long _tps;
    private readonly long[] _ticks = new long[Capacity];
    private readonly int[] _x = new int[Capacity];
    private readonly int[] _y = new int[Capacity];
    private int _head; // next write index
    private int _count;

    public ThrowEstimator(long ticksPerSecond)
    {
        _tps = ticksPerSecond > 0 ? ticksPerSecond : 1000;
    }

    public void Add(long ticks, PxPoint cursor)
    {
        _ticks[_head] = ticks;
        _x[_head] = cursor.X;
        _y[_head] = cursor.Y;
        _head = (_head + 1) % Capacity;
        if (_count < Capacity) _count++;
    }

    public void Clear()
    {
        _head = 0;
        _count = 0;
    }

    public ThrowResult Estimate(long releaseTicks, double scale)
    {
        if (_count < 2) return default;
        if (scale <= 0 || double.IsNaN(scale)) scale = 1;

        int newestIdx = (_head - 1 + Capacity) % Capacity;
        long newestTicks = _ticks[newestIdx];
        if ((double)(releaseTicks - newestTicks) * 1000.0 / _tps > StaleMs) return default;

        long windowTicks = WindowMs * _tps / 1000;
        int oldestIdx = newestIdx;
        int used = 1;
        for (int i = 1; i < _count; i++)
        {
            int idx = (newestIdx - i + Capacity) % Capacity;
            if (newestTicks - _ticks[idx] > windowTicks) break;
            oldestIdx = idx;
            used++;
        }
        if (used < 2) return default;

        double dt = (double)(newestTicks - _ticks[oldestIdx]) / _tps;
        if (dt <= 0) return default;

        double vx = (_x[newestIdx] - _x[oldestIdx]) / dt / scale;
        double vy = (_y[newestIdx] - _y[oldestIdx]) / dt / scale;
        double mag = Math.Sqrt(vx * vx + vy * vy);
        if (double.IsNaN(mag) || double.IsInfinity(mag)) return default;
        if (mag > MaxArtSpeed)
        {
            double k = MaxArtSpeed / mag;
            vx *= k;
            vy *= k;
            mag = MaxArtSpeed;
        }
        return new ThrowResult(vx, vy, mag >= MinArtSpeed);
    }
}
