namespace DesktopPet.Core;

/// <summary>
/// ADR 0023: flying, one goal-directed motion state for the winged pets (Taskbar and windows only). No gravity and no floor or
/// window-top collision: the pet moves in a straight line to its goal, so it passes up through a window top from below and down
/// past one. It never leaves the work-area union.
/// </summary>
public sealed partial class PetSimulation
{
    private (double Cx, double FeetY)? _flight;
    private double _flightSpeedArt;

    /// <summary>The goal (feet centre) of the running flight; null when not flying.</summary>
    public (double Cx, double FeetY)? FlightGoal => _flight;

    /// <summary>Starts a flight from the floor or mid-air. Refused on the whole desktop, while held, frozen or climbing, or for bad input.</summary>
    public bool BeginFlight(double goalCx, double goalFeetY, double speedArt)
    {
        if (Mode == MovementMode.FreeRoam || State is not (MotionState.Grounded or MotionState.Airborne)) return false;
        if (!double.IsFinite(goalCx) || !double.IsFinite(goalFeetY) || !double.IsFinite(speedArt) || speedArt <= 0) return false;
        State = MotionState.Flying;
        Thrown = false;
        Wall = null;
        _walkArt = 0;
        _bounces = 0;
        _jumpFlight = false;
        _flight = (goalCx, goalFeetY);
        _flightSpeedArt = speedArt * SpeedScale;
        return true;
    }

    /// <summary>Moves the goal of a running flight; ignored otherwise.</summary>
    public void RetargetFlight(double cx, double feetY)
    {
        if (State == MotionState.Flying && double.IsFinite(cx) && double.IsFinite(feetY)) _flight = (cx, feetY);
    }

    /// <summary>Stops flying where the pet is: it is airborne with no velocity.</summary>
    public void EndFlight()
    {
        if (State != MotionState.Flying) return;
        State = MotionState.Airborne;
        Vx = 0;
        Vy = 0;
        _flight = null;
    }

    private void FlyStep(double h, ref SimEvents ev)
    {
        if (_flight is not { } goal) { EndFlight(); State = MotionState.Airborne; return; }
        var dx = goal.Cx - Cx;
        var dy = goal.FeetY - FeetY;
        var dist = Math.Sqrt(dx * dx + dy * dy);
        var speed = _flightSpeedArt * Scale;
        var arrive = dist <= speed * h || dist < 1e-6;
        var nx = arrive ? goal.Cx : Cx + dx / dist * speed * h;
        var ny = arrive ? goal.FeetY : FeetY + dy / dist * speed * h;
        if (!BodyCovered(nx, ny))
        {
            EndFlight();
            ev |= SimEvents.HitWall;
            return;
        }
        Cx = nx;
        FeetY = ny;
        if (!arrive)
        {
            Vx = dx / dist * speed;
            Vy = dy / dist * speed;
            return;
        }
        Vx = 0;
        Vy = 0;
        _flight = null;
        ev |= SimEvents.FlightArrived;
        State = SupportFloor() is not null ? MotionState.Grounded : MotionState.Airborne;
    }
}
