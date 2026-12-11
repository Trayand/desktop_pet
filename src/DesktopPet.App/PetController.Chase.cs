using DesktopPet.Core;
using DesktopPet.Core.Multi;

namespace DesktopPet.App;

/// <summary>
/// Phase 11 plan 14 (D-10, D-34): pet-to-pet chase, one pair at a time. It runs inside the existing tick (no timer, no wake of
/// its own): ChasePairPlanner picks the pair, the chaser follows the partner's ground position through its own agent, and on
/// arrival it sits for a short rest. A real cursor chase always wins: a pet that is chasing, or whose user is active, is never
/// picked and a running pair gives way. This file holds none of the D-32 count-pinned tokens.
/// </summary>
public sealed partial class PetController
{
    /// <summary>The chase maximum plus a margin for the chaser to start walking and to finish its arrival.</summary>
    private const double PairWindowSeconds = CursorFollow.ChaseMaxSeconds + 4;

    private int? _pairChaserId, _pairTargetId;
    private TimeSpan _pairStartedAt;
    private TimeSpan? _lastPairStart;

    /// <summary>Per-pet facts for the pair rules (roster ids). Chasing covers both a running chase and an active user.</summary>
    private static PetSnapshot PairSnapshotOf(PetInstance q) =>
        new(q.Id, q._sim.Cx, q._sim.FeetY - q._size / 2.0, q._needs.Current.Hunger,
            Visible: !q._vis.IsHidden,
            Held: q._dragging || q._drag.IsPressed || q._iconHold || q._gliding,
            Asleep: q._sleeping || q._away.IsAway || q._paused || q.Agent.Activity != PetActivity.None,
            Tired: false,
            Chasing: q.Agent.IsChasing || q._cursorPolling);

    private static bool PairPetUsable(PetInstance q)
    {
        var s = PairSnapshotOf(q);
        return s.Visible && !s.Held && !s.Asleep && double.IsFinite(s.X);
    }

    /// <summary>
    /// Called once per tick before the per-pet ticks. With fewer than two pets nothing runs and no pair is kept.
    /// While a pair runs, no second pair is picked.
    /// </summary>
    private void UpdateChasePair(TimeSpan now)
    {
        if (_pets.Count < 2)
        {
            _pairChaserId = null;
            _pairTargetId = null;
            return;
        }
        if (PetPlayOwnsChase)
        {
            // "Pets play together" is on: tag (PetController.PetPlay.cs) replaces this one-way chase; a running pair ends.
            if (_pairChaserId is { } running) EndPair(FindPet(running));
            return;
        }
        if (_pairChaserId is not null)
        {
            ContinuePair(now);
            return;
        }
        var snaps = new List<PetSnapshot>(_pets.Count);
        foreach (var q in _pets) snaps.Add(PairSnapshotOf(q));
        if (ChasePairPlanner.Pick(snaps, _chaseOn, now, _lastPairStart) is not { } pair) return;
        _pairChaserId = pair.Chaser;
        _pairTargetId = pair.Target;
        _pairStartedAt = now;
        _lastPairStart = now;
        ContinuePair(now);
    }

    private void ContinuePair(TimeSpan now)
    {
        var chaser = _pairChaserId is { } c ? FindPet(c) : null;
        var partner = _pairTargetId is { } t ? FindPet(t) : null;
        if (chaser is null || partner is null || !_chaseOn || now - _pairStartedAt > TimeSpan.FromSeconds(PairWindowSeconds)
            || !PairPetUsable(chaser) || !PairPetUsable(partner) || chaser._cursorPolling)
        {
            EndPair(chaser);
            return;
        }
        // Whole desktop: the chase and the arrival are 2D between body centres; the platformer keeps the level, x-only pair.
        var free = chaser.Agent.FreeRoaming;
        var partnerY = partner._sim.FeetY - partner._size / 2.0;
        if (free
                ? ChasePairPlanner.ArrivedFree(chaser._sim.Cx, chaser._sim.FeetY - chaser._size / 2.0, partner._sim.Cx, partnerY, chaser._scale)
                : ChasePairPlanner.Arrived(chaser._sim.Cx, partner._sim.Cx, chaser._scale))
        {
            // Drop the target first so the chase ends, then rest. SitFor refuses (returns false, changes nothing) unless the
            // chaser is calm, grounded and resting; a refusal is retried on the next tick until the window ends.
            chaser.Agent.SetCursor(0, null);
            if (chaser.Agent.SitFor(TimeSpan.FromSeconds(ChasePairPlanner.PlayRestSeconds))) EndPair(null);
            return;
        }
        chaser.Agent.SetCursor(0, ChasePairPlanner.TargetFor(partner._sim.Cx, free ? partnerY : null));
    }

    /// <summary>Ends the pair. The chaser's pair target is dropped unless the user is active (its own poll owns the target then).</summary>
    private void EndPair(PetInstance? chaser)
    {
        _pairChaserId = null;
        _pairTargetId = null;
        if (chaser is not null && !chaser._cursorPolling) chaser.Agent.SetCursor(0, null);
    }
}
