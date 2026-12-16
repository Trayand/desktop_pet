using System.Runtime.InteropServices;
using DesktopPet.Core.Settings;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Raw Shell_NotifyIcon tray (Spike A fallback): the icon opens the same native popup menu on left click,
/// right click and double click (D-10), re-adds itself when Explorer restarts (TaskbarCreated), and removes
/// itself with NIM_DELETE on Dispose so no ghost icon remains. UI-thread only.
/// </summary>
public sealed unsafe class NativeTrayIcon : IDisposable
{
    public const string TrayClassName = "DesktopPet.TrayWindow";
    public const string TipActive = "Desktop Pet";
    public const string TipPaused = "Desktop Pet (paused)";

    private const uint CallbackMessage = PInvoke.WM_APP + 1;
    private const uint IconId = 1;
    private const uint NinKeySelect = 0x401; // not in the CsWin32 metadata; NIN_SELECT is 0x400

    private delegate LRESULT WndProcDelegate(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam);

    // The delegate must outlive every native callback.
    private static readonly WndProcDelegate s_wndProc = StaticWndProc;
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<nint, NativeTrayIcon> s_instances = new();
    private static readonly object s_classLock = new();
    private static bool s_classRegistered;

    private readonly HWND _hwnd;
    private readonly uint _taskbarCreated;
    private readonly HICON _activeIcon;
    private readonly HICON _pausedIcon;
    private bool _paused;
    private bool _debugChecked;
    private bool _added;
    private bool _menuOpen;
    private long _menuClosedAt;
    private bool _disposed;

    public event Action? PauseToggleRequested;
    public event Action? DebugOverlayToggleRequested;
    public event Action? QuitRequested;
    public event Action? HideShowRequested;
    public event Action? FeedRequested;
    public event Action? SettingsRequested;
    public event Action? RestoreIconsRequested;
    /// <summary>0.3.1: "Play sounds" or "Restart to update" was picked.</summary>
    public event Action? SoundToggleRequested;
    public event Action? RestartToUpdateRequested;

    /// <summary>Toys (0.3.0): Throw a ball, Laser pointer, Give a treat or Put toys away was picked.</summary>
    public event Action<TrayCommand>? ToyRequested;

    /// <summary>Called each time the menu opens to get fresh item state. UI thread.</summary>
    public Func<TrayMenuState>? StateProvider { get; set; }

    /// <summary>Raised on the UI thread when Explorer restarted and re-adding the icon failed.</summary>
    public event Action? IconLost;

    /// <param name="active">Full-color face at the system small-icon size.</param>
    /// <param name="paused">Dimmed variant of the same size.</param>
    public NativeTrayIcon(FrameBuffer active, FrameBuffer paused)
    {
        var hInstance = new HINSTANCE((nint)PInvoke.GetModuleHandle((PCWSTR)null).Value);
        EnsureClassRegistered(hInstance);

        // A hidden TOP-LEVEL window (never shown): TaskbarCreated is only broadcast to top-level windows,
        // so HWND_MESSAGE would miss an Explorer restart.
        fixed (char* cls = TrayClassName)
        {
            _hwnd = PInvoke.CreateWindowEx(WINDOW_EX_STYLE.WS_EX_TOOLWINDOW, cls, null, WINDOW_STYLE.WS_POPUP,
                0, 0, 0, 0, HWND.Null, HMENU.Null, hInstance, null);
        }
        if (_hwnd.IsNull) throw new InvalidOperationException("CreateWindowEx (tray) failed: " + Marshal.GetLastWin32Error());
        s_instances[(nint)_hwnd.Value] = this;

        fixed (char* name = "TaskbarCreated")
            _taskbarCreated = PInvoke.RegisterWindowMessage(name);

        _activeIcon = CreateIcon(active);
        _pausedIcon = CreateIcon(paused);
    }

    /// <summary>System small-icon size for the primary monitor's DPI (SM_CXSMICON).</summary>
    public static int SmallIconSize()
    {
        var hmon = PInvoke.MonitorFromPoint(new System.Drawing.Point(0, 0), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTOPRIMARY);
        uint dpiX = 96, dpiY = 96;
        if (PInvoke.GetDpiForMonitor(hmon, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, &dpiX, &dpiY).Failed || dpiX == 0) dpiX = 96;
        var px = PInvoke.GetSystemMetricsForDpi(SYSTEM_METRICS_INDEX.SM_CXSMICON, dpiX);
        return px > 0 ? px : 16;
    }

    /// <summary>Adds the icon if it is not there yet. Idempotent. Returns whether the icon is present.</summary>
    public bool Show()
    {
        if (_disposed) return false;
        if (_added) return true;
        return AddIcon();
    }

    public void SetPaused(bool paused)
    {
        if (_disposed || _paused == paused) return;
        _paused = paused;
        if (_added) Notify(NOTIFY_ICON_MESSAGE.NIM_MODIFY);
    }

    public void SetDebugOverlayChecked(bool on) => _debugChecked = on;

