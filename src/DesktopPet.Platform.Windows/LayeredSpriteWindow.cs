using System.Runtime.InteropServices;
using DesktopPet.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Shared layered sprite HWND core (pet, props, bubbles). Per-pixel alpha comes from the OS
/// (UpdateLayeredWindow with ULW_ALPHA). Never uses SetLayeredWindowAttributes.
/// Single owner of window-class registration. UI-thread only.
/// </summary>
public sealed unsafe class LayeredSpriteWindow : IDisposable
{
    private static readonly object s_classLock = new();
    private static readonly HashSet<string> s_registered = new(StringComparer.Ordinal);

    private readonly HWND _hwnd;
    private HDC _memDc;
    private HBITMAP _dib;
    private HGDIOBJ _oldBitmap;
    private void* _dibBits;
    private int _dibW, _dibH;
    private FrameBuffer? _lastFrame;
    private PxPoint _lastPos;
    private bool _shown;
    private bool _visible = true;
    private bool _everPresented;
    private bool _disposed;

    /// <summary>Test seam: number of UpdateLayeredWindow calls actually issued.</summary>
    internal int UpdateLayeredWindowCalls;

    private LayeredSpriteWindow(HWND hwnd) => _hwnd = hwnd;

    /// <summary>False while hidden by SetVisible(false).</summary>
    public bool IsVisible => _visible;

    public nint Hwnd => _hwnd.Value is var v ? (nint)v : 0;

    /// <summary>
    /// Registers the class once per name (idempotent) and creates the window. The wndProc pointer must come
    /// from a delegate the caller keeps alive for the whole process (Pitfall 3).
    /// </summary>
    internal static LayeredSpriteWindow Create(string className, nint wndProcPointer, WINDOW_EX_STYLE extraExStyle, uint cursorId)
    {
        var hInstance = new HINSTANCE((nint)PInvoke.GetModuleHandle((PCWSTR)null).Value);
        EnsureClassRegistered(className, wndProcPointer, cursorId, hInstance);

        HWND hwnd;
        fixed (char* cls = className)
        {
            hwnd = PInvoke.CreateWindowEx(
                WINDOW_EX_STYLE.WS_EX_LAYERED | WINDOW_EX_STYLE.WS_EX_TOPMOST |
                WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE | extraExStyle,
                cls, null, WINDOW_STYLE.WS_POPUP,
                0, 0, 1, 1, HWND.Null, HMENU.Null, hInstance, null);
        }
        if (hwnd.IsNull) throw new InvalidOperationException("CreateWindowEx failed: " + Marshal.GetLastWin32Error());
        return new LayeredSpriteWindow(hwnd);
    }

    private static void EnsureClassRegistered(string className, nint wndProcPointer, uint cursorId, HINSTANCE hInstance)
    {
        lock (s_classLock)
        {
            if (s_registered.Contains(className)) return;
            fixed (char* cls = className)
            {
                var wc = new WNDCLASSEXW
                {
                    cbSize = (uint)sizeof(WNDCLASSEXW),
                    lpfnWndProc = (delegate* unmanaged[Stdcall]<HWND, uint, WPARAM, LPARAM, LRESULT>)wndProcPointer,
                    hInstance = hInstance,
                    hCursor = PInvoke.LoadCursor(HINSTANCE.Null, (PCWSTR)(char*)cursorId),
                    lpszClassName = cls,
                };
                if (PInvoke.RegisterClassEx(&wc) == 0)
                {
                    const int ERROR_CLASS_ALREADY_EXISTS = 1410;
                    var err = Marshal.GetLastWin32Error();
                    if (err != ERROR_CLASS_ALREADY_EXISTS)
                        throw new InvalidOperationException("RegisterClassEx failed: " + err);
                }
            }
            s_registered.Add(className);
        }
    }

    /// <summary>Pushes the frame and position atomically. First call shows the window without activating it.</summary>
    public void Present(FrameBuffer frame, PxPoint topLeft)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        // Pitfall 7: nothing changed, no syscall.
        if (_shown && ReferenceEquals(frame, _lastFrame) && topLeft == _lastPos) return;

