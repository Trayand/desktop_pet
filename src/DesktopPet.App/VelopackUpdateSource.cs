using DesktopPet.Core.Update;
using Velopack;

namespace DesktopPet.App;

/// <summary>
/// The only place that talks to the updater library (D-18). The release page URL is a compile-time constant;
/// no setting or Release-build environment variable can point it elsewhere. Names resolved in 08-VELOPACK-API.md.
/// </summary>
internal sealed class VelopackUpdateSource : IUpdateSource
{
    // TODO(owner): replace with the real release page before shipping. While it holds the placeholder,
    // IsConfigured is false and no update manager is created, so no network call is made.
    private const string RepoUrl = "https://github.com/Trayand/desktop_pet";

    private readonly string? _localDirectory = ResolveLocalDirectory();
    private UpdateManager? _manager;

    private static bool RepoConfigured =>
        RepoUrl.StartsWith("https://github.com/", StringComparison.Ordinal) && !RepoUrl.Contains("TODO", StringComparison.Ordinal);

    public bool IsConfigured => _localDirectory is not null || RepoConfigured;

    public async Task<UpdateOffer?> CheckAsync(CancellationToken ct)
    {
        if (!IsConfigured) return null;
        ct.ThrowIfCancellationRequested();
        // NotInstalledException (portable or dev run) surfaces to UpdateFailure.Classify; not caught here.
        var info = await GetManager().CheckForUpdatesAsync().ConfigureAwait(false);
        if (info is null || info.IsDowngrade) return null;
        return new UpdateOffer(info.TargetFullRelease.Version.ToString(), info);
    }

    public async Task DownloadAsync(UpdateOffer offer, CancellationToken ct)
    {
        await GetManager().DownloadUpdatesAsync(AsInfo(offer), null, ct).ConfigureAwait(false);
    }

    public void ApplyOnExit(UpdateOffer offer) => ApplyOnExit(offer, restart: false);

    public void ApplyOnExit(UpdateOffer offer, bool restart)
    {
        // D-04: apply silently when the app exits; relaunch only when the user picked "Restart to update".
        GetManager().WaitExitThenApplyUpdates(AsInfo(offer).TargetFullRelease, silent: true, restart: restart);
    }

    private static UpdateInfo AsInfo(UpdateOffer offer) =>
        offer.Handle as UpdateInfo ?? throw new ArgumentException("Offer was not created by this source.", nameof(offer));

    private UpdateManager GetManager()
    {
        if (_manager is not null) return _manager;
        if (!IsConfigured) throw new InvalidOperationException("Update source is not configured.");
        var options = new UpdateOptions { AllowVersionDowngrade = false };
        _manager = _localDirectory is not null
            ? new UpdateManager(new Velopack.Sources.SimpleFileSource(new DirectoryInfo(_localDirectory)), options)
            : new UpdateManager(new Velopack.Sources.GithubSource(RepoUrl, null, false), options);
        return _manager;
    }

    /// <summary>Accepts only an absolute, existing local directory; rejects web addresses and UNC paths.</summary>
    internal static string? AcceptLocalDirectory(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (value.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return null;
        if (value.StartsWith(@"\\", StringComparison.Ordinal) || value.StartsWith("//", StringComparison.Ordinal)) return null;
        if (!Path.IsPathFullyQualified(value) || !Directory.Exists(value)) return null;
        return Path.GetFullPath(value);
    }

    private static string? ResolveLocalDirectory()
    {
#if DEBUG
        return AcceptLocalDirectory(Environment.GetEnvironmentVariable("DESKTOPPET_UPDATE_SOURCE"));
#else
        return null;
#endif
    }
}
