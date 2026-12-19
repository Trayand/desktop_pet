using System.Runtime.InteropServices;
using DesktopPet.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Raw layered HWND for the pet. Per-pixel alpha and per-pixel hit testing come from the OS
/// (UpdateLayeredWindow with ULW_ALPHA). Never uses SetLayeredWindowAttributes.
/// UI-thread only: create and use on the thread that pumps messages.
/// </summary>
public sealed unsafe class PetWindow : IDisposable
{
    public const string ClassName = "DesktopPet.PetWindow";

    private delegate LRESULT WndProcDelegate(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam);

    // Pitfall 3: the delegate must live for the whole process or the native callback dangles.
    private static readonly WndProcDelegate s_wndProc = StaticWndProc;
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<nint, PetWindow> s_windows = new();
    private const uint IDC_HAND_ID = 32649;

    private readonly LayeredSpriteWindow _sprite;
    private readonly HWND _hwnd;
    // Up is processed once per press: set on WM_LBUTTONDOWN, cleared by whichever of
    // WM_LBUTTONUP / WM_CAPTURECHANGED arrives first.
    private bool _pressed;
    private bool _disposed;
    private bool _hoverTracking;

    /// <summary>False while hidden by SetVisible(false).</summary>
    public bool IsVisible => _sprite.IsVisible;

    public nint Hwnd => _sprite.Hwnd;

    public event Action<PxPoint>? LeftButtonDown;
    public event Action<PxPoint>? MouseMoved;
    public event Action<PxPoint>? LeftButtonUp;

    /// <summary>Raised on WM_RBUTTONUP. Takes no capture and changes no press state (ADR 0010).</summary>
    public event Action? RightButtonUp;

    /// <summary>Raised on the first WM_MOUSEMOVE of a hover (D-08); re-armed after MouseLeft.</summary>
    public event Action? MouseEntered;

    /// <summary>Raised on WM_MOUSELEAVE (armed through TrackMouseEvent).</summary>
    public event Action? MouseLeft;

    /// <summary>Raised on WM_DISPLAYCHANGE and WM_DPICHANGED. Subscribers re-read monitors; it never touches press state.</summary>
    public event Action? DisplayChanged;

    /// <summary>One callback with a reason for every OS condition the world reacts to (D-28, PR-28).</summary>
    public event Action<WorldEvent>? WorldEventRaised;

    /// <summary>
    /// Observation only (W-11): every WM_WTSSESSION_CHANGE code, raised before the WorldEvent mapping, so the
    /// controller can tell a disconnect-originated lock (2/4) from a console lock (7). It changes no behaviour.
    /// </summary>
    public event Action<int>? SessionCodeObserved;

    /// <summary>
    /// Raised on WM_QUERYENDSESSION and on a confirmed WM_ENDSESSION (logoff, restart, shutdown), so it can fire twice,
    /// or for a shutdown that is then cancelled. Observation only: Windows is never refused.
    /// </summary>
    public event Action? SessionEnding;

    // Values hard-coded per 03-RESEARCH (A5-A8): documented Win32 constants.
    private const uint PBT_APMSUSPEND = 0x4, PBT_APMRESUMEAUTOMATIC = 0x12, PBT_APMRESUMESUSPEND = 0x7,
        PBT_APMRESUMECRITICAL = 0x6, PBT_POWERSETTINGCHANGE = 0x8013;
    private const uint WTS_SESSION_LOCK = 0x7, WTS_SESSION_UNLOCK = 0x8;
    // D-08: a session disconnect releases pranks like a lock. UNVERIFIED assumption: codes 2 and 4 are delivered
    // under the existing per-session registration. Connect codes (1, 3) and logon (5) deliberately raise no world
    // event: only 0x8 is ever an unlock, so a connect can never clear a lock or display-off pause.
    private const uint WTS_CONSOLE_DISCONNECT = 0x2, WTS_REMOTE_DISCONNECT = 0x4;
    private const uint SPI_SETWORKAREA = 47;
    private const uint DEVICE_NOTIFY_WINDOW_HANDLE = 0;
    private static readonly Guid GuidConsoleDisplayState =
        new(0x6FE69556, 0x704A, 0x47A0, 0x8F, 0x24, 0xC2, 0x8D, 0x93, 0x6F, 0xDA, 0x47);

