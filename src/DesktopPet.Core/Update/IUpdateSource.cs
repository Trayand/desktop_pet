namespace DesktopPet.Core.Update;

public enum UpdateStatus
{
    Idle, NotConfigured, Off, Checking, UpToDate, Downloading, Staged,
    CheckFailedOffline, VerificationFailed, Disabled,
}

/// <summary>An available update. Handle is opaque to Core (the App wrapper stores the real update info).</summary>
public sealed record UpdateOffer(string Version, object Handle);

public interface IUpdateSource
{
    bool IsConfigured { get; }
    Task<UpdateOffer?> CheckAsync(CancellationToken ct);
    Task DownloadAsync(UpdateOffer offer, CancellationToken ct);
    void ApplyOnExit(UpdateOffer offer);
    /// <summary>0.3.1: as above, and start the new version again once it is installed.</summary>
    void ApplyOnExit(UpdateOffer offer, bool restart) => ApplyOnExit(offer);
}

public interface IUpdateControl
{
    UpdateStatus Status { get; }
    string StatusText { get; }
    bool CanCheckNow { get; }
    void RequestCheckNow();
    event Action? Changed;
}
