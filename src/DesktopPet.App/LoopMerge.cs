using DesktopPet.Core.Multi;
using DesktopPet.Platform.Windows;

namespace DesktopPet.App;

/// <summary>
/// D-22 / D-38: the one adapter between the pure LoopDeadlineMerge and the one LoopHost. Only the coordinator creates it; every pet
/// talks to its own LoopSlot, never to the host. The single real host call is in the constructor lambda.
/// </summary>
internal sealed class LoopMerge
{
    private readonly LoopHost _host;
    private readonly LoopDeadlineMerge _merge;

    internal LoopMerge(LoopHost host, Func<TimeSpan> clock)
    {
        _host = host;
        _merge = new LoopDeadlineMerge(wait => _host.Schedule(wait), clock);
    }

    /// <summary>The merged wait last sent to the host (what the tick-gap backstop and diagnostics read).</summary>
    internal TimeSpan? LastRequested => _merge.LastRequested;

    internal LoopSlot CreateSlot() => new(_merge.CreateSlot());

    internal void ScheduleBatch(IReadOnlyList<(LoopDeadlineMerge.Slot Slot, Action Schedule)> items, Action<Exception> onFailure, TimeSpan retryWait)
        => _merge.ScheduleBatch(items, onFailure, retryWait);
}

/// <summary>A pet's loop request slot: the only loop surface a PetInstance sees (no Wake, no host type).</summary>
internal sealed class LoopSlot
{
    internal LoopSlot(LoopDeadlineMerge.Slot inner) => Inner = inner;

    internal LoopDeadlineMerge.Slot Inner { get; }

    public void Schedule(TimeSpan? wait) => Inner.Schedule(wait);

    public void Release() => Inner.Release();
}
