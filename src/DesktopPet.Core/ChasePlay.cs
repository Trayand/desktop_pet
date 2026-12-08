namespace DesktopPet.Core;

public readonly record struct PlayGates(bool ChaseOn, bool ExpressiveOn, bool Fullscreen, bool Blocked)
{
    public bool Open => ChaseOn && ExpressiveOn && !Fullscreen && !Blocked;
}

public enum PlayAction { None, Pounce, Invite, GiveUp }

/// <summary>
/// D-07, D-08: one pounce per chase and the invite-to-play machine. Adds no chase trigger and uses no CursorFollow state.
/// Pure Core: keeps flags and timestamps only, never a cursor coordinate; returns no bubble (D-13).
/// </summary>
public sealed class ChasePlay
{
    public const double InviteStillSeconds = 20, InviteMaxSeconds = 15, InviteRetrySeconds = 600, InviteNearArt = 120;
    public const uint TypingGuardMs = 5000, ResumeBelowMs = 2000;

    private bool _pounceAllowed;
    private bool _inviteAvailable;
    private TimeSpan? _lastPounce;
    private TimeSpan? _retryUntil;
    private TimeSpan _inviteStart;

    public bool IsInviting { get; private set; }

    public void NoteChaseStarted() => _pounceAllowed = true;

    public bool ShouldArmPounce(PlayGates gates) => _pounceAllowed && gates.Open;

    public PlayAction OnChaseArrival(TimeSpan now, PlayGates gates)
    {
        if (!_pounceAllowed || !gates.Open) return PlayAction.None;
        _pounceAllowed = false;
        _lastPounce = now;
        _inviteAvailable = true;
        return PlayAction.Pounce;
    }

    private bool TimingOk(TimeSpan now, uint idleMs) =>
        _inviteAvailable && _lastPounce is { } p
        && now - p >= TimeSpan.FromSeconds(InviteStillSeconds)
        && (_retryUntil is not { } r || now >= r)
        && idleMs >= (uint)(InviteStillSeconds * 1000) && idleMs >= TypingGuardMs;

    public bool NeedsCursor(TimeSpan now, uint idleMs) => IsInviting || TimingOk(now, idleMs);

    public PlayAction Update(TimeSpan now, uint idleMs, double petToCursorArt, PlayGates gates)
    {
        if (IsInviting)
        {
            if (!gates.Open || idleMs < ResumeBelowMs || now - _inviteStart >= TimeSpan.FromSeconds(InviteMaxSeconds))
                return GiveUp(now);
            return PlayAction.None;
        }
        if (!gates.Open || !TimingOk(now, idleMs)) return PlayAction.None;
        if (!double.IsFinite(petToCursorArt) || petToCursorArt > InviteNearArt) return PlayAction.None;
        IsInviting = true;
        _inviteStart = now;
        return PlayAction.Invite;
    }

    private PlayAction GiveUp(TimeSpan now)
    {
        IsInviting = false;
        _inviteAvailable = false;
        _retryUntil = now + TimeSpan.FromSeconds(InviteRetrySeconds);
        return PlayAction.GiveUp;
    }

    public void Reset()
    {
        _pounceAllowed = false;
        _inviteAvailable = false;
        _lastPounce = null;
        _retryUntil = null;
        _inviteStart = default;
        IsInviting = false;
    }
}
