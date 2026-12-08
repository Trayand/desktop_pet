using DesktopPet.Core.Multi;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class PetInteractionTests
{
    private static PetSnapshot S(int id, double x = 0, double y = 0, bool visible = true, bool held = false,
        bool chasing = false, bool asleep = false) =>
        new(id, x, y, 70, visible, held, asleep, false, chasing);

    private static readonly TimeSpan T = TimeSpan.FromMinutes(10);

    [Fact]
    public void Pick_null_when_disabled_cooling_down_or_too_few_pets()
    {
        var two = new[] { S(0), S(1, 100) };
        ChasePairPlanner.Pick(two, false, T, null).ShouldBeNull();
        ChasePairPlanner.Pick(two, true, T, T - TimeSpan.FromSeconds(CursorFollow.ChaseCooldownSeconds - 1)).ShouldBeNull();
        ChasePairPlanner.Pick(new[] { S(0) }, true, T, null).ShouldBeNull();
        ChasePairPlanner.Pick(new[] { S(0), S(1, visible: false) }, true, T, null).ShouldBeNull();
        ChasePairPlanner.Pick(new[] { S(0), S(1, held: true) }, true, T, null).ShouldBeNull();
        ChasePairPlanner.Pick(new[] { S(0), S(1, asleep: true) }, true, T, null).ShouldBeNull();
    }

    [Fact]
    public void Pick_returns_lowest_id_chaser_and_nearest_other_target()
    {
        var pets = new[] { S(2, 10), S(0, 0), S(1, 500) };
        var p = ChasePairPlanner.Pick(pets, true, T, T - TimeSpan.FromSeconds(CursorFollow.ChaseCooldownSeconds))!.Value;
        p.Chaser.ShouldBe(0);
        p.Target.ShouldBe(2);
        ChasePairPlanner.Pick(pets, true, T, null)!.Value.Target.ShouldBe(2);
    }

    [Fact]
    public void Pick_never_pairs_a_pet_with_itself_and_non_finite_positions_are_ineligible()
    {
        for (int n = 2; n <= 5; n++)
        {
            var pets = Enumerable.Range(0, n).Select(i => S(i, i * 7)).ToArray();
            var p = ChasePairPlanner.Pick(pets, true, T, null)!.Value;
            p.Chaser.ShouldNotBe(p.Target);
        }
        ChasePairPlanner.Pick(new[] { S(0, double.NaN), S(1, 5) }, true, T, null).ShouldBeNull();
        ChasePairPlanner.Pick(new[] { S(0, 1), S(1, double.PositiveInfinity) }, true, T, null).ShouldBeNull();
    }

    [Fact]
    public void Api_exposes_no_collision_push_or_speech_members()
    {
        var names = typeof(ChasePairPlanner).GetMembers().Select(m => m.Name.ToLowerInvariant()).ToArray();
        names.ShouldNotContain(n => n.Contains("collide") || n.Contains("collision") || n.Contains("push") || n.Contains("speech") || n.Contains("speak") || n.Contains("food"));
        ChasePairPlanner.PlayRestSeconds.ShouldBe(6);
    }

    [Fact]
    public void Cursor_chasing_pets_are_never_chaser_or_target_and_helpers_match_the_agent()
    {
        ChasePairPlanner.Pick(new[] { S(0, chasing: true), S(1, 5) }, true, T, null).ShouldBeNull();
        var p = ChasePairPlanner.Pick(new[] { S(0, chasing: true), S(1, 5), S(2, 50), S(3, 5, chasing: true) }, true, T, null)!.Value;
        p.ShouldBe((1, 2));
        ChasePairPlanner.TargetFor(120).ShouldBe(new CursorTarget(120, true, null, false));
        foreach (var scale in new[] { 1.0, 2.0 })
        {
            double d = CursorFollow.StopShortArt * scale;
            ChasePairPlanner.Arrived(0, d, scale).ShouldBeTrue();
            ChasePairPlanner.Arrived(0, -d, scale).ShouldBeTrue();
            ChasePairPlanner.Arrived(0, d + 1, scale).ShouldBeFalse();
        }
    }
}
