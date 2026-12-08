using Xunit;
using DesktopPet.Core;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class ChasePlayTests
{
    private static TimeSpan T(double s) => TimeSpan.FromSeconds(s);
    private static readonly PlayGates Open = new(true, true, false, false);

    private static ChasePlay Pounced(double at = 0)
    {
        var c = new ChasePlay();
        c.NoteChaseStarted();
        c.OnChaseArrival(T(at), Open).ShouldBe(PlayAction.Pounce);
        return c;
    }

    [Fact]
    public void ShouldArmPounce_follows_gates()
    {
        var c = new ChasePlay();
        c.ShouldArmPounce(Open).ShouldBeFalse();
        c.NoteChaseStarted();
        c.ShouldArmPounce(Open).ShouldBeTrue();
        c.ShouldArmPounce(Open with { ChaseOn = false }).ShouldBeFalse();
        c.ShouldArmPounce(Open with { ExpressiveOn = false }).ShouldBeFalse();
        c.ShouldArmPounce(Open with { Fullscreen = true }).ShouldBeFalse();
        c.ShouldArmPounce(Open with { Blocked = true }).ShouldBeFalse();
    }

    [Fact]
    public void Pounce_once_per_chase_and_closed_gate_does_not_spend_it()
    {
        var c = new ChasePlay();
        c.NoteChaseStarted();
        c.OnChaseArrival(T(0), Open with { Fullscreen = true }).ShouldBe(PlayAction.None);
        c.OnChaseArrival(T(0), Open).ShouldBe(PlayAction.Pounce);
        c.OnChaseArrival(T(1), Open).ShouldBe(PlayAction.None);
        c.NoteChaseStarted();
        c.OnChaseArrival(T(2), Open).ShouldBe(PlayAction.Pounce);
    }

    [Fact]
    public void Invite_never_without_pounce()
    {
        var c = new ChasePlay();
        c.Update(T(100), 25000, 10, Open).ShouldBe(PlayAction.None);
        c.NeedsCursor(T(100), 25000).ShouldBeFalse();
    }

    [Fact]
    public void Invite_blocked_by_timing_idle_distance_and_gates()
    {
        var c = Pounced(0);
        c.Update(T(19.9), 25000, 60, Open).ShouldBe(PlayAction.None);
        c.Update(T(20), 19999, 60, Open).ShouldBe(PlayAction.None);
        c.Update(T(20), 4000, 60, Open).ShouldBe(PlayAction.None);
        c.Update(T(20), 25000, 121, Open).ShouldBe(PlayAction.None);
        c.Update(T(20), 25000, 60, Open with { ChaseOn = false }).ShouldBe(PlayAction.None);
        c.Update(T(20), 25000, 60, Open with { Fullscreen = true }).ShouldBe(PlayAction.None);
        c.Update(T(20), 25000, 60, Open with { Blocked = true }).ShouldBe(PlayAction.None);
        c.IsInviting.ShouldBeFalse();
        c.Update(T(20), 25000, 60, Open).ShouldBe(PlayAction.Invite);
        c.IsInviting.ShouldBeTrue();
    }

    [Fact]
    public void Invite_gives_up_after_fifteen_seconds_and_retry_gap_holds()
    {
        var c = Pounced(0);
        c.Update(T(20), 25000, 60, Open).ShouldBe(PlayAction.Invite);
        c.Update(T(34.9), 40000, 60, Open).ShouldBe(PlayAction.None);
        c.Update(T(35), 40000, 60, Open).ShouldBe(PlayAction.GiveUp);
        c.IsInviting.ShouldBeFalse();

        // One invite per pounce.
        c.Update(T(60), 90000, 60, Open).ShouldBe(PlayAction.None);
        // A new pounce inside the 10 min gap still does not invite.
        c.NoteChaseStarted();
        c.OnChaseArrival(T(100), Open).ShouldBe(PlayAction.Pounce);
        c.Update(T(200), 120000, 60, Open).ShouldBe(PlayAction.None);
        c.NeedsCursor(T(200), 120000).ShouldBeFalse();
        c.Update(T(35 + 599), 700000, 60, Open).ShouldBe(PlayAction.None);
        c.Update(T(35 + 600), 700000, 60, Open).ShouldBe(PlayAction.Invite);
    }

    [Fact]
    public void Resume_and_closed_gate_end_the_invite()
    {
        var c = Pounced(0);
        c.Update(T(20), 25000, 60, Open).ShouldBe(PlayAction.Invite);
        c.Update(T(22), 1999, 60, Open).ShouldBe(PlayAction.GiveUp);
        c.IsInviting.ShouldBeFalse();
        c.NoteChaseStarted();
        c.OnChaseArrival(T(30), Open);
        c.Update(T(700), 25000, 60, Open).ShouldBe(PlayAction.Invite);
        c.Update(T(701), 25000, 60, Open with { Fullscreen = true }).ShouldBe(PlayAction.GiveUp);
    }

    [Fact]
    public void NeedsCursor_tracks_when_an_invite_could_start()
    {
        var c = new ChasePlay();
        c.NeedsCursor(T(0), 30000).ShouldBeFalse();
        c.NoteChaseStarted();
        c.OnChaseArrival(T(0), Open);
        c.NeedsCursor(T(19), 30000).ShouldBeFalse();
        c.NeedsCursor(T(20), 19999).ShouldBeFalse();
        c.NeedsCursor(T(20), 20000).ShouldBeTrue();
        c.Update(T(20), 25000, 60, Open).ShouldBe(PlayAction.Invite);
        c.NeedsCursor(T(21), 0).ShouldBeTrue();
    }

    [Fact]
    public void Reset_clears_everything()
    {
        var c = Pounced(0);
        c.Update(T(20), 25000, 60, Open).ShouldBe(PlayAction.Invite);
        c.Reset();
        c.IsInviting.ShouldBeFalse();
        c.ShouldArmPounce(Open).ShouldBeFalse();
        c.Update(T(30), 25000, 60, Open).ShouldBe(PlayAction.None);
    }
}
