namespace DesktopPet.Core;

/// <summary>Emote symbols, ordered by priority (higher wins).</summary>
public enum Emote { None, Zz, Hungry, Heart, Exclaim }

public static class EmotePicker
{
    public static Emote State(Needs needs, bool napping, bool sleeping)
    {
        if (napping || sleeping) return Emote.Zz;
        return needs.Hunger < NeedsThresholds.Hungry ? Emote.Hungry : Emote.None;
    }
}

public sealed class EmoteState
{
    private Emote _state = Emote.None;
    private Emote _transient = Emote.None;
    private TimeSpan _transientUntil;

    public void SetState(Emote emote) => _state = emote;

    public void Show(Emote emote, TimeSpan now, TimeSpan duration)
    {
        if (_transient != Emote.None && now < _transientUntil && _transient > emote) return;
        _transient = emote;
        _transientUntil = now + duration;
    }

    public Emote Current(TimeSpan now)
    {
        if (_transient != Emote.None && now < _transientUntil && _transient >= _state) return _transient;
        return _state;
    }

    public TimeSpan? UntilExpiry(TimeSpan now)
    {
        if (_transient != Emote.None && now < _transientUntil) return _transientUntil - now;
        return null;
    }

    public void Clear()
    {
        _state = Emote.None;
        _transient = Emote.None;
    }
}

public enum BubbleKey { Hi, Bye, Stay, Hungry, Yum, Sleepy, WelcomeBack, GoodMorning, GoodNight, LowBattery }

/// <summary>Fixed ASCII bubble text. Nothing is interpolated, so no title, process or user input can appear (R4).</summary>
public static class BubbleTextTable
{
    public static string Text(BubbleKey key) => key switch
    {
        BubbleKey.Hi => "Hi!",
        BubbleKey.Bye => "Bye!",
        BubbleKey.Stay => "Stay",
        BubbleKey.Hungry => "I'm hungry",
        BubbleKey.Yum => "Yum!",
        BubbleKey.Sleepy => "So sleepy",
        BubbleKey.WelcomeBack => "Welcome back",
        BubbleKey.GoodMorning => "Good morning!",
        BubbleKey.GoodNight => "It's getting late",
        BubbleKey.LowBattery => "Low battery, plug in?",
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };
}

/// <summary>One bubble at a time, at most one routine bubble per 20 s; critical bubbles bypass the limit.</summary>
public sealed class BubbleLimiter
{
    public const double RoutineIntervalSeconds = 20;
    public const double DefaultDurationSeconds = 3;

    private BubbleKey? _active;
    private TimeSpan _activeUntil;
    private TimeSpan? _lastRoutine;

    public bool TryShow(BubbleKey key, TimeSpan now, bool critical, bool blocked)
    {
        if (!critical)
        {
            if (blocked) return false;
            if (Active(now) is not null) return false;
            if (_lastRoutine is { } last && (now - last).TotalSeconds < RoutineIntervalSeconds) return false;
            _lastRoutine = now;
        }
        _active = key;
        _activeUntil = now + TimeSpan.FromSeconds(DefaultDurationSeconds);
        return true;
    }

    public BubbleKey? Active(TimeSpan now) => _active is not null && now < _activeUntil ? _active : null;

    public TimeSpan? UntilExpiry(TimeSpan now) => Active(now) is not null ? _activeUntil - now : null;

    public void Release() => _active = null;
}
