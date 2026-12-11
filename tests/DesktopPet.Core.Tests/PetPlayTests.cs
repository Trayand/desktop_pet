using DesktopPet.Core.Multi;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>"Pets play together": the pure planner (gates, pair cooldown, proximity, Calm, species), the per-interaction state
/// machines, bowl sharing and the claim partner.</summary>
public class PetPlayTests
{
    private static PetPlayGates Gates(ActivityLevel level = ActivityLevel.Chaotic, MovementMode mode = MovementMode.Platform,
        bool on = true, bool expressive = true, bool suppressed = false, bool chase = true) =>
        new(on, expressive, suppressed, chase, level, mode);

    private static PlayPet Pet(int id, double x, HouseGuest s = HouseGuest.Cat, double feet = 1032, bool idle = true,
        bool asleep = false, bool sleepy = false) => new(id, s, x, feet, 1, idle, asleep, sleepy);

    private static TimeSpan T(double s) => TimeSpan.FromSeconds(s);

    /// <summary>Evaluates every EvalInterval from <paramref name="from"/> until a pick or the limit; returns the pick and its time.</summary>
    private static (PlayPick? Pick, TimeSpan At) FirstPick(PetPlayPlanner p, IReadOnlyList<PlayPet> pets, PetPlayGates g, double from = 0, int tries = 400)
    {
        var t = T(from);
        for (var i = 0; i < tries; i++, t += PetPlayPlanner.EvalInterval)
            if (p.Evaluate(pets, g, t) is { } pick) return (pick, t);
        return (null, t);
    }

    // ---------------------------------------------------------------- planner gates

    [Fact]
    public void Nothing_starts_with_the_switch_off_expressive_off_suppressed_or_one_pet()
    {
        var two = new[] { Pet(0, 500), Pet(1, 600) };
        foreach (var g in new[] { Gates(on: false), Gates(expressive: false), Gates(suppressed: true) })
            FirstPick(new PetPlayPlanner(new Random(1)), two, g).Pick.ShouldBeNull();
        FirstPick(new PetPlayPlanner(new Random(1)), new[] { Pet(0, 500) }, Gates()).Pick.ShouldBeNull();
        FirstPick(new PetPlayPlanner(new Random(1)), Array.Empty<PlayPet>(), Gates()).Pick.ShouldBeNull();
    }

    [Fact]
    public void Two_idle_pets_close_together_start_playing_and_the_pick_names_both()
    {
        var pets = new[] { Pet(0, 500), Pet(1, 600) };
        var (pick, _) = FirstPick(new PetPlayPlanner(new Random(7)), pets, Gates());
        pick.ShouldNotBeNull();
        new[] { pick!.Value.A, pick.Value.B }.OrderBy(i => i).ShouldBe(new[] { 0, 1 });
    }

    [Fact]
    public void A_busy_pet_never_plays_awake_games()
    {
        var pets = new[] { Pet(0, 500), Pet(1, 600, idle: false) };
        FirstPick(new PetPlayPlanner(new Random(3)), pets, Gates()).Pick.ShouldBeNull();
    }

    [Fact]
    public void Evaluations_are_at_most_every_eval_interval()
    {
        for (var seed = 0; seed < 40; seed++)
        {
            var p = new PetPlayPlanner(new Random(seed));
            var pets = new[] { Pet(0, 500), Pet(1, 600), Pet(2, 700) };
            p.Evaluate(pets, Gates(), T(100));
            p.Evaluate(pets, Gates(), T(101)).ShouldBeNull();
            p.Evaluate(pets, Gates(), T(102.9)).ShouldBeNull();
            p.Due(T(102.9)).ShouldBeFalse();
            p.Due(T(103)).ShouldBeTrue();
            p.NoteEnded(T(103));
            p.Due(T(110)).ShouldBeFalse(); // the short gap after an interaction
            p.Due(T(123)).ShouldBeTrue();
        }
    }

