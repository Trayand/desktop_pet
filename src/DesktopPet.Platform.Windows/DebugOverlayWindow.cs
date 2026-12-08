#if DEBUG
using System.Globalization;
using System.Runtime.InteropServices;
using DesktopPet.Core;
using SkiaSharp;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Developer diagnostics (D-08), compiled into Debug builds only. A separate layered window that is fully
/// click-through (WS_EX_TRANSPARENT is fine here because this is NOT the pet window, so nothing drawn here can
/// change the pet's hit area). Shows 3 text lines plus the hit-box (#FF00FF) and window (#00FFFF) outlines.
/// UI-thread only.
/// </summary>
public sealed unsafe class DebugOverlayWindow : IDisposable
{
    public const string ClassName = "DesktopPet.DebugOverlay";

    private delegate LRESULT WndProcDelegate(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam);

    private static readonly WndProcDelegate s_wndProc = StaticWndProc;
    private static readonly object s_classLock = new();
    private static bool s_classRegistered;

    private const int Padding = 8;

    private readonly HWND _hwnd;
    private HDC _memDc;
    private HBITMAP _dib;
    private HGDIOBJ _oldBitmap;
    private void* _dibBits;
    private int _dibW, _dibH;
    private bool _shown;
    private bool _disposed;

    public nint Hwnd => _hwnd.Value is var v ? (nint)v : 0;

    private DebugOverlayWindow(HWND hwnd) => _hwnd = hwnd;

