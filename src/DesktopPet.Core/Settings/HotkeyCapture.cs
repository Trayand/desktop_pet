namespace DesktopPet.Core.Settings;

public enum CaptureStatus { Idle, Waiting, Invalid, Ready, Cancelled }

/// <summary>Pure hotkey capture state machine (D-12). Never registers anything; the host does.</summary>
public sealed class HotkeyCapture
{
    public bool IsActive { get; private set; }
    public CaptureStatus Status { get; private set; } = CaptureStatus.Idle;
    public HotkeyCombo? Candidate { get; private set; }
    public string? Message { get; private set; }

    public void Begin()
    {
        IsActive = true;
        Status = CaptureStatus.Waiting;
        Candidate = null;
        Message = null;
    }

    public CaptureStatus Feed(HotkeyModifiers mods, string? keyName)
    {
        if (!IsActive) return CaptureStatus.Idle;
        if (string.IsNullOrEmpty(keyName)) return Status;
        if (HotkeyCombo.TryCreate(mods, keyName, out var combo, out var reason))
        {
            Candidate = combo;
            Message = null;
            Status = CaptureStatus.Ready;
        }
        else
        {
            Candidate = null;
            Message = reason;
            Status = CaptureStatus.Invalid;
        }
        return Status;
    }

    public void Cancel()
    {
        IsActive = false;
        Status = CaptureStatus.Cancelled;
        Candidate = null;
        Message = null;
    }

    public HotkeyCombo? Accept()
    {
        if (Status != CaptureStatus.Ready || Candidate is null) return null;
        var c = Candidate;
        IsActive = false;
        Status = CaptureStatus.Idle;
        Candidate = null;
        Message = null;
        return c;
    }
}