    private static readonly uint s_taskbarCreated;

    static PetWindow()
    {
        fixed (char* name = "TaskbarCreated")
            s_taskbarCreated = PInvoke.RegisterWindowMessage(name);
    }

    private nint _powerNotify;
    private bool _sessionRegistered;

    private PetWindow(LayeredSpriteWindow sprite)
    {
        _sprite = sprite;
        _hwnd = new HWND(sprite.Hwnd);
    }

    /// <summary>D-22: true when this window registered the WTS session and power-setting notifications.</summary>
    internal bool NotificationsRequested { get; private set; }

    /// <param name="registerNotifications">D-22: only the primary pet's window registers session and power notifications.</param>
    public static PetWindow Create(bool registerNotifications = true)
    {
        var sprite = LayeredSpriteWindow.Create(ClassName,
            Marshal.GetFunctionPointerForDelegate(s_wndProc), default, IDC_HAND_ID);
        var w = new PetWindow(sprite);
        s_windows[sprite.Hwnd] = w;
        if (registerNotifications)
        {
            w.NotificationsRequested = true;
            w.RegisterNotifications();
        }
        return w;
    }

    private void RegisterNotifications()
    {
        try
        {
            // NOTIFY_FOR_THIS_SESSION = 0. Failure is logged and ignored (the pet still works).
            _sessionRegistered = PInvoke.WTSRegisterSessionNotification(_hwnd, 0);
            if (!_sessionRegistered)
                DesktopPet.Core.Logging.LocalLog.Default.Write("WARN", "WTSRegisterSessionNotification failed: " + Marshal.GetLastWin32Error());
        }
        catch (Exception ex)
        {
            DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "WTSRegisterSessionNotification threw", ex);
        }
        try
        {
            var g = GuidConsoleDisplayState;
            _powerNotify = RegisterPowerSetting((nint)_hwnd.Value, g);
            if (_powerNotify == 0)
                DesktopPet.Core.Logging.LocalLog.Default.Write("WARN", "RegisterPowerSettingNotification failed: " + Marshal.GetLastWin32Error());
        }
        catch (Exception ex)
        {
            DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "RegisterPowerSettingNotification threw", ex);
        }
    }

    [DllImport("user32.dll", EntryPoint = "RegisterPowerSettingNotification", SetLastError = true)]
    private static extern nint RegisterPowerSetting(nint hRecipient, in Guid powerSettingGuid, uint flags);

    [DllImport("user32.dll", EntryPoint = "UnregisterPowerSettingNotification", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterPowerSetting(nint handle);

    private static nint RegisterPowerSetting(nint hwnd, Guid g) => RegisterPowerSetting(hwnd, in g, DEVICE_NOTIFY_WINDOW_HANDLE);

    private static void SafeEvent(PetWindow d, WorldEvent e)
    {
        // Managed exceptions unwinding through the unmanaged WndProc frame are fatal: catch everything.
        try { d.WorldEventRaised?.Invoke(e); }
        catch (Exception ex)
        {
            DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "WorldEvent handler failed: " + e, ex);
        }
    }

    private static void SafeObserveSessionCode(PetWindow d, int code)
    {
        try { d.SessionCodeObserved?.Invoke(code); }
        catch (Exception ex)
        {
            DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "Session code observer failed", ex);
        }
    }

    private static bool TryReadDisplayState(nint lParam, out WorldEvent ev)
    {
        ev = default;
        if (lParam == 0) return false;
        // POWERBROADCAST_SETTING: Guid (0), uint DataLength (16), data bytes (20).
        var guidBytes = new byte[16];
        Marshal.Copy(lParam, guidBytes, 0, 16);
        if (new Guid(guidBytes) != GuidConsoleDisplayState) return false;
        var len = (uint)Marshal.ReadInt32(lParam, 16);
        if (len < 1) return false;
        ev = Marshal.ReadByte(lParam, 20) == 0 ? WorldEvent.DisplayOff : WorldEvent.DisplayOn;
        return true;
    }

    private static LRESULT StaticWndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        if (msg == s_taskbarCreated && s_windows.TryGetValue((nint)hwnd.Value, out var tb))
        {
            SafeEvent(tb, WorldEvent.TaskbarCreated);
            return new LRESULT(0);
        }
        switch (msg)
        {
            case PInvoke.WM_POWERBROADCAST:
                if (s_windows.TryGetValue((nint)hwnd.Value, out var pb))
                {
                    var code = (uint)wParam.Value;
                    if (code == PBT_APMSUSPEND) SafeEvent(pb, WorldEvent.PowerSuspend);
                    else if (code is PBT_APMRESUMEAUTOMATIC or PBT_APMRESUMESUSPEND or PBT_APMRESUMECRITICAL)
                        SafeEvent(pb, WorldEvent.PowerResume);
                    else if (code == PBT_POWERSETTINGCHANGE)
                    {
                        try
                        {
                            if (TryReadDisplayState((nint)lParam.Value, out var de)) SafeEvent(pb, de);
                        }
                        catch (Exception ex)
                        {
                            DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "power setting read failed", ex);
                        }
                    }
                }
                return new LRESULT(1);
            case PInvoke.WM_WTSSESSION_CHANGE:
                if (s_windows.TryGetValue((nint)hwnd.Value, out var ws))
                {
                    var code = (uint)wParam.Value;
                    SafeObserveSessionCode(ws, (int)code); // observation only, BEFORE the mapping
                    if (code is WTS_SESSION_LOCK or WTS_CONSOLE_DISCONNECT or WTS_REMOTE_DISCONNECT) SafeEvent(ws, WorldEvent.SessionLock);
                    else if (code == WTS_SESSION_UNLOCK) SafeEvent(ws, WorldEvent.SessionUnlock);
                }
                return new LRESULT(0);
            case PInvoke.WM_QUERYENDSESSION:
            case PInvoke.WM_ENDSESSION:
                if ((msg == PInvoke.WM_QUERYENDSESSION || wParam.Value != 0) && s_windows.TryGetValue((nint)hwnd.Value, out var es))
                    Safe(es.SessionEnding);
                return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
            case PInvoke.WM_SETTINGCHANGE:
                // Never dereference lParam: a foreign process can post this with an invalid pointer.
                ShellProbe.LogSettingChange((nuint)wParam.Value, (nint)lParam.Value);
                if (wParam.Value == SPI_SETWORKAREA && s_windows.TryGetValue((nint)hwnd.Value, out var sc))
                    SafeEvent(sc, WorldEvent.WorkAreaChange);
                return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
            case PInvoke.WM_MOUSEACTIVATE:
                return new LRESULT((nint)PInvoke.MA_NOACTIVATE);
            case PInvoke.WM_NCHITTEST:
                // Never HTCAPTION: that would start the OS modal move loop.
                return new LRESULT((nint)PInvoke.HTCLIENT);
            case PInvoke.WM_DPICHANGED:
                // Pitfall 4: ignore the suggested rect (no window move); scale is chosen from the anchor point.
                if (s_windows.TryGetValue((nint)hwnd.Value, out var dc))
                {
                    SafeEvent(dc, WorldEvent.DpiChange);
                    Safe(dc.DisplayChanged);
                }
                return new LRESULT(0);
            case PInvoke.WM_DISPLAYCHANGE:
                if (s_windows.TryGetValue((nint)hwnd.Value, out var dd))
                {
                    SafeEvent(dd, WorldEvent.DisplayChange);
                    Safe(dd.DisplayChanged);
                }
                return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
            case PInvoke.WM_LBUTTONDOWN:
                if (s_windows.TryGetValue((nint)hwnd.Value, out var d))
                {
                    PInvoke.SetCapture(hwnd);
                    d._pressed = true;
                    Safe(d.LeftButtonDown, CursorPos());
                }
                return new LRESULT(0);
            case PInvoke.WM_MOUSEMOVE:
                if (s_windows.TryGetValue((nint)hwnd.Value, out var m))
                {
                    Safe(m.MouseMoved, CursorPos());
                    if (!m._hoverTracking)
                    {
                        m._hoverTracking = true;
                        var tme = new TRACKMOUSEEVENT
                        {
                            cbSize = (uint)sizeof(TRACKMOUSEEVENT),
                            dwFlags = TRACKMOUSEEVENT_FLAGS.TME_LEAVE,
                            hwndTrack = hwnd,
                        };
                        PInvoke.TrackMouseEvent(ref tme);
                        Safe(m.MouseEntered);
                    }
                }
                return new LRESULT(0);
            case PInvoke.WM_MOUSELEAVE:
                if (s_windows.TryGetValue((nint)hwnd.Value, out var ml))
                {
                    ml._hoverTracking = false;
                    Safe(ml.MouseLeft);
                }
                return new LRESULT(0);
            case PInvoke.WM_LBUTTONUP:
                if (s_windows.TryGetValue((nint)hwnd.Value, out var u))
                {
                    // Raise Up BEFORE ReleaseCapture: ReleaseCapture sends WM_CAPTURECHANGED synchronously,
                    // and that is also treated as a release. _pressed makes the release fire exactly once.
                    // RaiseUpOnce catches handler failures itself; the finally is a second guarantee that
                    // capture is always released.
                    try { u.RaiseUpOnce(); }
                    finally { PInvoke.ReleaseCapture(); }
                }
                return new LRESULT(0);
            case PInvoke.WM_RBUTTONUP:
                if (s_windows.TryGetValue((nint)hwnd.Value, out var r)) Safe(r.RightButtonUp);
                return new LRESULT(0);
            case PInvoke.WM_CAPTURECHANGED:
                // Capture lost (alt-tab, another window grabbed it): same as a button release, if still pressed.
                if (s_windows.TryGetValue((nint)hwnd.Value, out var c)) c.RaiseUpOnce();
                return new LRESULT(0);
        }
        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private void RaiseUpOnce()
    {
        if (!_pressed) return;
        _pressed = false;
        Safe(LeftButtonUp, CursorPos());
    }

    // WR-01: a managed exception unwinding through the unmanaged wndproc frame is fatal. Handler failures are
    // logged and swallowed so the pet keeps running. The handler and its argument are passed in (no closure
    // allocation on every mouse move).
    private static void Safe<T>(Action<T>? handler, T arg)
    {
        if (handler is null) return;
        try { handler(arg); }
        catch (Exception ex)
        {
            DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "PetWindow handler failed", ex);
        }
    }

    private static void Safe(Action? handler)
    {
        if (handler is null) return;
        try { handler(); }
        catch (Exception ex)
        {
            DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "PetWindow handler failed", ex);
        }
    }

    private static PxPoint CursorPos()
    {
        PInvoke.GetCursorPos(out var p);
        return new PxPoint(p.X, p.Y);
    }

    /// <summary>Pushes the frame and position atomically. First call shows the window without activating it.</summary>
    public void Present(FrameBuffer frame, PxPoint topLeft)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _sprite.Present(frame, topLeft);
    }

    /// <summary>Fullscreen safety (D-04); see LayeredSpriteWindow.SetVisible.</summary>
    public void SetVisible(bool visible)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _sprite.SetVisible(visible);
    }

    /// <summary>One-shot topmost re-assert (D-05). No-op while hidden or disposed.</summary>
    public bool ReassertTopmost()
    {
        if (_disposed) return false;
        return _sprite.ReassertTopmost();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _hoverTracking = false;
        s_windows.TryRemove((nint)_hwnd.Value, out _);
        if (_powerNotify != 0)
        {
            UnregisterPowerSetting(_powerNotify);
            _powerNotify = 0;
        }
        if (_sessionRegistered)
        {
            PInvoke.WTSUnRegisterSessionNotification(_hwnd);
            _sessionRegistered = false;
        }
        _sprite.Dispose();
    }
}
