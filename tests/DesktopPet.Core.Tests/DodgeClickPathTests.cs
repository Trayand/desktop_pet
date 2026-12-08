using DesktopPet.Core.Playful;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Plan 10-09 protocol tests. The Harness models the PetController release protocol exactly: on a plain-click release call
/// Decide; if it says dodge, Commit and do NOT call ClickReactions.OnPlainClick; otherwise call ClickReactions.OnPlainClick.
/// A release delivered through WM_CAPTURECHANGED reaches the same code path (OnUpCore), so it is the same harness call.
/// DodgeWiringGuardTests pins the controller to this protocol by source text; nothing here ran on screen.
/// </summary>
public class DodgeClickPathTests
{
    private sealed class FixedRandom(double value) : Random
    {
        public int Calls;
        public override double NextDouble() { Calls++; return value; }
        protected override double Sample() { Calls++; return value; }
    }

    private static readonly DodgeEligibility Ok = new(
        Grounded: true, PhaseAllowsDodge: true, Chasing: false, PressedOrDragging: false, PrankBusy: false,
        PanicLatched: false, Fullscreen: false, Hidden: false, Paused: false, Away: false,
        NappingOrSleepingOrEating: false, IconHold: false, Gliding: false, Frozen: false, AlreadyDodging: false);

    private sealed class Harness(bool enabled = true, ActivityLevel level = ActivityLevel.Chaotic)
    {
        public readonly DodgePolicy Policy = new();
        public readonly ClickReactions Clicks = new();
        public int DodgeCount;

        /// <returns>null when the click was dodged, else the click outcome.</returns>
        public ClickOutcome? Release(double seconds, Random rng, DodgeEligibility? press = null, DodgeEligibility? live = null)
        {
            var now = TimeSpan.FromSeconds(seconds);
            var d = Policy.Decide(now, enabled, level, press ?? Ok, live ?? Ok, 1000, 1000, 1.0, true, rng);
            if (d.Dodge)
            {
                Policy.Commit(now); // the controller commits only after PetAgent.Dodge returned true
                DodgeCount++;
                return null;
            }
            return Clicks.OnPlainClick(now);
        }
    }

    private static readonly FixedRandom Yes = new(0.0);
    private static readonly FixedRandom No = new(0.99);

    [Fact]
    public void Dodged_click_does_not_advance_the_annoyed_counter()
    {
        var h = new Harness();
        h.Release(0.0, No).ShouldBe(ClickOutcome.Pet);
        h.Release(0.5, Yes).ShouldBeNull();
        h.Release(1.0, No).ShouldBe(ClickOutcome.Pet);   // JustDodged
        h.Release(1.5, No).ShouldBe(ClickOutcome.Pet);   // only 3 counted clicks, so not Annoyed
        h.DodgeCount.ShouldBe(1);
    }

    [Fact]
    public void Same_four_releases_without_a_dodge_annoy_on_the_fourth()
    {
        var h = new Harness();
        h.Release(0.0, No).ShouldBe(ClickOutcome.Pet);
        h.Release(0.5, No).ShouldBe(ClickOutcome.Pet);
        h.Release(1.0, No).ShouldBe(ClickOutcome.Pet);
        h.Release(1.5, No).ShouldBe(ClickOutcome.Annoyed);
    }

    [Fact]
    public void Click_right_after_a_dodge_always_succeeds_even_with_a_forcing_roll_and_clear_flags()
    {
        var h = new Harness();
        h.Release(0.0, Yes).ShouldBeNull();
        h.Release(0.2, Yes).ShouldBe(ClickOutcome.Pet); // G-B: next release is a click even though the roll would pass
        h.Release(0.4, Yes).ShouldBe(ClickOutcome.Pet); // 5 minute cooldown blocks the next dodge
        h.DodgeCount.ShouldBe(1);
    }

    [Fact]
    public void Capture_lost_release_follows_the_same_path()
    {
        var h = new Harness();
        h.Release(0.0, Yes).ShouldBeNull();
        // WM_CAPTURECHANGED delivers the following release into the same OnUpCore path: still a normal click.
        h.Release(0.1, Yes).ShouldBe(ClickOutcome.Pet);
    }

    [Theory]
    [InlineData(false, ActivityLevel.Chaotic)]
    [InlineData(true, ActivityLevel.Calm)]
    public void Disabled_policy_never_rolls_and_matches_baseline(bool enabled, ActivityLevel level)
    {
        var h = new Harness(enabled, level);
        var rng = new FixedRandom(0.0);
        h.Release(0.0, rng).ShouldBe(ClickOutcome.Pet);
        h.Release(0.5, rng).ShouldBe(ClickOutcome.Pet);
        h.Release(1.0, rng).ShouldBe(ClickOutcome.Pet);
        h.Release(1.5, rng).ShouldBe(ClickOutcome.Annoyed);
        rng.Calls.ShouldBe(0);
        h.DodgeCount.ShouldBe(0);
    }

    [Fact]
    public void Blocked_snapshot_means_the_click_succeeds_without_a_roll()
    {
        var h = new Harness();
        var rng = new FixedRandom(0.0);
        h.Release(0.0, rng, press: Ok with { PrankBusy = true }).ShouldBe(ClickOutcome.Pet);
        h.Release(1.0, rng, live: Ok with { Hidden = true }).ShouldBe(ClickOutcome.Pet);
        rng.Calls.ShouldBe(0);
    }
}
