namespace DesktopPet.Core;

public enum LadderEvent { None, Yawn, Drowsy, Nap }

/// <summary>
/// FEEL-02 (D-03, D-05): idle stages Yawn, Drowsy, Nap with Activity scaling. Pure: idle ms and flags are arguments.
/// Each stage fires once per idle stretch; blocked samples never fire or consume a stage; a skipped lower stage is
/// not replayed after a higher one. Keeps only the previous idle sample and four booleans.
/// </summary>
public sealed class IdleLadder
{
    public const uint YawnAtMs = 60000;
    public const uint DrowsyAtMs = 120000;
    public const uint CalmDrowsyAtMs = 180000;

    private uint _prev;
    private bool _yawned, _drowsied, _napped;

    public static uint NapAfterMs(ActivityLevel level) => level == ActivityLevel.Calm ? 300000u : 180000u;

    /// <summary>True from the Drowsy event until the stretch ends or <see cref="Reset"/>.</summary>
    public bool Drowsy { get; private set; }

    public LadderEvent Update(uint idleMs, ActivityLevel level, bool blocked)
    {
        if (idleMs < _prev) Reset();
        _prev = idleMs;
        if (blocked) return LadderEvent.None;

        var calm = level == ActivityLevel.Calm;
        var drowsyAt = calm ? CalmDrowsyAtMs : DrowsyAtMs;

        if (!_napped && idleMs >= NapAfterMs(level))
        {
            _napped = _drowsied = _yawned = true;
            return LadderEvent.Nap;
        }
        if (!_drowsied && idleMs >= drowsyAt)
        {
            _drowsied = _yawned = true;
            Drowsy = true;
            return LadderEvent.Drowsy;
        }
        if (!calm && !_yawned && idleMs >= YawnAtMs)
        {
            _yawned = true;
            return LadderEvent.Yawn;
        }
        return LadderEvent.None;
    }

    public void Reset()
    {
        _prev = 0;
        _yawned = _drowsied = _napped = false;
        Drowsy = false;
    }
}