    [Fact]
    public void A_pair_plays_at_most_once_every_two_minutes()
    {
        var p = new PetPlayPlanner(new Random(11));
        var pets = new[] { Pet(0, 500), Pet(1, 600) };
        var (first, at) = FirstPick(p, pets, Gates());
        first.ShouldNotBeNull();
        p.NoteEnded(at + T(10));
        p.OnCooldown(0, 1, at + T(119)).ShouldBeTrue();
        p.OnCooldown(1, 0, at + T(60)).ShouldBeTrue();
        // Every evaluation inside the two minutes is refused.
        for (var t = at + PetPlayPlanner.EvalInterval; t < at + PetPlayPlanner.PairCooldown; t += PetPlayPlanner.EvalInterval)
            p.Evaluate(pets, Gates(), t).ShouldBeNull();
        p.OnCooldown(0, 1, at + PetPlayPlanner.PairCooldown).ShouldBeFalse();
        FirstPick(p, pets, Gates(), (at + PetPlayPlanner.PairCooldown).TotalSeconds).Pick.ShouldNotBeNull();
    }

    [Fact]
    public void A_third_pet_can_play_with_another_partner_after_the_short_gap()
    {
        var p = new PetPlayPlanner(new Random(5));
        var pets = new[] { Pet(0, 500), Pet(1, 600), Pet(2, 700) };
        var (first, at) = FirstPick(p, pets, Gates());
        first.ShouldNotBeNull();
        p.NoteEnded(at);
        p.Evaluate(pets, Gates(), at + T(10)).ShouldBeNull(); // the short gap after any interaction
        var (second, _) = FirstPick(p, pets, Gates(), (at + PetPlayPlanner.AfterAnyGap).TotalSeconds, 30);
        second.ShouldNotBeNull();
        var k1 = (Math.Min(first!.Value.A, first.Value.B), Math.Max(first.Value.A, first.Value.B));
        var k2 = (Math.Min(second!.Value.A, second.Value.B), Math.Max(second.Value.A, second.Value.B));
        k2.ShouldNotBe(k1);
    }

    [Fact]
    public void Proximity_far_apart_or_on_another_floor_never_plays()
    {
        FirstPick(new PetPlayPlanner(new Random(2)), new[] { Pet(0, 100), Pet(1, 100 + PetPlayPlanner.NearArt + 5) }, Gates()).Pick.ShouldBeNull();
        FirstPick(new PetPlayPlanner(new Random(2)), new[] { Pet(0, 500), Pet(1, 560, feet: 700) }, Gates()).Pick.ShouldBeNull();
        // Whole desktop: the same two pets one above the other are close in 2D.
        FirstPick(new PetPlayPlanner(new Random(2)), new[] { Pet(0, 500, feet: 600), Pet(1, 560, feet: 700) },
            Gates(mode: MovementMode.FreeRoam)).Pick.ShouldNotBeNull();
        PetPlayPlanner.Near(Pet(0, 500, feet: 100), Pet(1, 500, feet: 600), MovementMode.FreeRoam).ShouldBeFalse();
        PetPlayPlanner.Near(Pet(0, double.NaN), Pet(1, 500), MovementMode.Platform).ShouldBeFalse();
    }

    [Fact]
    public void Calm_offers_only_grooming_and_the_cuddle_nap()
    {
        var kinds = new HashSet<PlayKind>();
        for (var seed = 0; seed < 200; seed++)
        {
            var pets = new[] { Pet(0, 500, HouseGuest.Dog), Pet(1, 600, HouseGuest.Dog, sleepy: true), Pet(2, 650, asleep: true, idle: false) };
            if (FirstPick(new PetPlayPlanner(new Random(seed)), pets, Gates(ActivityLevel.Calm)).Pick is { } pick) kinds.Add(pick.Kind);
        }
        kinds.ShouldBe(new[] { PlayKind.Groom, PlayKind.CuddleNap }, ignoreOrder: true);
    }

