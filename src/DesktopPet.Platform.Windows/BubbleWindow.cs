using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using DesktopPet.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Speech-bubble layered window. Routine bubbles are click-through (WS_EX_TRANSPARENT, Pitfall 9, T-05-26);
/// the quit bubble is interactive and hit-tests the Bye and Stay regions by client coordinates on
/// WM_LBUTTONUP. Never takes focus, handles no key messages and registers no hotkey (D-14, T-05-29).
/// UI-thread only.
/// </summary>
public sealed unsafe class BubbleWindow : IDisposable
{
    public const string ClassName = "DesktopPet.BubbleWindow";

    private delegate LRESULT WndProcDelegate(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam);

    // Pitfall 3: the delegate must live for the whole process or the native callback dangles.
    private static readonly WndProcDelegate s_wndProc = StaticWndProc;
    private static readonly ConcurrentDictionary<nint, BubbleWindow> s_windows = new();
    private const uint IDC_ARROW_ID = 32512;

    private readonly LayeredSpriteWindow _sprite;
    private QuitRegions _regions;
    private bool _hasRegions;
    private bool _disposed;

    private BubbleWindow(LayeredSpriteWindow sprite, bool interactive)
    {
        _sprite = sprite;
        IsInteractive = interactive;
    }

    public bool IsInteractive { get; }

    public nint Hwnd => _sprite.Hwnd;

    /// <summary>Raised on a left click inside the Bye or Stay region (interactive windows only).</summary>
    public event Action<QuitChoice>? Chosen;

    public static BubbleWindow Create(bool interactive)
    {
        var sprite = LayeredSpriteWindow.Create(ClassName,
            Marshal.GetFunctionPointerForDelegate(s_wndProc),
            interactive ? default : WINDOW_EX_STYLE.WS_EX_TRANSPARENT, IDC_ARROW_ID);
        var w = new BubbleWindow(sprite, interactive);
        s_windows[sprite.Hwnd] = w;
        return w;
    }

    public void SetRegions(QuitRegions regions)
    {
        _regions = regions;
        _hasRegions = true;
    }

    /// <summary>Pushes the frame and position (one UpdateLayeredWindow); shows without activating.</summary>
    public void Present(FrameBuffer frame, PxPoint topLeft)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _sprite.Present(frame, topLeft);
    }

    private static LRESULT StaticWndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        switch (msg)
        {
            case PInvoke.WM_MOUSEACTIVATE:
                return new LRESULT((nint)PInvoke.MA_NOACTIVATE);
            case PInvoke.WM_NCHITTEST:
                return new LRESULT((nint)PInvoke.HTCLIENT);
            case PInvoke.WM_LBUTTONUP:
                if (s_windows.TryGetValue((nint)hwnd.Value, out var w) && w.IsInteractive && w._hasRegions)
                {
                    // Client coordinates: signed 16-bit low and high words of lParam, never the global cursor.
                    var raw = (long)lParam.Value;
                    var x = (short)(raw & 0xFFFF);
                    var y = (short)((raw >> 16) & 0xFFFF);
                    var choice = BubbleLayout.HitTest(w._regions, x, y);
                    if (choice != QuitChoice.None) Safe(w.Chosen, choice);
                }
                return new LRESULT(0);
        }
        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }

    // A managed exception unwinding through the unmanaged wndproc frame is fatal: log without coordinates and swallow.
    private static void Safe(Action<QuitChoice>? handler, QuitChoice arg)
    {
        if (handler is null) return;
        try { handler(arg); }
        catch (Exception ex)
        {
            DesktopPet.Core.Logging.LocalLog.Default.Write("ERROR", "BubbleWindow handler failed", ex);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        s_windows.TryRemove(_sprite.Hwnd, out _);
        _sprite.Dispose();
    }
}
