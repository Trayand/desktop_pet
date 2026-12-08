namespace DesktopPet.Core;

public enum ClickOutcome { Pet, Annoyed }

/// <summary>Plain-click burst detection (D-09). Four clicks within 3 s annoy the pet, then a 10 s cooldown applies.</summary>
public sealed class ClickReactions
{
    public const int AnnoyedClicks = 4;
    public const double AnnoyedWindowSeconds = 3;
    public const double AnnoyedCooldownSeconds = 10;

    private readonly TimeSpan[] _ring = new TimeSpan[AnnoyedClicks];
    private int _count;
    private int _next;
    private TimeSpan? _cooldownUntil;

    public ClickOutcome OnPlainClick(TimeSpan now)
    {
        if (_cooldownUntil is { } until && now < until) return ClickOutcome.Pet;

        _ring[_next] = now;
        _next = (_next + 1) % AnnoyedClicks;
        if (_count < AnnoyedClicks) _count++;

        if (_count == AnnoyedClicks)
        {
            var oldest = _ring[_next]; // after advancing, _next points at the oldest entry
            if ((now - oldest).TotalSeconds <= AnnoyedWindowSeconds)
            {
                _cooldownUntil = now + TimeSpan.FromSeconds(AnnoyedCooldownSeconds);
                _count = 0;
                _next = 0;
                return ClickOutcome.Annoyed;
            }
        }
        return ClickOutcome.Pet;
    }

    public void Reset()
    {
        _count = 0;
        _next = 0;
        _cooldownUntil = null;
    }
}

/// <summary>One hover heart per hover, 30 s cooldown (D-08).</summary>
public sealed class HoverReaction
{
    public const double CooldownSeconds = 30;

    private bool _hovering;
    private TimeSpan? _lastHeart;

    public bool OnEnter(TimeSpan now, bool blocked)
    {
        if (blocked || _hovering) return false;
        _hovering = true;
        if (_lastHeart is { } last && (now - last).TotalSeconds < CooldownSeconds) return false;
        _lastHeart = now;
        return true;
    }

    public void OnLeave() => _hovering = false;

    public void Reset()
    {
        _hovering = false;
        _lastHeart = null;
    }
}

/// <summary>Square-wave horizontal shake for the annoyed reaction.</summary>
public static class ShakeOffset
{
    public const double DurationSeconds = 1;
    public const double AmplitudeArt = 3;
    public const double FrequencyHz = 12;

    public static double OffsetPx(TimeSpan sinceStart, double scale)
    {
        var t = sinceStart.TotalSeconds;
        if (t < 0 || t >= DurationSeconds) return 0;
        var half = (int)Math.Floor(t * FrequencyHz * 2 + 1e-9);
        return (half % 2 == 0 ? 1 : -1) * AmplitudeArt * scale;
    }
}