    [Fact]
    public void Normal_and_chaotic_offer_every_awake_game_and_tag_needs_the_chase_setting()
    {
        var kinds = new HashSet<PlayKind>();
        var noChase = new HashSet<PlayKind>();
        for (var seed = 0; seed < 200; seed++)
        {
            var pets = new[] { Pet(0, 500), Pet(1, 600) };
            if (FirstPick(new PetPlayPlanner(new Random(seed)), pets, Gates(ActivityLevel.Normal)).Pick is { } a) kinds.Add(a.Kind);
            if (FirstPick(new PetPlayPlanner(new Random(seed)), pets, Gates(chase: false)).Pick is { } b) noChase.Add(b.Kind);
        }
        kinds.ShouldBe(new[] { PlayKind.Tag, PlayKind.PlayFight, PlayKind.Groom }, ignoreOrder: true);
        noChase.ShouldNotContain(PlayKind.Tag);
        noChase.ShouldContain(PlayKind.PlayFight);
    }

    [Fact]
    public void A_sleepy_pet_cuddles_up_to_a_sleeping_one()
    {
        var pets = new[] { Pet(0, 500, sleepy: true), Pet(1, 600, asleep: true, idle: false) };
        var (pick, _) = FirstPick(new PetPlayPlanner(new Random(4)), pets, Gates(ActivityLevel.Calm));
        pick.ShouldBe(new PlayPick(PlayKind.CuddleNap, 0, 1));
        // Not sleepy: no cuddle, and a sleeping pet plays nothing else.
        FirstPick(new PetPlayPlanner(new Random(4)), new[] { Pet(0, 500), Pet(1, 600, asleep: true, idle: false) }, Gates()).Pick.ShouldBeNull();
    }

    [Fact]
    public void Species_flavour_dog_starts_play_most_cat_grooms_most_small_pets_are_groomed_most()
    {
        int dogStarts = 0, hamsterStarts = 0, catGrooms = 0, otherGrooms = 0, hamsterGroomed = 0, catGroomed = 0, starts = 0;
        for (var seed = 0; seed < 600; seed++)
        {
            var pets = new[] { Pet(0, 500, HouseGuest.Dog), Pet(1, 600, HouseGuest.Hamster) };
            if (FirstPick(new PetPlayPlanner(new Random(seed)), pets, Gates(ActivityLevel.Normal)).Pick is { Kind: PlayKind.Tag or PlayKind.PlayFight } a)
            {
                if (a.A == 0) dogStarts++; else hamsterStarts++;
            }
            var cats = new[] { Pet(0, 500, HouseGuest.Cat), Pet(1, 600, HouseGuest.Other) };
            if (FirstPick(new PetPlayPlanner(new Random(seed)), cats, Gates(ActivityLevel.Calm)).Pick is { Kind: PlayKind.Groom } g)
            {
                if (g.A == 0) catGrooms++; else otherGrooms++;
            }
            var mixed = new[] { Pet(0, 500, HouseGuest.Hamster), Pet(1, 600, HouseGuest.Cat) };
            if (FirstPick(new PetPlayPlanner(new Random(seed)), mixed, Gates(ActivityLevel.Calm)).Pick is { Kind: PlayKind.Groom } m)
            {
                starts++;
                if (m.B == 0) hamsterGroomed++; else catGroomed++;
            }
        }
        dogStarts.ShouldBeGreaterThan(hamsterStarts * 2);
        catGrooms.ShouldBeGreaterThan(otherGrooms * 2);
        hamsterGroomed.ShouldBeGreaterThan(catGroomed); // a cat grooming a hamster beats a hamster grooming a cat
        starts.ShouldBeGreaterThan(0);
        PetPlayPlanner.Eagerness(HouseGuest.Other).ShouldBe(1.0);
        PetPlayPlanner.GroomerWeight(HouseGuest.Other).ShouldBe(1.0);
        PetPlayPlanner.GroomeeWeight(HouseGuest.Other).ShouldBe(1.0);
    }

    [Fact]
    public void Calm_is_rarer_than_chaotic()
    {
        PetPlayPlanner.BaseChance(ActivityLevel.Calm).ShouldBeLessThan(PetPlayPlanner.BaseChance(ActivityLevel.Normal));
        PetPlayPlanner.BaseChance(ActivityLevel.Normal).ShouldBeLessThan(PetPlayPlanner.BaseChance(ActivityLevel.Chaotic));
    }

    // ---------------------------------------------------------------- sessions

    private static PlayActor Act(int id, double x, bool ready = true, double feet = 1032, bool usable = true, bool asleep = false) =>
        new(id, x, feet, 1, ready, usable, asleep);

