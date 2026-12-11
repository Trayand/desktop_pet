using DesktopPet.Core;
using DesktopPet.Core.Prank;

namespace DesktopPet.App;

/// <summary>
/// The pet port of the cursor prank. The actor is chosen once, when the walk starts (the same picker as the other prank inputs),
/// and kept until the prank ends; a pet removed from the roster reads as gone, which ends the prank.
/// </summary>
public sealed partial class PetController
{
    private sealed class CursorPrankPet : IPrankPet
    {
        private readonly PetController _c;
        private PetInstance? _pet;

        public CursorPrankPet(PetController c) => _c = c;

        private PetInstance? Live => _pet is { } p && _c._pets.Contains(p) ? p : null;

        public bool TryApproach(PxPoint cursor)
        {
            _pet = null;
            var p = _c.PrankActorPet();
            if (!p.TryBeginCursorPrank(cursor)) return false;
            _pet = p;
            return true;
        }

        public PrankPetState State => Live?.Agent.CursorPrank switch
        {
            CursorPrankStage.Approach or CursorPrankStage.Jump or CursorPrankStage.Wait => PrankPetState.Approaching,
            CursorPrankStage.Carry or CursorPrankStage.CarryAir => PrankPetState.Carrying,
            CursorPrankStage.Done => PrankPetState.Done,
            _ => PrankPetState.Gone,
        };

        public PrankMouth? Mouth => Live?.PrankMouthNow();

        public void BeginCarry() => Live?.OnCursorPrankCarry();

        public void End(CursorReleaseReason reason, bool carried)
        {
            var p = Live;
            _pet = null;
            p?.OnCursorPrankEnd(carried && reason is CursorReleaseReason.Dropped or CursorReleaseReason.Cap);
        }
    }
}