    public static DebugOverlayWindow Create()
    {
        var hInstance = new HINSTANCE((nint)PInvoke.GetModuleHandle((PCWSTR)null).Value);
        EnsureClassRegistered(hInstance);

        HWND hwnd;
        fixed (char* cls = ClassName)
        {
            hwnd = PInvoke.CreateWindowEx(
                WINDOW_EX_STYLE.WS_EX_LAYERED | WINDOW_EX_STYLE.WS_EX_TRANSPARENT | WINDOW_EX_STYLE.WS_EX_TOPMOST |
                WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE,
                cls, null, WINDOW_STYLE.WS_POPUP,
                0, 0, 1, 1, HWND.Null, HMENU.Null, hInstance, null);
        }
        if (hwnd.IsNull) throw new InvalidOperationException("CreateWindowEx (overlay) failed: " + Marshal.GetLastWin32Error());
        return new DebugOverlayWindow(hwnd);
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
                    throw new InvalidOperationException("RegisterClassEx (overlay) failed: " + Marshal.GetLastWin32Error());
            }
            s_classRegistered = true;
        }
    }

    private static LRESULT StaticWndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        if (msg == PInvoke.WM_MOUSEACTIVATE) return new LRESULT((nint)PInvoke.MA_NOACTIVATE);
        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    /// <summary>The 3 text lines of UI-SPEC "Debug Overlay".</summary>
    public static string[] FormatLines(PetDiagnostics d)
    {
        var inv = CultureInfo.InvariantCulture;
        var line1 = d.Fps <= 0
            ? "FPS 0 (idle)"
            : string.Create(inv, $"FPS {d.Fps:0.0}  frame {d.FrameMs:0.0} ms");
        var m = d.Monitor;
        var line2 = string.Create(inv, $"Mon {m.Index} ({m.Bounds.Left},{m.Bounds.Top})  {m.Dpi * 100 / 96}%  scale {d.Scale:0.0}x");
        var state = d.Mode switch { LoopMode.Active => "Active", LoopMode.Paused => "Paused", _ => "Idle" };
        var line3 = string.Create(inv, $"Pos {d.Position.X},{d.Position.Y}  {state}");
        return [line1, line2, line3];
    }

    /// <summary>Draws the snapshot and moves the overlay in one UpdateLayeredWindow call.</summary>
    public void Render(PetDiagnostics d)
    {
        if (_disposed) return;

        var lines = FormatLines(d);
        var k = d.Monitor.Dpi / 96.0;
        using var typeface = SKTypeface.FromFamilyName("Consolas");
        using var font = new SKFont(typeface, (float)(12 * k));
        font.Edging = SKFontEdging.Antialias;
        var metrics = font.Metrics;
        var lineH = (int)Math.Ceiling(metrics.Descent - metrics.Ascent);
        var textW = 0;
        foreach (var l in lines) textW = Math.Max(textW, (int)Math.Ceiling(font.MeasureText(l)));
        var blockW = textW + 2 * Padding;
        var blockH = lineH * lines.Length + 2 * Padding;

        // Above the pet's top-left; below the pet when that would leave the monitor.
        var win = d.WindowRect;
        var blockTop = win.Top - blockH;
        if (blockTop < d.Monitor.Bounds.Top) blockTop = win.Bottom;
        var block = new PxRect(win.Left, blockTop, win.Left + blockW, blockTop + blockH);

        var u = new PxRect(Math.Min(win.Left, block.Left), Math.Min(win.Top, block.Top),
            Math.Max(win.Right, block.Right), Math.Max(win.Bottom, block.Bottom));
        var w = u.Right - u.Left;
        var h = u.Bottom - u.Top;
        EnsureDib(w, h);

        var info = new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
        using (var surface = SKSurface.Create(info, (IntPtr)_dibBits, w * 4))
        {
            var canvas = surface.Canvas;
            canvas.Clear(SKColors.Transparent);

            using var bg = new SKPaint { Color = new SKColor(0, 0, 0, 178), Style = SKPaintStyle.Fill };
            canvas.DrawRect(block.Left - u.Left, block.Top - u.Top, blockW, blockH, bg);

            using var fg = new SKPaint { Color = SKColors.White, IsAntialias = true };
            for (var i = 0; i < lines.Length; i++)
                canvas.DrawText(lines[i], block.Left - u.Left + Padding,
                    block.Top - u.Top + Padding + i * lineH - metrics.Ascent, font, fg);

            DrawOutline(canvas, d.OpaqueRect, u, new SKColor(0xFF, 0x00, 0xFF));
            DrawOutline(canvas, win, u, new SKColor(0x00, 0xFF, 0xFF));
            canvas.Flush();
        }

        var blend = new BLENDFUNCTION
        {
            BlendOp = (byte)PInvoke.AC_SRC_OVER,
            BlendFlags = 0,
            SourceConstantAlpha = 255,
            AlphaFormat = (byte)PInvoke.AC_SRC_ALPHA,
        };
        var dst = new System.Drawing.Point(u.Left, u.Top);
        var size = new SIZE { cx = w, cy = h };
        var src = new System.Drawing.Point(0, 0);
        PInvoke.UpdateLayeredWindow(_hwnd, HDC.Null, dst, size, _memDc, src, default, blend, UPDATE_LAYERED_WINDOW_FLAGS.ULW_ALPHA);

        if (!_shown)
        {
            PInvoke.ShowWindow(_hwnd, SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE);
            _shown = true;
        }
    }

    // 1 physical pixel, no antialiasing, on the outermost pixel row/column of the rect.
    private static void DrawOutline(SKCanvas canvas, PxRect r, PxRect origin, SKColor color)
    {
        if (r.Right <= r.Left || r.Bottom <= r.Top) return;
        using var p = new SKPaint { Color = color, Style = SKPaintStyle.Stroke, StrokeWidth = 1, IsAntialias = false };
        canvas.DrawRect(r.Left - origin.Left + 0.5f, r.Top - origin.Top + 0.5f, r.Right - r.Left - 1, r.Bottom - r.Top - 1, p);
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
        bmi.bmiHeader.biHeight = -h;
        bmi.bmiHeader.biPlanes = 1;
        bmi.bmiHeader.biBitCount = 32;
        bmi.bmiHeader.biCompression = 0;

        void* bits;
        _dib = PInvoke.CreateDIBSection(_memDc, &bmi, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
        if (_dib.IsNull) throw new InvalidOperationException("CreateDIBSection (overlay) failed");
        _dibBits = bits;
        _dibW = w; _dibH = h;
        _oldBitmap = PInvoke.SelectObject(_memDc, _dib);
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
#endif
