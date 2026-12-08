namespace DesktopPet.Core.Prank;

/// <summary>
/// W-11 bounded fallback for a stuck disconnect-originated lock. Pure: monotonic inputs, no clock, no logging.
/// WTS codes: 0x1/0x3 connect, 0x2/0x4 disconnect, 0x5 logon, 0x7 console lock, 0x8 unlock.
/// Connect codes alone never clear anything; only 10 minutes after the first connect with no 0x8 does
/// <see cref="ShouldClear"/> fire, and only for a disconnect lock (never a console lock or display-off).
/// </summary>
public sealed class DisconnectLockFallback
{
    public static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);

    private bool _armed;
    private bool _consoleLock;
    private TimeSpan? _connectAt;

    public void NoteCode(int code, TimeSpan now)
    {
        switch (code)
        {
            case 0x2:
            case 0x4:
                if (!_consoleLock) { _armed = true; _connectAt = null; }
                break;
            case 0x1:
            case 0x3:
                if (_armed && _connectAt is null) _connectAt = now;
                break;
            case 0x7:
                _consoleLock = true; Disarm();
                break;
            case 0x8:
                _consoleLock = false; Disarm();
                break;
            case 0x5:
                Disarm();
                break;
        }
    }

    public bool ShouldClear(TimeSpan now)
    {
        if (!_armed || _connectAt is not { } c || now - c < Timeout) return false;
        Disarm();
        return true;
    }

    public TimeSpan? Deadline => _armed && _connectAt is { } c ? c + Timeout : null;

    public void Reset() { _consoleLock = false; Disarm(); }

    private void Disarm() { _armed = false; _connectAt = null; }
}
