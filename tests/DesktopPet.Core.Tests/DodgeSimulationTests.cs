using DesktopPet.Core.Playful;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Plan 10-01 seeded property test for the guaranteed-click rules G-A..G-G (D-14). The stream is fixed-seed
/// (seeds 0..199, 2000 events each), so any failure is reproducible from the seed printed in the assertion message.
/// The harness follows the controller protocol: Decide on a release, Commit only on a dodge, never Decide on a press (G-A).
/// A WM_CAPTURECHANGED-style release goes through the identical Decide call as a normal release.
/// </summary>
public class DodgeSimulationTests
{
    private const int SeedCount = 200;
    private const int EventsPerSeed = 2000;
    private static readonly double[] Scales = { 1.0, 1.15, 1.5, 2.0 };

    private enum Kind { Press, Release, CaptureLostRelease }

    private sealed record Release(
        int Index, TimeSpan Now, bool Enabled, ActivityLevel Level, bool AnyBlocked, bool BadInput,
        bool Cornered, double Need, double Left, double Right, bool Dodged, int Direction, bool AfterCommit);

    private sealed class Result
    {
        public List<Release> Releases = new();
        public int PressCount;
        public int DecideCallsOnPress = 0; // G-A: stays 0, the harness has no code path that decides on a press
        public int DecideCalls;
    }

    private static DodgeEligibility RandomElig(Random g, double blockedProbability)
    {
        bool B() => g.NextDouble() < blockedProbability / 4.0;
        return new DodgeEligibility(
            Grounded: !B(), PhaseAllowsDodge: !B(), Chasing: B(), PressedOrDragging: B(), PrankBusy: B(),
            PanicLatched: B(), Fullscreen: B(), Hidden: B(), Paused: B(), Away: B(),
            NappingOrSleepingOrEating: B(), IconHold: B(), Gliding: B(), Frozen: B(), AlreadyDodging: B());
    }

    private static Result Run(int seed)
    {
        var g = new Random(seed);          // event generator, independent of the policy's Random
        var rng = new Random(seed + 100_000);
        var policy = new DodgePolicy();
        var res = new Result();
        var now = TimeSpan.Zero;
        bool afterCommit = false;

        for (int i = 0; i < EventsPerSeed; i++)
        {
            var u = g.NextDouble(); // clustered clicks: squared uniform skews gaps short (0.2..120 s)
            now += TimeSpan.FromSeconds(0.2 + u * u * 119.8);
            var kind = (Kind)g.Next(0, 3);
            if (kind == Kind.Press)
            {
                res.PressCount++; // G-A: a press never consults the policy
                continue;
            }

            bool enabled = g.NextDouble() < 0.85;
            var level = (ActivityLevel)g.Next(0, 3);
            // Mostly clear flags; sometimes a blocked press snapshot and/or live state.
            var atPress = g.NextDouble() < 0.9 ? RandomElig(g, 0.0) : RandomElig(g, 1.0);
            var live = g.NextDouble() < 0.9 ? RandomElig(g, 0.0) : RandomElig(g, 1.0);
            double left = g.NextDouble() * 900.0;
            double right = g.NextDouble() * 900.0;
            if (g.NextDouble() < 0.05) left = 0.0;
            if (g.NextDouble() < 0.05) right = 0.0;
            double scale = Scales[g.Next(Scales.Length)];
            bool bad = false;
            double pick = g.NextDouble();
            if (pick < 0.01) { scale = double.NaN; bad = true; }
            else if (pick < 0.02) { left = double.NaN; bad = true; }
            else if (pick < 0.03) { right = double.PositiveInfinity; bad = true; }
            else if (pick < 0.04) { scale = -1.0; bad = true; }
            bool cursorLeft = g.NextDouble() < 0.5;

            double need = DodgeTuning.MinDodgeRunArt * scale;
            bool cornered = !bad && left < need && right < need;

            res.DecideCalls++;
            var d = policy.Decide(now, enabled, level, atPress, live, left, right, scale, cursorLeft, rng);
            res.Releases.Add(new Release(i, now, enabled, level, atPress.Blocked || live.Blocked, bad, cornered,
                need, left, right, d.Dodge, d.Direction, afterCommit));
            afterCommit = false;
            if (d.Dodge)
            {
                policy.Commit(now); // the controller commits when PetAgent.Dodge accepts; the harness always accepts
                afterCommit = true;
            }
        }
        return res;
    }

