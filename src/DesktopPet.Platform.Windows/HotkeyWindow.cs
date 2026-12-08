using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using DesktopPet.Core.Logging;
using DesktopPet.Core.Settings;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopPet.Platform.Windows;

public enum HotkeyRegisterResult { Ok, InUse, Error }

/// <summary>
/// Panic-hotkey carrier (D-23): a message-only window on the creating (UI) thread that registers one global
/// combo with RegisterHotKey and raises <see cref="Pressed"/> on WM_HOTKEY. No hooks, no key stream.
/// </summary>
public sealed unsafe class HotkeyWindow : IDisposable
{
    public const string ClassName = "DesktopPet.HotkeyWindow";
    private const int ErrorHotkeyAlreadyRegistered = 1409;

    private delegate LRESULT WndProcDelegate(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam);

    private static readonly WndProcDelegate s_wndProc = StaticWndProc;
    private static readonly ConcurrentDictionary<nint, HotkeyWindow> s_instances = new();
    private static readonly object s_classLock = new();
    private static bool s_classRegistered;

    private readonly HWND _hwnd;
    private HotkeyCombo? _active;
    private int _activeId; // 1 or 2 while registered, 0 when not registered
    private bool _suspended;
    private bool _disposed;

    public event Action? Pressed;

    private HotkeyWindow(HWND hwnd)
    {
        _hwnd = hwnd;
    }

    internal nint Handle => (nint)_hwnd.Value;

    /// <summary>The combo this window wants registered (kept while suspended).</summary>
    public HotkeyCombo? Active => _active;

    public static HotkeyWindow Create()
    {
        var hInstance = new HINSTANCE((nint)PInvoke.GetModuleHandle((PCWSTR)null).Value);
        EnsureClassRegistered(hInstance);
        HWND hwnd;
        fixed (char* cls = ClassName)
        {
            hwnd = PInvoke.CreateWindowEx(0, cls, null, 0, 0, 0, 0, 0,
                new HWND(-3) /* HWND_MESSAGE */, HMENU.Null, hInstance, null);
        }
        if (hwnd.IsNull) throw new InvalidOperationException("CreateWindowEx (hotkey) failed: " + Marshal.GetLastWin32Error());
        var w = new HotkeyWindow(hwnd);
        s_instances[(nint)hwnd.Value] = w;
        return w;
    }

    /// <summary>Registers <paramref name="combo"/>; on failure the previous combo stays registered.</summary>
    public HotkeyRegisterResult Register(HotkeyCombo combo)
    {
        if (_disposed) return HotkeyRegisterResult.Error;
        try
        {
            if (_suspended)
            {
                // Capture in progress: remember the wish, register on Resume.
                _active = combo;
                return HotkeyRegisterResult.Ok;
            }
            var newId = _activeId == 1 ? 2 : 1;
            var r = TryRegister(combo, newId);
            if (r != HotkeyRegisterResult.Ok) return r;
            if (_activeId != 0) PInvoke.UnregisterHotKey(_hwnd, _activeId);
            _activeId = newId;
            _active = combo;
            return HotkeyRegisterResult.Ok;
        }
        catch (Exception ex)
        {
            LocalLog.Default.Write("ERROR", "Hotkey register failed", ex);
            return HotkeyRegisterResult.Error;
        }
    }

    /// <summary>Releases the OS registration (for hotkey capture) but remembers the combo.</summary>
    public void Suspend()
    {
        if (_disposed || _suspended) return;
        _suspended = true;
        if (_activeId != 0)
        {
            PInvoke.UnregisterHotKey(_hwnd, _activeId);
            _activeId = 0;
        }
    }

    public HotkeyRegisterResult Resume()
    {
        if (_disposed) return HotkeyRegisterResult.Error;
        if (!_suspended) return HotkeyRegisterResult.Ok;
        _suspended = false;
        if (_active is not { } combo) return HotkeyRegisterResult.Ok;
        try
        {
            var r = TryRegister(combo, 1);
            if (r == HotkeyRegisterResult.Ok) _activeId = 1;
            return r;
        }
        catch (Exception ex)
        {
            LocalLog.Default.Write("ERROR", "Hotkey resume failed", ex);
            return HotkeyRegisterResult.Error;
        }
    }

    public void Unregister()
    {
        if (_disposed) return;
        if (_activeId != 0) PInvoke.UnregisterHotKey(_hwnd, _activeId);
        _activeId = 0;
        _active = null;
    }

    private HotkeyRegisterResult TryRegister(HotkeyCombo combo, int id)
    {
        var mods = (HOT_KEY_MODIFIERS)(uint)(int)combo.Modifiers | HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        if (PInvoke.RegisterHotKey(_hwnd, id, mods, (uint)combo.VirtualKey))
        {
            LocalLog.Default.Write("INFO", "Hotkey registered: " + combo.Format());
            return HotkeyRegisterResult.Ok;
        }
        var err = Marshal.GetLastWin32Error();
        LocalLog.Default.Write("WARN", "Hotkey registration failed (" + err + "): " + combo.Format());
        return err == ErrorHotkeyAlreadyRegistered ? HotkeyRegisterResult.InUse : HotkeyRegisterResult.Error;
    }

    private static void EnsureClassRegistered(HINSTANCE hInstance)
    {
        lock (s_classLock)
        {
            if (s_classRegistered) return;
            fixed (char* cls = ClassName)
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
                    throw new InvalidOperationException("RegisterClassEx (hotkey) failed: " + Marshal.GetLastWin32Error());
            }
            s_classRegistered = true;
        }
    }

    private static LRESULT StaticWndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        if (msg == PInvoke.WM_HOTKEY && s_instances.TryGetValue((nint)hwnd.Value, out var w))
        {
            w.OnHotkey((int)wParam.Value);
            return new LRESULT(0);
        }
        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private void OnHotkey(int id)
    {
        // Panic works from anywhere: only guard disposal and a stale id.
        if (_disposed || _activeId == 0 || id != _activeId) return;
        try { Pressed?.Invoke(); }
        catch (Exception ex) { LocalLog.Default.Write("ERROR", "Hotkey handler failed", ex); }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_activeId != 0) PInvoke.UnregisterHotKey(_hwnd, _activeId);
        _activeId = 0;
        s_instances.TryRemove((nint)_hwnd.Value, out _);
        PInvoke.DestroyWindow(_hwnd);
    }
}
