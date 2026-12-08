using DesktopPet.Core;

namespace DesktopPet.Core.Tests.Support;

/// <summary>
/// Shared Phase 8 resting wake-count scenario (plan 09-07 Task 1; reused by 09-12 with the optional expressive deadlines).
/// A restOnly PetAgent (selector Random(12345), agent Random(13345) via PetAgentTests.Make, one floor surface, scale 1)
/// runs for <see cref="Seconds"/> simulated seconds on a fake clock. At each wake the Phase 8 default-branch LoopInputs
/// shape is built (Moving from the agent view, UntilFrameChange from a fixed idle clip, UntilBehaviourEnd from the agent,
/// a fixed revalidate cadence, nothing else), LoopPlanner.Decide picks the wait, the clock advances by it and the agent
/// is ticked with that dt. A null wait stops the run. Constants (documented, fixed):
///   Seconds = 600; FramePeriod = 0.4 s (idle clip frame, loops, anchored at View.AnimStart);
///   RevalidatePeriod = 5 s (UntilRevalidatePass resets at each wake at or after its deadline).
/// </summary>
internal static class RestingWakeScenario
{
    public const double Seconds = 600, FramePeriod = 0.4, RevalidatePeriod = 5.0;

    /// <param name="extraDeadlines">09-12 hook: optional extra LoopInputs fields (default none = Phase 8 shape).</param>
    public static int CountWakes(Func<PetAgent, double, LoopInputs, LoopInputs>? extraDeadlines = null,
        Action<PetAgent>? configure = null)
    {
        var sim = PhysicsStepTests.Sim(PetAgentTests.Single(), 1);
        sim.Place(960, 1032);
        var agent = new PetAgent(sim, new BehaviorSelector(new Random(12345)), new Random(13345), restOnly: true);
        configure?.Invoke(agent);
        var now = 0.0;
        var nextRevalidate = RevalidatePeriod;
        var wakes = 0;
        while (now < Seconds)
        {
            wakes++;
            var view = agent.View;
            TimeSpan? untilFrame = null;
            if (!view.Moving)
            {
                var elapsed = Math.Max(0, now - view.AnimStart.TotalSeconds);
                untilFrame = TimeSpan.FromSeconds(FramePeriod - (elapsed % FramePeriod));
            }
            var untilReval = TimeSpan.FromSeconds(Math.Max(0, nextRevalidate - now));
            var inputs = new LoopInputs(view.Moving, untilFrame, agent.UntilBehaviourEnd, untilReval, null, false, false);
            if (extraDeadlines is not null) inputs = extraDeadlines(agent, now, inputs);
            var wait = LoopPlanner.Decide(inputs);
            if (wait is not { } w) break;
            var dt = w.TotalSeconds;
            if (dt <= 0) dt = 0.001; // a due deadline still advances the fake clock
            now += dt;
            agent.Tick(dt);
            if (now >= nextRevalidate) nextRevalidate = now + RevalidatePeriod;
        }
        return wakes;
    }
}