        EnsureDib(frame.Width, frame.Height);
        // Pitfall 1: the full-frame copy overwrites every alpha byte, so no stale alpha leaks into transparent regions.
        frame.Bgra.AsSpan(0, frame.Width * frame.Height * 4).CopyTo(new Span<byte>(_dibBits, frame.Width * frame.Height * 4));

        var blend = new BLENDFUNCTION
        {
            BlendOp = (byte)PInvoke.AC_SRC_OVER,
            BlendFlags = 0,
            SourceConstantAlpha = 255,
            AlphaFormat = (byte)PInvoke.AC_SRC_ALPHA,
        };
        var dst = new System.Drawing.Point(topLeft.X, topLeft.Y);
        var size = new SIZE { cx = frame.Width, cy = frame.Height };
        var src = new System.Drawing.Point(0, 0);
        UpdateLayeredWindowCalls++;
        var ok = PInvoke.UpdateLayeredWindow(_hwnd, HDC.Null, dst, size, _memDc, src,
            default, blend, UPDATE_LAYERED_WINDOW_FLAGS.ULW_ALPHA);
        if (!ok) throw new InvalidOperationException("UpdateLayeredWindow failed: " + Marshal.GetLastWin32Error());

        _everPresented = true;
        if (!_shown && _visible)
        {
            PInvoke.ShowWindow(_hwnd, SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE);
            _shown = true;
        }
        _lastFrame = frame;
        _lastPos = topLeft;
    }

    /// <summary>
    /// Fullscreen safety (D-04): hide with SW_HIDE or show with SW_SHOWNOACTIVATE. The window is never
    /// destroyed or recreated. Show clears the Present dedupe so the next Present redraws.
    /// </summary>
    public void SetVisible(bool visible)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (visible == _visible) return;
        _visible = visible;
        if (!visible)
        {
            PInvoke.ShowWindow(_hwnd, SHOW_WINDOW_CMD.SW_HIDE);
            _shown = false;
            return;
        }
        _lastFrame = null;
        if (_everPresented)
        {
            PInvoke.ShowWindow(_hwnd, SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE);
            _shown = true;
        }
    }

    /// <summary>
    /// One-shot topmost re-assert (D-05): a single non-activating HWND_TOPMOST z-order call with no move or resize.
    /// No-op while hidden or disposed.
    /// </summary>
    public bool ReassertTopmost()
    {
        if (_disposed || !_visible) return false;
        return PInvoke.SetWindowPos(_hwnd, HWND.HWND_TOPMOST, 0, 0, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE);
    }

    private void EnsureDib(int w, int h)
    {
        if (!_dib.IsNull && _dibW == w && _dibH == h) return;

        if (_memDc.IsNull)
        {
            var screen = PInvoke.GetDC(HWND.Null);
            _memDc = PInvoke.CreateCompatibleDC(screen);
            PInvoke.ReleaseDC(HWND.Null, screen);
        }
        if (!_dib.IsNull)
        {
            PInvoke.SelectObject(_memDc, _oldBitmap);
            PInvoke.DeleteObject(_dib);
            _dib = default;
        }

        var bmi = new BITMAPINFO();
        bmi.bmiHeader.biSize = (uint)sizeof(BITMAPINFOHEADER);
        bmi.bmiHeader.biWidth = w;
        bmi.bmiHeader.biHeight = -h; // top-down
        bmi.bmiHeader.biPlanes = 1;
        bmi.bmiHeader.biBitCount = 32;
        bmi.bmiHeader.biCompression = 0; // BI_RGB

        void* bits;
        _dib = PInvoke.CreateDIBSection(_memDc, &bmi, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
        if (_dib.IsNull) throw new InvalidOperationException("CreateDIBSection failed");
        _dibBits = bits;
        _dibW = w; _dibH = h;
        _oldBitmap = PInvoke.SelectObject(_memDc, _dib);
        _lastFrame = null; // force redraw
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        PInvoke.DestroyWindow(_hwnd);
        if (!_memDc.IsNull)
        {
            if (!_dib.IsNull)
            {
                PInvoke.SelectObject(_memDc, _oldBitmap);
                PInvoke.DeleteObject(_dib);
            }
            PInvoke.DeleteDC(_memDc);
        }
    }
}