    /// <summary>Non-modal balloon (D-10). No-op when the icon is not added. Text is clamped to the shell buffers.</summary>
    public void ShowBalloon(string title, string text)
    {
        if (_disposed) return;
        if (!_added) return;
        try
        {
            var data = BaseData(NOTIFY_ICON_DATA_FLAGS.NIF_INFO);
            data.dwInfoFlags = NOTIFY_ICON_INFOTIP_FLAGS.NIIF_WARNING;

            var t = TrayBalloonText.Clamp(title, TrayBalloonText.TitleMax);
            var titleSpan = data.szInfoTitle.AsSpan();
            t.AsSpan().CopyTo(titleSpan);
            titleSpan[t.Length] = '\0';

            var b = TrayBalloonText.Clamp(text, TrayBalloonText.TextMax);
            var textSpan = data.szInfo.AsSpan();
            b.AsSpan().CopyTo(textSpan);
            textSpan[b.Length] = '\0';

            PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_MODIFY, in data);
        }
        catch (System.ComponentModel.Win32Exception) { }
        catch (InvalidOperationException) { }
    }

    // ---------------------------------------------------------------- shell icon

    private bool AddIcon()
    {
        if (!Notify(NOTIFY_ICON_MESSAGE.NIM_ADD)) return false;
        _added = true;
        var data = BaseData(0);
        data.Anonymous.uVersion = PInvoke.NOTIFYICON_VERSION_4;
        if (!PInvoke.Shell_NotifyIcon(NOTIFY_ICON_MESSAGE.NIM_SETVERSION, in data))
        {
            // Without version 4 the callback lParam is in the legacy format and the decode never matches,
            // so the menu could never open. Remove the half-working icon so the caller can retry.
            Notify(NOTIFY_ICON_MESSAGE.NIM_DELETE);
            _added = false;
            return false;
        }
        return true;
    }

    private bool Notify(NOTIFY_ICON_MESSAGE message)
    {
        var data = BaseData(
            NOTIFY_ICON_DATA_FLAGS.NIF_MESSAGE | NOTIFY_ICON_DATA_FLAGS.NIF_ICON |
            NOTIFY_ICON_DATA_FLAGS.NIF_TIP | NOTIFY_ICON_DATA_FLAGS.NIF_SHOWTIP);
        data.uCallbackMessage = CallbackMessage;
        data.hIcon = _paused ? _pausedIcon : _activeIcon;
        var tip = _paused ? TipPaused : TipActive;
        var span = data.szTip.AsSpan();
        tip.AsSpan().CopyTo(span);
        span[tip.Length] = '\0';
        return PInvoke.Shell_NotifyIcon(message, in data);
    }

    private NOTIFYICONDATAW BaseData(NOTIFY_ICON_DATA_FLAGS flags) => new()
    {
        cbSize = (uint)sizeof(NOTIFYICONDATAW),
        hWnd = _hwnd,
        uID = IconId,
        uFlags = flags,
    };

    private static HICON CreateIcon(FrameBuffer f)
    {
        var bmi = new BITMAPINFO();
        bmi.bmiHeader.biSize = (uint)sizeof(BITMAPINFOHEADER);
        bmi.bmiHeader.biWidth = f.Width;
        bmi.bmiHeader.biHeight = -f.Height; // top-down
        bmi.bmiHeader.biPlanes = 1;
        bmi.bmiHeader.biBitCount = 32;
        bmi.bmiHeader.biCompression = 0; // BI_RGB

        void* bits;
        var screen = PInvoke.GetDC(HWND.Null);
        var color = PInvoke.CreateDIBSection(screen, &bmi, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
        PInvoke.ReleaseDC(HWND.Null, screen);
        if (color.IsNull) throw new InvalidOperationException("CreateDIBSection (tray icon) failed");
        f.Bgra.AsSpan(0, f.Width * f.Height * 4).CopyTo(new Span<byte>(bits, f.Width * f.Height * 4));

        // 1 bpp mask, all zero: the alpha channel of the color bitmap carries the shape.
        var mask = PInvoke.CreateBitmap(f.Width, f.Height, 1, 1, null);
        try
        {
            var info = new ICONINFO { fIcon = true, hbmMask = mask, hbmColor = color };
            var safe = PInvoke.CreateIconIndirect(info);
            if (safe.IsInvalid) throw new InvalidOperationException("CreateIconIndirect failed: " + Marshal.GetLastWin32Error());
            // Take the raw handle; this class owns it and destroys it explicitly in Dispose.
            var icon = new HICON(safe.DangerousGetHandle());
            safe.SetHandleAsInvalid();
            return icon;
        }
        finally
        {
            PInvoke.DeleteObject(mask);
            PInvoke.DeleteObject(color);
        }
    }

    // ---------------------------------------------------------------- window procedure

    private static void EnsureClassRegistered(HINSTANCE hInstance)
    {
        lock (s_classLock)
        {
            if (s_classRegistered) return;
            fixed (char* cls = TrayClassName)
            {
                var wc = new WNDCLASSEXW
                {
                    cbSize = (uint)sizeof(WNDCLASSEXW),
                    lpfnWndProc = (delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT>)
                        Marshal.GetFunctionPointerForDelegate(s_wndProc),
                    hInstance = hInstance,
                    lpszClassName = cls,
                };
                if (PInvoke.RegisterClassEx(&wc) == 0)
                    throw new InvalidOperationException("RegisterClassEx (tray) failed: " + Marshal.GetLastWin32Error());
            }
            s_classRegistered = true;
        }
    }

    private static LRESULT StaticWndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        if (s_instances.TryGetValue((nint)hwnd.Value, out var t))
        {
            if (msg == CallbackMessage)
            {
                t.OnCallback((uint)((nint)lParam.Value & 0xFFFF));
                return new LRESULT(0);
            }
            if (t._taskbarCreated != 0 && msg == t._taskbarCreated)
            {
                // Explorer restarted: its icon list is empty, add ours again.
                t._added = false;
                if (!t.AddIcon()) t.IconLost?.Invoke();
                return new LRESULT(0);
            }
        }
        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private void OnCallback(uint evt)
    {
        if (_disposed || _menuOpen) return;
        switch (evt)
        {
            case PInvoke.NIN_SELECT:
            case NinKeySelect:
            case PInvoke.WM_CONTEXTMENU:
            case PInvoke.WM_LBUTTONDBLCLK:
                // A double click's trailing events arrive right after the menu closed; do not reopen it.
                if (_menuClosedAt != 0 && Environment.TickCount64 - _menuClosedAt < 300) return;
                ShowMenu();
                break;
        }
    }

    private void ShowMenu()
    {
        var menu = PInvoke.CreatePopupMenu();
        if (menu.IsNull) return;
        _menuOpen = true;
        uint cmd = 0;
        try
        {
            foreach (var item in TrayMenuModel.Build(ResolveState()))
            {
                if (item.IsSeparator || item.Command is null)
                {
                    PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_SEPARATOR, 0, (PCWSTR)null);
                    continue;
                }
                var flags = (MENU_ITEM_FLAGS)0;
                if (!item.Enabled) flags |= MENU_ITEM_FLAGS.MF_GRAYED;
                if (item.Checked) flags |= MENU_ITEM_FLAGS.MF_CHECKED;
                AppendString(menu, flags, (uint)item.Command.Value, item.Label);
            }

            PInvoke.GetCursorPos(out var pt);
            // Needed so the menu dismisses on an outside click. Used ONLY on this hidden tray window, never on the pet.
            PInvoke.SetForegroundWindow(_hwnd);
            cmd = (uint)PInvoke.TrackPopupMenuEx(menu,
                (uint)(TRACK_POPUP_MENU_FLAGS.TPM_RETURNCMD | TRACK_POPUP_MENU_FLAGS.TPM_RIGHTBUTTON | TRACK_POPUP_MENU_FLAGS.TPM_BOTTOMALIGN),
                pt.X, pt.Y, _hwnd, null).Value;
            PInvoke.PostMessage(_hwnd, PInvoke.WM_NULL, 0, 0);
        }
        finally
        {
            PInvoke.DestroyMenu(menu);
            _menuOpen = false;
            _menuClosedAt = Environment.TickCount64;
        }

        switch ((TrayCommand)cmd)
        {
            case TrayCommand.PauseResume: PauseToggleRequested?.Invoke(); break;
            case TrayCommand.HideShow: HideShowRequested?.Invoke(); break;
            case TrayCommand.Feed: FeedRequested?.Invoke(); break;
            case TrayCommand.Settings: SettingsRequested?.Invoke(); break;
            case TrayCommand.RestoreIcons: RestoreIconsRequested?.Invoke(); break;
            case TrayCommand.DebugOverlay: DebugOverlayToggleRequested?.Invoke(); break;
            case TrayCommand.Quit: QuitRequested?.Invoke(); break;
            case TrayCommand.ToggleSound: SoundToggleRequested?.Invoke(); break;
            case TrayCommand.RestartToUpdate: RestartToUpdateRequested?.Invoke(); break;
            case TrayCommand.ThrowBall or TrayCommand.LaserPointer or TrayCommand.GiveTreat or TrayCommand.PutToysAway:
                ToyRequested?.Invoke((TrayCommand)cmd);
                break;
        }
    }

    private TrayMenuState ResolveState()
    {
        var provider = StateProvider;
        if (provider is not null)
        {
            try { return provider(); }
            catch (Exception) { /* fall back so Quit stays reachable (T-06-31) */ }
        }
#if DEBUG
        const bool includeDebug = true;
#else
        const bool includeDebug = false;
#endif
        return new TrayMenuState(_paused, false, false, _debugChecked, includeDebug);
    }

    private static void AppendString(HMENU menu, MENU_ITEM_FLAGS extra, uint id, string text)
    {
        fixed (char* p = text)
            PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_STRING | extra, id, p);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_added) Notify(NOTIFY_ICON_MESSAGE.NIM_DELETE);
        _added = false;
        s_instances.TryRemove((nint)_hwnd.Value, out _);
        PInvoke.DestroyWindow(_hwnd);
        PInvoke.DestroyIcon(_activeIcon);
        PInvoke.DestroyIcon(_pausedIcon);
    }
}
