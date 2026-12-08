namespace DesktopPet.Core;

public enum GateTransition { None, Hide, Show }

/// <summary>
/// Idempotent hide/show gate for fullscreen safety (D-04). Only a change of state reports a transition.
/// No timer and no clock: a hidden controller feeds no deadlines.
/// </summary>
public sealed class FullscreenGate
{
    public bool IsHidden { get; private set; }

    public GateTransition Update(bool shouldHide)
    {
        if (shouldHide == IsHidden) return GateTransition.None;
        IsHidden = shouldHide;
        return shouldHide ? GateTransition.Hide : GateTransition.Show;
    }

    public void Reset() => IsHidden = false;
}
