using DesktopPet.Core;
using DesktopPet.Core.Logging;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Turns raw WinEvents into typed signals (D-10, D-06): debounced "dirty" marks, a ridden-window fast path and a
/// band filter for other windows' moves. No timers or threads: callbacks arrive on the UI thread already, and the
/// controller feeds UntilDue into its existing loop slot. Logging never includes window text (D-11).
/// </summary>
public sealed class WindowTracker : IDisposable
{
    private const int MaxCache = 512;

    private readonly Func<TimeSpan> _clock;
    private readonly LocalLog? _log;
    private readonly Func<long, PxRect?> _frameReader;
    private readonly Func<long, WindowShellKind> _shellClassifier;
    private readonly Func<long> _foregroundReader;
    private readonly WindowEventHook? _hook;
    private readonly EnumerationDebounce _debounce = new();
    private readonly Dictionary<long, PxRect> _rects = new();

    private long? _ridden;
    private PxRect? _riddenFrame;
    private PxRect _band;
    private bool _disposed;

    public event Action? PendingChanged;
    public event Action<long, PxRect, PxRect>? RiddenWindowMoved;
    public event Action? MinimizeStarted;
    public event Action? WindowsReturned;
    public event Action<long, bool>? ForegroundChanged;
    /// <summary>Raised with the numeric id only when a window is destroyed (no frame, title or process reads).</summary>
    public event Action<long>? WindowClosed;

    public WindowTracker(
        Func<TimeSpan> clock,
        LocalLog? log = null,
        bool startHook = true,
        Func<long, PxRect?>? frameReader = null,
        Func<long, WindowShellKind>? shellClassifier = null,
        Func<long>? foregroundReader = null)
    {
        _clock = clock;
        _log = log;
        _frameReader = frameReader ?? (h => WindowSurfaces.TryReadFrame(h, out var f) ? f : null);
        _shellClassifier = shellClassifier ?? WindowSurfaces.ClassifyShell;
        _foregroundReader = foregroundReader ?? WindowSurfaces.GetForegroundId;
        if (startHook)
        {
            _hook = new WindowEventHook(skipOwnProcess: true, log);
            _hook.EventReceived += OnWindowEvent;
        }
    }

    public void SetRiddenWindow(long? hwnd)
    {
        _ridden = hwnd;
        _riddenFrame = hwnd is { } h ? SafeRead(h) : null;
    }

    public void SetPetBand(PxRect band) => _band = band;

    public void MarkDirty()
    {
        if (_disposed) return;
        _debounce.Request(_clock());
        Raise(PendingChanged);
    }

    public TimeSpan? UntilDue(TimeSpan now) => _debounce.UntilDue(now);

    public bool TakeDue(TimeSpan now) => _debounce.TakeDue(now);

    public void RequestAfter(TimeSpan now, TimeSpan delay)
    {
        _debounce.RequestAfter(now, delay);
        Raise(PendingChanged);
    }

    public void ClearPending() => _debounce.Clear();

    public void OnWindowEvent(uint eventId, long hwnd)
    {
        if (_disposed) return;
        try
        {
            var signal = WindowEventRouter.Route(eventId, hwnd, _ridden);
            if (signal == WindowSignal.None) return;

            if ((signal & WindowSignal.RiddenMoved) != 0) HandleRiddenMoved(hwnd);
            if ((signal & WindowSignal.OtherMoved) != 0) HandleOtherMoved(hwnd);
            if ((signal & WindowSignal.Dirty) != 0) MarkDirty();
            if ((signal & WindowSignal.Foreground) != 0)
            {
                var fg = _foregroundReader();
                var desktop = _shellClassifier(fg) == WindowShellKind.Desktop;
                Raise(ForegroundChanged, fg, desktop);
            }
            if ((signal & WindowSignal.MinimizeStart) != 0) Raise(MinimizeStarted);
            if ((signal & WindowSignal.WindowsReturned) != 0) Raise(WindowsReturned);
            if ((signal & WindowSignal.Destroyed) != 0) Raise(WindowClosed, hwnd);
        }
        catch (Exception ex)
        {
            Log($"tracker failed handling event {eventId}", ex);
        }
    }

    private void HandleRiddenMoved(long hwnd)
    {
        var now = SafeRead(hwnd);
        if (now is not { } n) return;
        var old = _riddenFrame;
        if (old == n) return;
        _riddenFrame = n;
        var resized = old is { } o && (o.Width != n.Width || o.Height != n.Height);
        if (old is { } prev) Raise(RiddenWindowMoved, hwnd, prev, n);
        if (resized) MarkDirty();
    }

    private void HandleOtherMoved(long hwnd)
    {
        var now = SafeRead(hwnd);
        if (now is not { } n) return;
        PxRect? prev = _rects.TryGetValue(hwnd, out var p) ? p : null;
        if (!_rects.ContainsKey(hwnd) && _rects.Count >= MaxCache) _rects.Clear();
        _rects[hwnd] = n;
        if (SurfaceGeometry.TouchesBand(prev, n, _band)) MarkDirty();
    }

    private PxRect? SafeRead(long hwnd)
    {
        try { return _frameReader(hwnd); }
        catch (Exception ex) { Log("frame read failed", ex); return null; }
    }

    private void Raise(Action? a)
    {
        if (a is null) return;
        foreach (var d in a.GetInvocationList())
        {
            try { ((Action)d)(); } catch (Exception ex) { Log("tracker subscriber failed", ex); }
        }
    }

    private void Raise(Action<long>? a, long x)
    {
        if (a is null) return;
        foreach (var d in a.GetInvocationList())
        {
            try { ((Action<long>)d)(x); } catch (Exception ex) { Log("tracker subscriber failed", ex); }
        }
    }

    private void Raise<T1, T2>(Action<T1, T2>? a, T1 x, T2 y)
    {
        if (a is null) return;
        foreach (var d in a.GetInvocationList())
        {
            try { ((Action<T1, T2>)d)(x, y); } catch (Exception ex) { Log("tracker subscriber failed", ex); }
        }
    }

    private void Raise<T1, T2, T3>(Action<T1, T2, T3>? a, T1 x, T2 y, T3 z)
    {
        if (a is null) return;
        foreach (var d in a.GetInvocationList())
        {
            try { ((Action<T1, T2, T3>)d)(x, y, z); } catch (Exception ex) { Log("tracker subscriber failed", ex); }
        }
    }

    private void Log(string message, Exception ex)
    {
        try { _log?.Write("ERROR", message, ex); } catch (Exception) { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_hook is not null)
        {
            _hook.EventReceived -= OnWindowEvent;
            _hook.Dispose();
        }
    }
}