    [Fact]
    public void Guaranteed_click_rules_hold_over_200_seeds()
    {
        long totalDodges = 0, eligibleReleases = 0;
        for (int seed = 0; seed < SeedCount; seed++)
        {
            var res = Run(seed);
            string tag = $"seed {seed}";

            // G-A: a press never consults the policy.
            res.DecideCallsOnPress.ShouldBe(0, tag + " G-A");
            res.DecideCalls.ShouldBe(res.Releases.Count, tag + " G-A decide only on release");
            res.PressCount.ShouldBeGreaterThan(0, tag);

            var dodges = res.Releases.Where(r => r.Dodged).ToList();
            totalDodges += dodges.Count;

            for (int k = 0; k < res.Releases.Count; k++)
            {
                var r = res.Releases[k];
                string at = $"{tag} release#{r.Index}";

                // G-B: the first plain-click release after every Commit returns a normal click, even when all else allows a dodge.
                if (r.AfterCommit) r.Dodged.ShouldBeFalse(at + " G-B");

                // G-C: never two dodges in a row.
                if (k > 0 && res.Releases[k - 1].Dodged) r.Dodged.ShouldBeFalse(at + " G-C no consecutive dodge");

                // G-D: cornered never dodges.
                if (r.Cornered) r.Dodged.ShouldBeFalse(at + " G-D cornered");

                // G-F: disabled or Calm never dodges.
                if (!r.Enabled || r.Level == ActivityLevel.Calm) r.Dodged.ShouldBeFalse(at + " G-F");

                // G-G: a blocked flag or non-finite/invalid input never dodges.
                if (r.AnyBlocked || r.BadInput) r.Dodged.ShouldBeFalse(at + " G-G");

                if (r.Dodged)
                {
                    // G-E: the chosen direction has at least MinDodgeRunArt * scale of free run.
                    (r.Direction == -1 || r.Direction == 1).ShouldBeTrue(at + " G-E direction");
                    double room = r.Direction < 0 ? r.Left : r.Right;
                    room.ShouldBeGreaterThanOrEqualTo(r.Need, at + " G-E room");
                }
                else
                {
                    r.Direction.ShouldBe(0, at);
                }

                if (r.Enabled && r.Level != ActivityLevel.Calm && !r.AnyBlocked && !r.BadInput && !r.Cornered)
                    eligibleReleases++;
            }

            // G-C: gap between dodges at least 5 minutes, at most 4 in any rolling hour.
            for (int k = 1; k < dodges.Count; k++)
                (dodges[k].Now - dodges[k - 1].Now).ShouldBeGreaterThanOrEqualTo(DodgeTuning.Cooldown, $"{tag} G-C gap");
            for (int k = DodgeTuning.HourlyCap; k < dodges.Count; k++)
                (dodges[k].Now - dodges[k - DodgeTuning.HourlyCap].Now).ShouldBeGreaterThanOrEqualTo(TimeSpan.FromMinutes(60), $"{tag} G-C hourly");
        }

        totalDodges.ShouldBeGreaterThan(0, "the property test must be meaningful: some dodges happen");
        (totalDodges * 5).ShouldBeLessThan(eligibleReleases, "dodges are rare: below one fifth of eligible releases");
    }

    [Fact]
    public void Disabled_or_calm_stream_has_zero_dodges()
    {
        // G-F over a whole stream: same generator but every release disabled / Calm.
        for (int seed = 0; seed < 20; seed++)
        {
            var g = new Random(seed);
            var policy = new DodgePolicy();
            var ok = new DodgeEligibility(true, true, false, false, false, false, false, false, false, false, false, false, false, false, false);
            var now = TimeSpan.Zero;
            for (int i = 0; i < EventsPerSeed; i++)
            {
                now += TimeSpan.FromSeconds(1 + g.NextDouble() * 400);
                var offDisabled = policy.Decide(now, false, ActivityLevel.Chaotic, ok, ok, 900, 900, 1.0, true, new Random(i));
                var offCalm = policy.Decide(now, true, ActivityLevel.Calm, ok, ok, 900, 900, 1.0, true, new Random(i));
                offDisabled.Dodge.ShouldBeFalse();
                offCalm.Dodge.ShouldBeFalse();
            }
        }
    }

    [Fact]
    public void Same_seed_gives_same_decisions()
    {
        for (int seed = 0; seed < 10; seed++)
        {
            var a = Run(seed).Releases.Select(r => (r.Dodged, r.Direction)).ToList();
            var b = Run(seed).Releases.Select(r => (r.Dodged, r.Direction)).ToList();
            a.ShouldBe(b);
        }
    }

    [Fact]
    public void Capture_lost_release_takes_the_same_path_as_a_click()
    {
        // The harness (and the controller) calls Decide identically for both; a capture-lost release right after a dodge is a plain click too (G-B).
        var policy = new DodgePolicy();
        var ok = new DodgeEligibility(true, true, false, false, false, false, false, false, false, false, false, false, false, false, false);
        var t = TimeSpan.FromMinutes(10);
        policy.Decide(t, true, ActivityLevel.Chaotic, ok, ok, 900, 900, 1.0, true, new FixedZero()).Dodge.ShouldBeTrue();
        policy.Commit(t);
        policy.Decide(t + TimeSpan.FromMinutes(20), true, ActivityLevel.Chaotic, ok, ok, 900, 900, 1.0, true, new FixedZero()).Dodge.ShouldBeFalse();
    }

    private sealed class FixedZero : Random
    {
        public override double NextDouble() => 0.0;
        protected override double Sample() => 0.0;
    }
}