    private static PetPlaySession Session(PlayKind kind, MovementMode mode = MovementMode.Platform, HouseGuest sa = HouseGuest.Cat, HouseGuest sb = HouseGuest.Cat) =>
        new(new PlayPick(kind, 0, 1), mode, new Random(9), sa, sb);

    [Fact]
    public void Tag_chases_touches_swaps_roles_twice_then_both_rest_facing_each_other()
    {
        var s = Session(PlayKind.Tag);
        var step = s.Update(Act(0, 400), Act(1, 600), T(0));
        step.ForA.Kind.ShouldBe(PlayOrderKind.MoveTo);
        step.ForA.Run.ShouldBeTrue();
        step.ForA.X.ShouldBe(600 - PetPlaySession.TagStopArt); // stops just short of the runner, on its own side
        step.ForB.Kind.ShouldBe(PlayOrderKind.MoveTo);
        step.ForB.X.ShouldBeGreaterThan(600); // the runner runs away
        s.Chaser.ShouldBe(0);

        // Not touching yet: the chaser keeps following the runner.
        step = s.Update(Act(0, 500, ready: false), Act(1, 700, ready: false), T(1));
        step.ForA.Kind.ShouldBe(PlayOrderKind.MoveTo);
        step.ForA.X.ShouldBe(700 - PetPlaySession.TagStopArt);
        step.Done.ShouldBeFalse();

        // Touch: B is tagged, bounces and becomes the chaser; A runs off.
        step = s.Update(Act(0, 680), Act(1, 700), T(2));
        s.Chases.ShouldBe(1);
        s.Chaser.ShouldBe(1);
        step.ForB.Kind.ShouldBe(PlayOrderKind.Pose);
        step.ForB.Anim.ShouldBe("jump");
        step.ForB.Face.ShouldBe(-1);
        step.ForB.Cue.ShouldBe(PlayCue.Catch);
        step.ForA.Kind.ShouldBe(PlayOrderKind.MoveTo);
        step.ForA.X.ShouldBeLessThan(680);

        // B still bouncing: wait; then B gives chase.
        s.Update(Act(0, 600, ready: false), Act(1, 700, ready: false), T(2.3)).ForB.Kind.ShouldBe(PlayOrderKind.Keep);
        step = s.Update(Act(0, 540), Act(1, 700), T(2.8));
        step.ForB.Kind.ShouldBe(PlayOrderKind.MoveTo);
        step.ForB.X.ShouldBe(540 + PetPlaySession.TagStopArt);

        // Second touch swaps back.
        s.Update(Act(0, 540), Act(1, 560), T(4));
        s.Chases.ShouldBe(2);
        s.Chaser.ShouldBe(0);
        s.Update(Act(0, 540), Act(1, 400), T(6)); // A's bounce ended: it chases
        // Third touch: done, both sit facing each other.
        step = s.Update(Act(0, 420), Act(1, 400), T(7));
        s.Chases.ShouldBe(PetPlaySession.TagChases);
        step.Done.ShouldBeTrue();
        step.ForA.Anim.ShouldBe("sit");
        step.ForA.Face.ShouldBe(-1);
        step.ForB.Anim.ShouldBe("sit");
        step.ForB.Face.ShouldBe(1);
        s.IsDone.ShouldBeTrue();
        s.Update(Act(0, 420), Act(1, 400), T(8)).ShouldBe(PlayStep.End);
    }

    [Fact]
    public void Tag_gives_up_and_rests_when_a_chase_takes_too_long()
    {
        var s = Session(PlayKind.Tag);
        s.Update(Act(0, 400), Act(1, 600), T(0));
        var step = s.Update(Act(0, 400, ready: false), Act(1, 900), T(PetPlaySession.TagRoundSeconds + 0.1));
        step.Done.ShouldBeTrue();
        step.ForA.Anim.ShouldBe("sit");
    }

