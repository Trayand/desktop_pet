using DesktopPet.Core;
using DesktopPet.Core.Expression;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class EmotionBiasTests
{
    public static IEnumerable<object[]> AllEmotions() => Enum.GetValues<Emotion>().Select(e => new object[] { e });

    // Walk, Run, Jump, Chase, Look, Sit, Sleep per 09-RESEARCH 1.4 / D-02.
    public static IEnumerable<object[]> Table() => new[]
    {
        new object[] { Emotion.Neutral, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0 },
        new object[] { Emotion.Happy,   1.0, 1.0, 1.2, 1.2, 1.0, 1.0, 1.0 },
        new object[] { Emotion.Sad,     0.6, 0.3, 0.5, 0.5, 0.5, 1.5, 1.0 },
        new object[] { Emotion.Sleepy,  0.7, 0.5, 0.5, 1.0, 0.7, 1.2, 2.0 },
        new object[] { Emotion.Excited, 1.2, 2.0, 1.5, 1.3, 1.0, 0.6, 0.5 },
        new object[] { Emotion.Grumpy,  0.8, 0.8, 0.8, 0.0, 0.5, 1.0, 1.0 },
        new object[] { Emotion.Scared,  0.5, 0.0, 0.0, 0.0, 0.5, 1.0, 1.0 },
        new object[] { Emotion.Curious, 1.0, 1.0, 1.0, 1.5, 2.5, 1.0, 0.8 },
        new object[] { Emotion.Lonely,  1.0, 1.0, 0.8, 2.0, 1.0, 1.5, 0.5 },
    };

    [Theory]
    [MemberData(nameof(Table))]
    public void Neutral_input_yields_the_D02_table(Emotion e, double walk, double run, double jump, double chase, double look, double sit, double sleep)
    {
        var b = EmotionBias.Apply(NeedsBias.Neutral, e);
        (b.WalkMultiplier, b.RunMultiplier, b.JumpMultiplier, b.ChaseMultiplier, b.LookMultiplier, b.SitMultiplier, b.SleepMultiplier)
            .ShouldBe((walk, run, jump, chase, look, sit, sleep));
        b.EatWeight.ShouldBe(0);
        b.GoHomeWeight.ShouldBe(0);
    }

    [Fact]
    public void Table_covers_every_emotion() => Table().Count().ShouldBe(Enum.GetValues<Emotion>().Length);

    [Theory]
    [MemberData(nameof(AllEmotions))]
    public void Napping_zeros_stay_zero(Emotion e)
    {
        var napping = NeedsBias.From(new Needs(70, 70, 70), napping: true, foodAvailable: false, homeReachable: false);
        var b = EmotionBias.Apply(napping, e);
        b.RunMultiplier.ShouldBe(0);
        b.JumpMultiplier.ShouldBe(0);
        b.ChaseMultiplier.ShouldBe(0);
    }

    [Theory]
    [MemberData(nameof(AllEmotions))]
    public void Eat_and_gohome_weights_are_untouched(Emotion e)
    {
        var raw = NeedsBias.Neutral with { EatWeight = 40, GoHomeWeight = 100 };
        var b = EmotionBias.Apply(raw, e);
        b.EatWeight.ShouldBe(40);
        b.GoHomeWeight.ShouldBe(100);
    }

    [Fact]
    public void IdleScale_is_1_5_for_sad_and_1_otherwise()
    {
        foreach (var e in Enum.GetValues<Emotion>())
            EmotionBias.IdleScale(e).ShouldBe(e == Emotion.Sad ? 1.5 : 1.0);
    }

    [Theory]
    [MemberData(nameof(AllEmotions))]
    public void Never_negative_or_nan(Emotion e)
    {
        foreach (var m in new[] { 0.0, 0.5, 1.0, 2.0, 4.0 })
        {
            var raw = new NeedsBias(0, 0, m, m, m, m, m, m, m);
            var b = EmotionBias.Apply(raw, e);
            foreach (var v in new[] { b.SleepMultiplier, b.SitMultiplier, b.WalkMultiplier, b.RunMultiplier, b.JumpMultiplier, b.ChaseMultiplier, b.LookMultiplier })
            {
                double.IsNaN(v).ShouldBeFalse();
                v.ShouldBeGreaterThanOrEqualTo(0);
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllEmotions))]
    public void Composition_is_emotion_then_activity_each_applied_once(Emotion e)
    {
        var raw = new NeedsBias(0, 0, 2, 1.5, 1, 1, 1, 2, 2);
        foreach (var level in Enum.GetValues<ActivityLevel>())
        {
            var p = ActivityProfile.For(level);
            var table = EmotionBias.Apply(NeedsBias.Neutral, e);
            var got = p.Apply(EmotionBias.Apply(raw, e));
            got.WalkMultiplier.ShouldBe(raw.WalkMultiplier * table.WalkMultiplier * p.WalkMultiplier, 1e-12);
            got.RunMultiplier.ShouldBe(raw.RunMultiplier * table.RunMultiplier * p.RunMultiplier, 1e-12);
            got.JumpMultiplier.ShouldBe(raw.JumpMultiplier * table.JumpMultiplier * p.JumpMultiplier, 1e-12);
            got.ChaseMultiplier.ShouldBe(raw.ChaseMultiplier * table.ChaseMultiplier * p.ChaseMultiplier, 1e-12);
            got.LookMultiplier.ShouldBe(raw.LookMultiplier * table.LookMultiplier * p.LookMultiplier, 1e-12);
            got.SitMultiplier.ShouldBe(raw.SitMultiplier * table.SitMultiplier, 1e-12);
            got.SleepMultiplier.ShouldBe(raw.SleepMultiplier * table.SleepMultiplier, 1e-12);
        }
    }

    [Fact]
    public void Selector_always_returns_a_plan_across_emotions_levels_and_nap_states()
    {
        var seed = 1000;
        foreach (var e in Enum.GetValues<Emotion>())
        foreach (var level in Enum.GetValues<ActivityLevel>())
        foreach (var napping in new[] { false, true })
        {
            var raw = NeedsBias.From(new Needs(70, 70, 70), napping, foodAvailable: false, homeReachable: false);
            var bias = ActivityProfile.For(level).Apply(EmotionBias.Apply(raw, e));
            var sel = new BehaviorSelector(new Random(seed++));
            Behavior? prev = null;
            for (var i = 0; i < 500; i++)
            {
                var ctx = new SelectionContext(300, 300, 0, 0, SleepAllowed: true, Previous: prev, Bias: bias,
                    Chase: new ApproachHint(true, 1, 100), LookDirection: 1);
                var plan = sel.Next(ctx);
                Enum.IsDefined(plan.Kind).ShouldBeTrue();
                prev = plan.Kind;
            }
        }
    }

    [Theory]
    [InlineData(Emotion.Grumpy)]
    [InlineData(Emotion.Scared)]
    public void Grumpy_and_scared_never_chase(Emotion e)
    {
        var bias = EmotionBias.Apply(NeedsBias.Neutral, e);
        var sel = new BehaviorSelector(new Random(42));
        Behavior? prev = null;
        for (var i = 0; i < 500; i++)
        {
            var ctx = new SelectionContext(300, 300, 0, 0, SleepAllowed: true, Previous: prev, Bias: bias,
                Chase: new ApproachHint(true, 1, 100), LookDirection: 1);
            var plan = sel.Next(ctx);
            plan.Kind.ShouldNotBe(Behavior.Chase);
            prev = plan.Kind;
        }
    }

    [Fact]
    public void NeedsBias_still_has_the_nine_phase8_constructor_parameters()
    {
        var ctors = typeof(NeedsBias).GetConstructors();
        var primary = ctors.Single(c => c.GetParameters().Length == 9);
        primary.GetParameters().Select(p => p.Name).ShouldBe(new[]
        {
            "EatWeight", "GoHomeWeight", "SleepMultiplier", "SitMultiplier", "WalkMultiplier",
            "RunMultiplier", "JumpMultiplier", "ChaseMultiplier", "LookMultiplier",
        });
        typeof(NeedsBias).GetProperties().Count(p => p.PropertyType == typeof(double)).ShouldBe(9);
    }
}
