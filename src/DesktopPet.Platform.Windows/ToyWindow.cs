using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using DesktopPet.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Toys (0.3.0): one small layered window per toy (ball, laser dot, treat). Same style set as the pet and the props: topmost, tool
/// window, never activates. The ball is grabbable: its transparent pixels click through (per-pixel hit testing from the OS), so it
/// never blocks clicks elsewhere. The laser dot and the treats are created click-through (WS_EX_TRANSPARENT): every click passes.
/// UI thread only.
/// </summary>
public sealed unsafe class ToyWindow : IDisposable
{
    public const string ClassName = "DesktopPet.ToyWindow";

    private delegate LRESULT WndProcDelegate(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam);

    // The delegate must live for the whole process or the native callback dangles.
    private static readonly WndProcDelegate s_wndProc = StaticWndProc;
    private static readonly ConcurrentDictionary<nint, ToyWindow> s_windows = new();
    private const uint IDC_HAND_ID = 32649;

    private readonly LayeredSpriteWindow _sprite;
    private bool _pressed;
    private bool _disposed;

    public nint Hwnd => _sprite.Hwnd;
    public bool IsVisible => _sprite.IsVisible;
    public bool ClickThrough { get; }

    public event Action<PxPoint>? LeftButtonDown;
    public event Action<PxPoint>? MouseMoved;
    public event Action<PxPoint>? LeftButtonUp;

    private ToyWindow(LayeredSpriteWindow sprite, bool clickThrough)
    {
        _sprite = sprite;
        ClickThrough = clickThrough;
    }

    /// <param name="clickThrough">True for the laser dot and treats: the window never takes a click.</param>
    public static ToyWindow Create(bool clickThrough)
    {
        var sprite = LayeredSpriteWindow.Create(ClassName, Marshal.GetFunctionPointerForDelegate(s_wndProc),
            clickThrough ? WINDOW_EX_STYLE.WS_EX_TRANSPARENT : default, IDC_HAND_ID);
        var w = new ToyWindow(sprite, clickThrough);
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
                if (s_windows.TryGetValue((nint)hwnd.Value, out var h) && h.ClickThrough) return new LRESULT(-1); // HTTRANSPARENT
                return new LRESULT((nint)PInvoke.HTCLIENT);
            case PInvoke.WM_LBUTTONDOWN:
                if (s_windows.TryGetValue((nint)hwnd.Value, out var d) && !d.ClickThrough)
                {
                    PInvoke.SetCapture(hwnd);
                    d._pressed = true;
                    Safe(d.LeftButtonDown, CursorPos());
                }
                return new LRESULT(0);
            case PInvoke.WM_MOUSEMOVE:
                if (s_windows.TryGetValue((nint)hwnd.Value, out var m) && !m.ClickThrough)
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
            DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "Toy handler failed", ex);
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

    /// <summary>Puts the toy above the pets again (one non-activating z-order call; no-op while hidden).</summary>
    public void Raise()
    {
        if (_disposed) return;
        _sprite.ReassertTopmost();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        s_windows.TryRemove(_sprite.Hwnd, out _);
        _sprite.Dispose();
    }
}

/// <summary>
/// Toys (0.3.0): the one cursor read of the toys. The laser dot follows the cursor and a fetched ball is carried back to it; the
/// toys only ever READ the position (no SetCursorPos, no clip, no hook). Called only while a toy is out.
/// </summary>
public static class ToyPointer
{
    public static bool TryRead(out PxPoint point)
    {
        if (PInvoke.GetCursorPos(out var p))
        {
            point = new PxPoint(p.X, p.Y);
            return true;
        }
        point = default;
        return false;
    }
}
