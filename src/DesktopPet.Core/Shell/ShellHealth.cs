using DesktopPet.Core.Prank;

namespace DesktopPet.Core.Shell;

public enum ShellHealthState { Healthy, NotReady, CoolingDown, DisabledUntilRestart }

/// <summary>
/// Degradation state machine for the desktop-icon shell (ICON-02). Every shell problem becomes a quiet,
/// bounded state; nothing here raises. Driven only by an injected monotonic clock (no timers/threads).
/// Dead-object HRESULT codes are unverified (research A11), so every COM failure after a dead object is
/// handled by the same generic NotReady path; no HRESULT value is assumed.
/// </summary>
public sealed class ShellHealth
{
    /// <summary>W-5 backoff: waits 2, 4, 8, 16, 32 s (62 s total over five waits), then 60 s per step.</summary>
    public static readonly TimeSpan[] BackoffSchedule =
    {
        TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8),
        TimeSpan.FromSeconds(16), TimeSpan.FromSeconds(32),
    };

    public static readonly TimeSpan BackoffStep = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan CooldownDuration = TimeSpan.FromSeconds(60);
    public const int TimeoutsBeforeCooldown = 3;
    public const int AbandonedBeforeDisable = 2;

    private readonly IPrankClock _clock;
    private int _notReadyCount;
    private int _timeouts;
    private int _abandoned;
    private TimeSpan _nextAttempt;
    private bool _needsInvalidate;

    public ShellHealth(IPrankClock clock) => _clock = clock;

    public ShellHealthState State { get; private set; } = ShellHealthState.Healthy;
    public string? ReasonCode { get; private set; }

    /// <summary>Hidden state from the last good snapshot.</summary>
    public bool IconsHidden { get; private set; }

    /// <summary>True once after a dead object / TaskbarCreated; reading it consumes the flag.</summary>
    public bool NeedsInvalidate
    {
        get
        {
            var v = _needsInvalidate;
            _needsInvalidate = false;
            return v;
        }
    }

    public void Report(ShellReadResult r)
    {
        if (State == ShellHealthState.DisabledUntilRestart) return;

        if (r.Ok)
        {
            State = ShellHealthState.Healthy;
            ReasonCode = null;
            _notReadyCount = 0;
            _timeouts = 0;
            _nextAttempt = TimeSpan.Zero;
            IconsHidden = r.Snapshot!.IconsHidden;
            return;
        }

        switch (r.Failure)
        {
            case ShellFailure.None: // not Ok with no failure: snapshot missing, treat as not ready
            case ShellFailure.NotReady:
                EnterNotReady();
                break;
            case ShellFailure.DeadObject:
                _needsInvalidate = true;
                EnterNotReady();
                break;
            case ShellFailure.Timeout:
                OnTimeout();
                break;
            case ShellFailure.Abandoned:
                _abandoned++;
                if (_abandoned >= AbandonedBeforeDisable) Disable("shell-abandoned");
                else OnTimeout(); // the first abandoned worker counts like a timeout
                break;
            case ShellFailure.Unsupported:
                Disable("shell-unsupported");
                break;
            default: // Refused and anything unknown: not a shell-health signal
                break;
        }
    }

    /// <summary>Explorer restarted: drop transient states and force a re-acquire. Never clears the disabled state.</summary>
    public void OnTaskbarCreated()
    {
        if (State == ShellHealthState.DisabledUntilRestart) return;
        _needsInvalidate = true;
        _notReadyCount = 0;
        _timeouts = 0;
        _nextAttempt = TimeSpan.Zero;
        if (State != ShellHealthState.Healthy)
        {
            State = ShellHealthState.NotReady;
            ReasonCode = "shell-not-ready";
        }
    }

    public bool CanAttempt()
    {
        if (State == ShellHealthState.DisabledUntilRestart) return false;
        return _clock.Elapsed >= _nextAttempt;
    }

    /// <summary>Zero when an attempt is allowed now, null when disabled until restart.</summary>
    public TimeSpan? UntilNextAttempt()
    {
        if (State == ShellHealthState.DisabledUntilRestart) return null;
        var left = _nextAttempt - _clock.Elapsed;
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    private void EnterNotReady()
    {
        var wait = _notReadyCount < BackoffSchedule.Length ? BackoffSchedule[_notReadyCount] : BackoffStep;
        if (_notReadyCount < int.MaxValue) _notReadyCount++;
        _timeouts = 0;
        State = ShellHealthState.NotReady;
        ReasonCode = "shell-not-ready";
        _nextAttempt = _clock.Elapsed + wait;
    }

    private void OnTimeout()
    {
        _timeouts++;
        ReasonCode = "shell-timeout";
        if (_timeouts >= TimeoutsBeforeCooldown)
        {
            _timeouts = 0;
            State = ShellHealthState.CoolingDown;
            _nextAttempt = _clock.Elapsed + CooldownDuration;
        }
        else
        {
            State = ShellHealthState.NotReady;
            _nextAttempt = _clock.Elapsed;
        }
    }

    private void Disable(string reason)
    {
        State = ShellHealthState.DisabledUntilRestart;
        ReasonCode = reason;
    }
}
