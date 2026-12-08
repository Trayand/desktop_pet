using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using DesktopPet.Core;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// House or bowl layered window (D-11). Same style set as the pet: never activates, transparent pixels click
/// through (per-pixel hit testing from the OS). UI-thread only.
/// </summary>
public sealed unsafe class PropWindow : IDisposable
{
    public const string ClassName = "DesktopPet.PropWindow";

    private delegate LRESULT WndProcDelegate(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam);

    // The delegate must live for the whole process or the native callback dangles.
    private static readonly WndProcDelegate s_wndProc = StaticWndProc;
    private static readonly ConcurrentDictionary<nint, PropWindow> s_windows = new();
    private const uint IDC_HAND_ID = 32649;

    private readonly LayeredSpriteWindow _sprite;
    private bool _pressed;
    private bool _disposed;

    public PropKind Kind { get; }
    public nint Hwnd => _sprite.Hwnd;
    public bool IsVisible => _sprite.IsVisible;

    public event Action<PxPoint>? LeftButtonDown;
    public event Action<PxPoint>? MouseMoved;
    public event Action<PxPoint>? LeftButtonUp;

    private PropWindow(LayeredSpriteWindow sprite, PropKind kind)
    {
        _sprite = sprite;
        Kind = kind;
    }

    public static PropWindow Create(PropKind kind)
    {
        var sprite = LayeredSpriteWindow.Create(ClassName,
            Marshal.GetFunctionPointerForDelegate(s_wndProc), default, IDC_HAND_ID);
        var w = new PropWindow(sprite, kind);
        s_windows[sprite.Hwnd] = w;
        return w;
    }

    private static LRESULT StaticWndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        switch (msg)
        {
            case PInvoke.WM_MOUSEACTIVATE:
                return new LRESULT((nint)PInvoke.MA_NOACTIVATE);
            case PInvoke.WM_NCHITTEST:
                return new LRESULT((nint)PInvoke.HTCLIENT);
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
                    Safe(m.MouseMoved, CursorPos());
                return new LRESULT(0);
            case PInvoke.WM_LBUTTONUP:
                if (s_windows.TryGetValue((nint)hwnd.Value, out var u))
                {
                    // Raise Up BEFORE ReleaseCapture (it sends WM_CAPTURECHANGED synchronously).
                    try { u.RaiseUpOnce(); }
                    finally { PInvoke.ReleaseCapture(); }
                }
                return new LRESULT(0);
            case PInvoke.WM_CAPTURECHANGED:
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

    // A managed exception unwinding through the unmanaged wndproc frame is fatal: log without cursor data.
    private static void Safe(Action<PxPoint>? handler, PxPoint arg)
    {
        if (handler is null) return;
        try { handler(arg); }
        catch (Exception ex)
        {
            DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "Prop handler failed", ex);
        }
    }

    private static PxPoint CursorPos()
    {
        PInvoke.GetCursorPos(out var p);
        return new PxPoint(p.X, p.Y);
    }

    public void Present(FrameBuffer frame, PxPoint topLeft)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _sprite.Present(frame, topLeft);
    }

    public void SetVisible(bool visible)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _sprite.SetVisible(visible);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        s_windows.TryRemove(_sprite.Hwnd, out _);
        _sprite.Dispose();
    }
}
