using DesktopPet.Core.Update;

namespace DesktopPet.App;

/// <summary>
/// Background update scheduler (D-19) and <see cref="IUpdateControl"/> over <see cref="UpdateCoordinator"/>.
/// Runs entirely on the thread pool: one check after <see cref="UpdateCadence.StartupDelay"/>, then a single
/// <see cref="PeriodicTimer"/> at <see cref="UpdateCadence.Interval"/> (back-off waits only after a failed check).
/// It never touches the render loop or the UI thread; persistence goes only through the shared overlay plus the
/// persist callback (B1). While the source is unconfigured no network call is made (D-18).
/// </summary>
internal sealed class UpdateService : IUpdateControl, IDisposable
{
    private readonly UpdateCoordinator _coordinator;
    private readonly IUpdateSource _source;
    private readonly Func<bool> _autoUpdate;
    private readonly Action<string, string> _log;
    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _checkGate = new(1, 1);
    private int _started;
    private int _disposed;

    public UpdateService(
        Func<bool> autoUpdate,
        UpdateStateOverlay overlay,
        Action persist,
        string currentVersion,
        Action<string, string> log,
        IUpdateSource? source = null)
    {
        _autoUpdate = autoUpdate;
        _log = log;
        _source = source ?? new VelopackUpdateSource();
        _coordinator = new UpdateCoordinator(
            _source,
            () => DateTimeOffset.UtcNow,
            autoUpdate,
            () => overlay.Skipped,
            v => { overlay.SetSkipped(v); persist(); },
            () => overlay.LastNotified,
            v => { overlay.SetLastNotified(v); persist(); },
            log,
            currentVersion);
        _coordinator.Changed += () => Changed?.Invoke();
    }

    public event Action? Changed;

    public UpdateStatus Status => _coordinator.Status;
    public string StatusText => _coordinator.StatusText;

    public bool CanCheckNow =>
        Volatile.Read(ref _disposed) == 0 && _source.IsConfigured && _autoUpdate() && _checkGate.CurrentCount > 0
        && _coordinator.Status is not UpdateStatus.Disabled;

    /// <summary>Starts the scheduler once; later calls are no-ops.</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0 || Volatile.Read(ref _disposed) != 0) return;
        var ct = _cts.Token;
        _ = Task.Run(() => LoopAsync(ct));
    }

    public void RequestCheckNow()
    {
        if (!CanCheckNow) return;
        var ct = _cts.Token;
        _ = Task.Run(async () =>
        {
            if (!await _checkGate.WaitAsync(0, ct).ConfigureAwait(false)) return; // one check at a time
            try { await _coordinator.RunCheckAsync(manual: true, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { _log("ERROR", "Manual update check failed: " + ex.GetType().Name); }
            finally { _checkGate.Release(); Changed?.Invoke(); }
        });
    }

    public string? TakeNotification(bool busyOrFullscreen) => _coordinator.TakeNotification(busyOrFullscreen);

    /// <summary>Works after <see cref="Dispose"/>: it delegates to the coordinator, not the loop.</summary>
    public void ApplyOnQuit(bool restart = false) => _coordinator.ApplyOnQuit(restart);

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try { _cts.Cancel(); } catch { }
    }

    private async Task LoopAsync(CancellationToken ct)
    {
        try
        {
            await Task.Delay(UpdateCadence.StartupDelay, ct).ConfigureAwait(false);
            using var timer = new PeriodicTimer(UpdateCadence.Interval);
            while (!ct.IsCancellationRequested)
            {
                TimeSpan? delay;
                await _checkGate.WaitAsync(ct).ConfigureAwait(false);
                try { delay = await _coordinator.RunCheckAsync(manual: false, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
                catch (Exception ex)
                {
                    _log("ERROR", "Update check loop error: " + ex.GetType().Name);
                    delay = UpdateCadence.Interval;
                }
                finally { _checkGate.Release(); }

                if (delay is null) return; // not installed / disabled: stop for good
                if (delay.Value >= UpdateCadence.Interval) await timer.WaitForNextTickAsync(ct).ConfigureAwait(false);
                else await Task.Delay(delay.Value, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _log("ERROR", "Update scheduler stopped: " + ex.GetType().Name); }
    }
}
