using System.Globalization;

namespace DesktopPet.Core.Update;

/// <summary>
/// Pure check/download/stage/skip/notify orchestration over <see cref="IUpdateSource"/> (D-04, D-05, D-18, D-19,
/// D-20). No timers: the App owns scheduling and calls <see cref="RunCheckAsync"/>. State is written on the thread
/// pool and read on the UI thread, so it is guarded by one lock that is never held across an await or a source
/// call, and <see cref="Changed"/> is raised outside the lock (W2).
/// </summary>
public sealed class UpdateCoordinator
{
    /// <summary>One consistent view of the coordinator state (no torn Status / StagedVersion pair).</summary>
    public sealed record Snapshot(UpdateStatus Status, string? StagedVersion, DateTimeOffset? LastCheckUtc);

    private readonly IUpdateSource _source;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Func<bool> _autoUpdate;
    private readonly Func<string?> _getSkipped;
    private readonly Action<string> _setSkipped;
    private readonly Func<string?> _getNotified;
    private readonly Action<string> _setNotified;
    private readonly Action<string, string> _log;
    private readonly string _currentVersion;

    private readonly object _gate = new();
    private UpdateStatus _status = UpdateStatus.Idle;
    private UpdateOffer? _staged;
    private DateTimeOffset? _lastCheck;
    private int _failures;
    private bool _disabled;
    private bool _applied;

    public UpdateCoordinator(
        IUpdateSource source,
        Func<DateTimeOffset> clock,
        Func<bool> autoUpdate,
        Func<string?> getSkipped,
        Action<string> setSkipped,
        Func<string?> getNotified,
        Action<string> setNotified,
        Action<string, string> log,
        string currentVersion)
    {
        _source = source;
        _clock = clock;
        _autoUpdate = autoUpdate;
        _getSkipped = getSkipped;
        _setSkipped = setSkipped;
        _getNotified = getNotified;
        _setNotified = setNotified;
        _log = log;
        _currentVersion = currentVersion;
    }

    public event Action? Changed;

    public Snapshot Current
    {
        get { lock (_gate) return new Snapshot(_status, _staged?.Version, _lastCheck); }
    }

    public UpdateStatus Status => Current.Status;
    public string? StagedVersion => Current.StagedVersion;
    public DateTimeOffset? LastCheckUtc => Current.LastCheckUtc;

    public string StatusText
    {
        get
        {
            var s = Current;
            return UpdateCopy.StatusLine(s.Status, s.StagedVersion, _currentVersion);
        }
    }

    /// <summary>
    /// Runs one check. Returns the delay until the next scheduled check, or null when the scheduler must stop
    /// for good (not installed). Never throws except for caller cancellation.
    /// </summary>
    public async Task<TimeSpan?> RunCheckAsync(bool manual, CancellationToken ct)
    {
        _ = manual; // a manual run only skips the scheduler's wait; every gate below still applies
        if (Read(() => _disabled)) return null;

        if (!_source.IsConfigured)
        {
            SetStatus(UpdateStatus.NotConfigured);
            return UpdateCadence.Interval;
        }
        if (!_autoUpdate())
        {
            SetStatus(UpdateStatus.Off);
            return UpdateCadence.Interval;
        }

        SetStatus(UpdateStatus.Checking);
        string? versionInFlight = null;
        try
        {
            var offer = await _source.CheckAsync(ct).ConfigureAwait(false);
            lock (_gate) _lastCheck = _clock();

            if (offer is null || !IsNewer(offer.Version, _currentVersion)
                || string.Equals(offer.Version, _getSkipped(), StringComparison.Ordinal))
            {
                Succeed();
                return UpdateCadence.Interval;
            }

            bool alreadyStaged;
            lock (_gate) alreadyStaged = _staged is not null && _staged.Version == offer.Version;
            if (alreadyStaged)
            {
                Succeed();
                return UpdateCadence.Interval;
            }

            versionInFlight = offer.Version;
            SetStatus(UpdateStatus.Downloading);
            await _source.DownloadAsync(offer, ct).ConfigureAwait(false);

            lock (_gate)
            {
                _staged = offer;
                _applied = false;
                _failures = 0;
                _status = UpdateStatus.Staged;
            }
            _log("INFO", $"Update {offer.Version} staged");
            RaiseChanged();
            return UpdateCadence.Interval;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            SetStatus(RestingStatus());
            throw;
        }
        catch (Exception ex)
        {
            return HandleFailure(ex, versionInFlight);
        }
    }

    /// <summary>
    /// Returns the staged version once per version (also across sessions via the persisted notified version).
    /// Never while busy or fullscreen, and a blocked call does not consume the notification.
    /// </summary>
    public string? TakeNotification(bool busyOrFullscreen)
    {
        if (busyOrFullscreen) return null;
        lock (_gate)
        {
            if (_staged is null) return null;
            var v = _staged.Version;
            if (string.Equals(v, _getNotified(), StringComparison.Ordinal)) return null;
            _setNotified(v);
            return v;
        }
    }