    [Fact]
    public void Tag_works_in_two_dimensions_on_the_whole_desktop()
    {
        var s = Session(PlayKind.Tag, MovementMode.FreeRoam);
        var step = s.Update(Act(0, 500, feet: 300), Act(1, 500, feet: 700), T(0));
        step.ForA.FeetY.ShouldBe(700); // chase goes up or down too
        s.Distance(Act(0, 0, feet: 0), Act(1, 30, feet: 40)).ShouldBe(50);
        s.Update(Act(0, 500, feet: 680), Act(1, 500, feet: 700), T(1));
        s.Chases.ShouldBe(1); // a 2D touch
    }

    [Fact]
    public void Any_pet_that_stops_being_usable_ends_the_session()
    {
        foreach (var kind in Enum.GetValues<PlayKind>())
        {
            var s = Session(kind);
            s.Update(Act(0, 400), Act(1, 600, asleep: true), T(0));
            s.Update(Act(0, 400), Act(1, 600, usable: false, asleep: true), T(1)).ShouldBe(PlayStep.End);
            s.IsDone.ShouldBeTrue();
        }
        Session(PlayKind.Groom).Update(Act(0, double.NaN), Act(1, 600), T(0)).Done.ShouldBeTrue();
        Session(PlayKind.Groom).Update(Act(5, 400), Act(1, 600), T(0)).Done.ShouldBeTrue(); // wrong pet
    }

    [Fact]
    public void Play_fight_meets_in_the_middle_wiggles_bounces_and_both_run_apart()
    {
        var s = Session(PlayKind.PlayFight);
        var step = s.Update(Act(0, 400), Act(1, 600), T(0));
        step.ForA.X.ShouldBe(500 - PetPlaySession.MeetGapArt);
        step.ForB.X.ShouldBe(500 + PetPlaySession.MeetGapArt);
        step.ForA.Cue.ShouldBe(PlayCue.Excited);
        s.Update(Act(0, 450, ready: false), Act(1, 550, ready: false), T(1)).ForA.Kind.ShouldBe(PlayOrderKind.Keep);
        var anims = new List<string>();
        var t = 2.0;
        step = s.Update(Act(0, 478), Act(1, 522), T(t));
        while (!step.Done)
        {
            step.ForA.Kind.ShouldBe(PlayOrderKind.Pose);
            step.ForA.Face.ShouldBe(1);
            step.ForB.Face.ShouldBe(-1);
            step.ForA.Anim.ShouldBe(step.ForB.Anim);
            anims.Add(step.ForA.Anim);
            s.Update(Act(0, 478, ready: false), Act(1, 522, ready: false), T(t += 0.2)).ForA.Kind.ShouldBe(PlayOrderKind.Keep);
            step = s.Update(Act(0, 478), Act(1, 522), T(t += 2));
        }
        anims.ShouldBe(PetPlaySession.FightBeats.Select(b => b.Anim));
        anims.ShouldContain("struggle");
        anims.ShouldContain("jump");
        step.ForA.Kind.ShouldBe(PlayOrderKind.MoveTo);
        step.ForB.Kind.ShouldBe(PlayOrderKind.MoveTo);
        step.ForA.Run.ShouldBeTrue();
        step.ForA.X.ShouldBeLessThan(478);
        step.ForB.X.ShouldBeGreaterThan(522);
    }

    [Fact]
    public void The_goose_wins_play_fights_and_stays_while_the_other_runs()
    {
        PetPlaySession.FightWinner(0, HouseGuest.Goose, 1, HouseGuest.Dog).ShouldBe(0);
        PetPlaySession.FightWinner(0, HouseGuest.Cat, 1, HouseGuest.Goose).ShouldBe(1);
        PetPlaySession.FightWinner(0, HouseGuest.Goose, 1, HouseGuest.Goose).ShouldBeNull();
        PetPlaySession.FightWinner(0, HouseGuest.Other, 1, HouseGuest.Cat).ShouldBeNull();

        var s = Session(PlayKind.PlayFight, sa: HouseGuest.Dog, sb: HouseGuest.Goose);
        s.Update(Act(0, 400), Act(1, 600), T(0));
        var step = s.Update(Act(0, 478), Act(1, 522), T(1));
        var t = 1.0;
        while (!step.Done) step = s.Update(Act(0, 478), Act(1, 522), T(t += 3));
        step.ForB.Kind.ShouldBe(PlayOrderKind.Pose);
        step.ForB.Anim.ShouldBe("happy");
        step.ForA.Kind.ShouldBe(PlayOrderKind.MoveTo);
        step.ForA.Run.ShouldBeTrue();
    }

