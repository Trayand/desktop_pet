namespace DesktopPet.Core.Toys;

/// <summary>
/// Toys (0.3.0): the treat allowance. At most <see cref="MaxPerHour"/> treats in any rolling hour. Pure: the wall clock is passed
/// in. Kept for the session only (a restart starts a fresh hour). Treats never replace the bowl.
/// </summary>
public sealed class TreatJar
{
    public const int MaxPerHour = 3;
    public static readonly TimeSpan Window = TimeSpan.FromHours(1);

    private readonly Queue<DateTimeOffset> _given = new();

    private void Expire(DateTimeOffset now)
    {
        while (_given.Count > 0 && (now - _given.Peek() >= Window || _given.Peek() > now + Window)) _given.Dequeue();
    }

    /// <summary>True when the hourly allowance is used up (the tray item is disabled then).</summary>
    public bool IsFull(DateTimeOffset now)
    {
        Expire(now);
        return _given.Count >= MaxPerHour;
    }

    public int Remaining(DateTimeOffset now)
    {
        Expire(now);
        return Math.Max(0, MaxPerHour - _given.Count);
    }

    /// <summary>Uses one treat; false (nothing changes) when the allowance is used up.</summary>
    public bool TryTake(DateTimeOffset now)
    {
        if (IsFull(now)) return false;
        _given.Enqueue(now);
        return true;
    }

    /// <summary>When the next treat becomes available (null when one is available now).</summary>
    public DateTimeOffset? NextAt(DateTimeOffset now) => IsFull(now) ? _given.Peek() + Window : null;
}

/// <summary>
/// Toys (0.3.0): one treat falling from the top of the screen to a pet's mouth. It falls with gravity (capped speed) and drifts
/// toward the mouth's x, so a pet that shuffles a little still catches it; it is caught when it reaches the mouth. Pure.
/// </summary>
public sealed class TreatDrop
{
    public const double SizeArt = 10;
    public const double GravityArt = 1100, TerminalArt = 900;

    /// <summary>Horizontal follow rate toward the mouth (1/s).</summary>
    public const double DriftRate = 10;

    /// <summary>A treat that has not been caught after this long is dropped (the pet was carried off, say).</summary>
    public const double MaxSeconds = 8;

    private double _age;

    public TreatDrop(int petId, double x, double topY, double scale)
    {
        PetId = petId;
        Scale = double.IsFinite(scale) && scale > 0 ? scale : 1;
        X = x;
        Y = topY + SizePx / 2.0;
    }

    public int PetId { get; private set; }
    public double Scale { get; }
    public double X { get; private set; }
    public double Y { get; private set; }
    public double Vy { get; private set; }
    public bool Caught { get; private set; }
    public bool TimedOut => _age >= MaxSeconds;
    public int SizePx => Math.Max(6, (int)Math.Round(SizeArt * Scale));

    public PxPoint TopLeft => new((int)Math.Round(X - SizePx / 2.0, MidpointRounding.AwayFromZero),
        (int)Math.Round(Y - SizePx / 2.0, MidpointRounding.AwayFromZero));

    /// <summary>Another pet will catch it (the first one cannot any more).</summary>
    public void Retarget(int petId) => PetId = petId;

    /// <summary>Falls one step toward the mouth at (mouthX, mouthY); true on the step it is caught.</summary>
    public bool Step(double dtSeconds, double mouthX, double mouthY)
    {
        if (Caught || !(dtSeconds > 0) || !double.IsFinite(dtSeconds)) return false;
        var dt = Math.Min(dtSeconds, 0.1);
        _age += dt;
        Vy = Math.Min(Vy + GravityArt * Scale * dt, TerminalArt * Scale);
        Y += Vy * dt;
        if (double.IsFinite(mouthX)) X += (mouthX - X) * (1 - Math.Exp(-DriftRate * dt));
        if (double.IsFinite(mouthY) && Y >= mouthY)
        {
            Y = mouthY;
            if (double.IsFinite(mouthX)) X = mouthX;
            Caught = true;
            return true;
        }
        return false;
    }
}