    public void ApplyOnQuit(bool restart = false)
    {
        UpdateOffer? offer;
        lock (_gate)
        {
            if (_staged is null || _applied) return;
            _applied = true;
            offer = _staged;
        }
        try
        {
            _source.ApplyOnExit(offer, restart);
            _log("INFO", $"Update {offer.Version} will install on exit");
        }
        catch (Exception ex)
        {
            _log("ERROR", $"Could not schedule update {offer.Version}: {UpdateFailure.Classify(ex)}");
        }
    }

    private TimeSpan? HandleFailure(Exception ex, string? version)
    {
        var kind = UpdateFailure.Classify(ex);
        switch (kind)
        {
            case UpdateFailureKind.NotInstalled:
                lock (_gate) { _disabled = true; _status = UpdateStatus.Disabled; }
                _log("INFO", "Updates disabled: not an installed build");
                RaiseChanged();
                return null;

            case UpdateFailureKind.VerificationFailed:
                if (version is not null) _setSkipped(version);
                lock (_gate) { _status = UpdateStatus.VerificationFailed; _failures = 0; }
                _log("ERROR", version is null
                    ? "Update failed verification"
                    : $"Update {version} failed verification and will be skipped");
                RaiseChanged();
                return UpdateCadence.Interval;

            default:
                int n;
                lock (_gate) { n = ++_failures; _status = UpdateStatus.CheckFailedOffline; }
                _log("WARN", $"Update check failed ({kind}), attempt {n}");
                RaiseChanged();
                return UpdateCadence.BackoffAfterFailure(n);
        }
    }

    private void Succeed()
    {
        lock (_gate)
        {
            _failures = 0;
            _status = _staged is not null ? UpdateStatus.Staged : UpdateStatus.UpToDate;
        }
        RaiseChanged();
    }

    private UpdateStatus RestingStatus()
    {
        lock (_gate) return _staged is not null ? UpdateStatus.Staged : UpdateStatus.Idle;
    }

    private T Read<T>(Func<T> f)
    {
        lock (_gate) return f();
    }

    private void SetStatus(UpdateStatus s)
    {
        lock (_gate) _status = s;
        RaiseChanged();
    }

    private void RaiseChanged() => Changed?.Invoke();

    // ---- SemVer ----

    /// <summary>True when <paramref name="offered"/> is strictly greater than <paramref name="current"/> (prerelease aware).</summary>
    internal static bool IsNewer(string offered, string current)
    {
        if (!TryParse(offered, out var o) || !TryParse(current, out var c)) return false;
        return Compare(o, c) > 0;
    }

    private readonly record struct Ver(int Major, int Minor, int Patch, string[] Pre);

    private static bool TryParse(string s, out Ver v)
    {
        v = default;
        if (string.IsNullOrWhiteSpace(s)) return false;
        s = s.Trim();
        if (s.StartsWith('v') || s.StartsWith('V')) s = s[1..];
        var plus = s.IndexOf('+');
        if (plus >= 0) s = s[..plus];
        var pre = Array.Empty<string>();
        var dash = s.IndexOf('-');
        if (dash >= 0)
        {
            pre = s[(dash + 1)..].Split('.');
            s = s[..dash];
        }
        var parts = s.Split('.');
        if (parts.Length < 1 || parts.Length > 3) return false;
        var nums = new int[3];
        for (var i = 0; i < parts.Length; i++)
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out nums[i])) return false;
        v = new Ver(nums[0], nums[1], nums[2], pre);
        return true;
    }

    private static int Compare(Ver a, Ver b)
    {
        var c = a.Major.CompareTo(b.Major);
        if (c != 0) return c;
        c = a.Minor.CompareTo(b.Minor);
        if (c != 0) return c;
        c = a.Patch.CompareTo(b.Patch);
        if (c != 0) return c;
        if (a.Pre.Length == 0 && b.Pre.Length == 0) return 0;
        if (a.Pre.Length == 0) return 1;   // release > prerelease
        if (b.Pre.Length == 0) return -1;
        for (var i = 0; i < Math.Min(a.Pre.Length, b.Pre.Length); i++)
        {
            var x = a.Pre[i];
            var y = b.Pre[i];
            var xn = int.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out var xi);
            var yn = int.TryParse(y, NumberStyles.None, CultureInfo.InvariantCulture, out var yi);
            if (xn && yn) { c = xi.CompareTo(yi); if (c != 0) return c; }
            else if (xn) return -1;
            else if (yn) return 1;
            else { c = string.CompareOrdinal(x, y); if (c != 0) return c; }
        }
        return a.Pre.Length.CompareTo(b.Pre.Length);
    }
}