    [Fact]
    public void Play_fight_gives_up_quietly_when_the_pets_cannot_meet()
    {
        var s = Session(PlayKind.PlayFight);
        s.Update(Act(0, 100), Act(1, 600), T(0));
        s.Update(Act(0, 150), Act(1, 590), T(1)).Done.ShouldBeTrue(); // both stopped far apart (a wall)
        var s2 = Session(PlayKind.PlayFight);
        s2.Update(Act(0, 100), Act(1, 600), T(0));
        s2.Update(Act(0, 150, ready: false), Act(1, 590, ready: false), T(PetPlaySession.ApproachSeconds + 1)).Done.ShouldBeTrue();
    }

    [Fact]
    public void Grooming_walks_up_licks_twice_and_the_groomed_pet_looks_happy()
    {
        var s = Session(PlayKind.Groom);
        var step = s.Update(Act(0, 300), Act(1, 600), T(0));
        step.ForA.Kind.ShouldBe(PlayOrderKind.MoveTo);
        step.ForA.Run.ShouldBeFalse();
        step.ForA.X.ShouldBe(600 - PetPlaySession.GroomGapArt);
        step.ForB.Anim.ShouldBe("sit");
        step.ForB.Face.ShouldBe(-1); // waits facing the groomer
        s.Update(Act(0, 450, ready: false), Act(1, 600, ready: false), T(2)).ForA.Kind.ShouldBe(PlayOrderKind.Keep);
        step = s.Update(Act(0, 570), Act(1, 600, ready: false), T(4));
        step.ForA.Anim.ShouldBe("eat");
        step.ForA.Face.ShouldBe(1);
        step.ForB.Anim.ShouldBe("happy");
        step.ForB.Cue.ShouldBe(PlayCue.Heart);
        s.Update(Act(0, 570, ready: false), Act(1, 600, ready: false), T(5)).Done.ShouldBeFalse();
        step = s.Update(Act(0, 570), Act(1, 600), T(7));
        step.Done.ShouldBeTrue();
        step.ForA.Anim.ShouldBe("eat");
        step.ForB.Anim.ShouldBe("happy");
    }

    [Fact]
    public void Cuddle_nap_lies_down_beside_the_sleeper_and_both_nap_facing_each_other()
    {
        var s = Session(PlayKind.CuddleNap);
        var step = s.Update(Act(0, 800), Act(1, 600, asleep: true), T(0));
        step.ForA.X.ShouldBe(600 + PetPlaySession.CuddleGapArt);
        step.ForB.Kind.ShouldBe(PlayOrderKind.Keep); // the sleeper is not disturbed
        step = s.Update(Act(0, 630), Act(1, 600, asleep: true), T(3));
        step.Done.ShouldBeTrue();
        step.ForA.Kind.ShouldBe(PlayOrderKind.Nap);
        step.ForA.Face.ShouldBe(-1);
        step.ForB.Kind.ShouldBe(PlayOrderKind.Nap);
        step.ForB.Face.ShouldBe(1);
        step.ForA.Seconds.ShouldBeInRange(PetPlaySession.CuddleNapMinSeconds, PetPlaySession.CuddleNapMaxSeconds);
        step.ForB.Seconds.ShouldBe(step.ForA.Seconds);
        step.ForA.Cue.ShouldBe(PlayCue.Zz);
    }

    [Fact]
    public void Cuddle_nap_is_dropped_when_the_sleeper_wakes()
    {
        var s = Session(PlayKind.CuddleNap);
        s.Update(Act(0, 800), Act(1, 600, asleep: true), T(0));
        s.Update(Act(0, 700, ready: false), Act(1, 600, asleep: false), T(1)).ShouldBe(PlayStep.End);
    }

