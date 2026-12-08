using DesktopPet.Core.Persistence;

namespace DesktopPet.Core.Update;

/// <summary>
/// Thread-safe single in-session writer of SkippedUpdateVersion and LastNotifiedVersion (B1). The save path
/// applies it to every PetStateFile so a stale startup snapshot can never erase these two fields.
/// </summary>
public sealed class UpdateStateOverlay
{
    private readonly object _gate = new();
    private string? _skipped;
    private string? _lastNotified;

    public UpdateStateOverlay(string? skipped, string? lastNotified)
    {
        _skipped = skipped;
        _lastNotified = lastNotified;
    }

    public string? Skipped { get { lock (_gate) return _skipped; } }
    public string? LastNotified { get { lock (_gate) return _lastNotified; } }

    public void SetSkipped(string? version) { lock (_gate) _skipped = version; }
    public void SetLastNotified(string? version) { lock (_gate) _lastNotified = version; }

    public PetStateFile Apply(PetStateFile s)
    {
        lock (_gate) return s with { SkippedUpdateVersion = _skipped, LastNotifiedVersion = _lastNotified };
    }
}