    [Fact]
    public void Whole_desktop_approach_goes_to_the_partners_height()
    {
        var s = Session(PlayKind.Groom, MovementMode.FreeRoam);
        var step = s.Update(Act(0, 300, feet: 200), Act(1, 600, feet: 800), T(0));
        step.ForA.FeetY.ShouldBe(800);
        var t = Session(PlayKind.Groom);
        t.Update(Act(0, 300, feet: 1032), Act(1, 600, feet: 1032), T(0)).ForA.FeetY.ShouldBe(1032);
    }

    // ---------------------------------------------------------------- bowl sharing

    private static PetSnapshot Snap(int id, double hunger, bool asleep = false, bool held = false) =>
        new(id, 100 * id, 1000, hunger, Visible: true, Held: held, Asleep: asleep, Tired: false);

    private static HouseGuest Cats(int id) => HouseGuest.Cat;

    [Fact]
    public void A_second_hungry_pet_shares_the_bowl()
    {
        var pets = new[] { Snap(0, 10), Snap(1, 20), Snap(2, 30) };
        BowlShare.PickPartner(pets, 0, Cats, false, null).ShouldBe(1); // the next hungriest
        BowlShare.PickPartner(pets, 0, Cats, false, 2).ShouldBe(2);    // the current partner is kept
        BowlShare.PickPartner(pets, null, Cats, false, null).ShouldBeNull();
        BowlShare.PickPartner(new[] { Snap(0, 10), Snap(1, 60) }, 0, Cats, false, null).ShouldBeNull(); // not hungry
        BowlShare.PickPartner(new[] { Snap(0, 10), Snap(1, 20, asleep: true) }, 0, Cats, false, null).ShouldBeNull();
        BowlShare.PickPartner(new[] { Snap(0, 10), Snap(1, 20, held: true) }, 0, Cats, false, null).ShouldBeNull();
    }

    [Fact]
    public void The_goose_eats_first_but_still_shares()
    {
        HouseGuest Species(int id) => id == 0 ? HouseGuest.Goose : HouseGuest.Dog;
        var pets = new[] { Snap(0, 10), Snap(1, 20) };
        BowlShare.PickPartner(pets, 0, Species, claimantEating: false, null).ShouldBeNull();
        BowlShare.PickPartner(pets, 0, Species, claimantEating: true, null).ShouldBe(1);
        // A hungry goose waiting beside another claimant is the partner of choice.
        HouseGuest Goose2(int id) => id == 2 ? HouseGuest.Goose : HouseGuest.Cat;
        BowlShare.PickPartner(new[] { Snap(0, 5), Snap(1, 10), Snap(2, 35) }, 0, Goose2, false, null).ShouldBe(2);
    }

    [Fact]
    public void Partner_target_stands_beside_the_claimant_on_the_partners_side()
    {
        var bowl = new PropTarget(1000, 1032, null);
        BowlShare.PartnerTarget(bowl, 700, 800, 40).Cx.ShouldBe(1000 - 36);
        BowlShare.PartnerTarget(bowl, 1300, 1200, 40).Cx.ShouldBe(1000 + 36);
        BowlShare.PartnerTarget(bowl, 700, 800, double.NaN).ShouldBe(bowl);
    }

    [Fact]
    public void Claims_keep_one_claimant_and_one_partner_and_release_both()
    {
        var c = new PropClaims();
        var pets = new[] { Snap(0, 10), Snap(1, 20) };
        c.ClaimBowl(pets).ShouldBe(0);
        c.SetBowlPartner(0);
        c.BowlPartner.ShouldBeNull(); // the claimant is never its own partner
        c.SetBowlPartner(1);
        c.SharesBowl(1).ShouldBeTrue();
        c.HoldsBowl(1).ShouldBeFalse(); // the claim itself is unchanged
        c.Release(1);
        c.BowlPartner.ShouldBeNull();
        c.SetBowlPartner(1);
        c.ReleaseHidden(new[] { Snap(0, 10), Snap(1, 20, held: true) });
        c.BowlPartner.ShouldBeNull();
        c.SetBowlPartner(1);
        c.Release(0); // the claimant ate: the partner becomes the claimant at the next claim
        c.SharesBowl(1).ShouldBeFalse();
        c.ClaimBowl(new[] { Snap(1, 20) }).ShouldBe(1);
        c.BowlPartner.ShouldBeNull();
    }
}
