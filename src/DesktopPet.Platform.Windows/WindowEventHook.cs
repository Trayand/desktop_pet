using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DesktopPet.Core;
using DesktopPet.Core.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Out-of-context WinEvent hooks with narrow ranges (D-10). Never uses the in-context flag or the global hook API.
/// Must be created on the thread that pumps messages (the UI thread in the app): out-of-context callbacks are
/// delivered through that thread's message loop (Pitfall 10). The native callback is a static function pointer
/// and never throws into the native frame (Pitfall 11).
/// </summary>
public sealed unsafe class WindowEventHook : IDisposable
{
    private const uint FlagOutOfContext = 0x0000;
    private const uint FlagSkipOwnProcess = 0x0002;

    private static readonly object s_gate = new();
    private static WindowEventHook[] s_live = Array.Empty<WindowEventHook>();

    private readonly LocalLog? _log;
    private readonly List<HWINEVENTHOOK> _handles = new();
    private bool _disposed;

    public event Action<uint, long>? EventReceived;

    public WindowEventHook(bool skipOwnProcess = true, LocalLog? log = null)
    {
        _log = log;
        var flags = FlagOutOfContext | (skipOwnProcess ? FlagSkipOwnProcess : 0u);
        (uint Min, uint Max)[] ranges =
        {
            (WinEventIds.ObjectLocationChange, WinEventIds.ObjectLocationChange),
            (WinEventIds.SystemForeground, WinEventIds.SystemMoveSizeEnd),
            (WinEventIds.SystemMinimizeStart, WinEventIds.SystemMinimizeEnd),
            (WinEventIds.ObjectDestroy, WinEventIds.ObjectHide),
            (WinEventIds.ObjectCloaked, WinEventIds.ObjectUncloaked),
            (WinEventIds.SystemDesktopSwitch, WinEventIds.SystemDesktopSwitch),
        };
        foreach (var (min, max) in ranges)
        {
            var h = PInvoke.SetWinEventHook(min, max, HMODULE.Null, &WinEventProc, 0, 0, flags);
            if (!h.IsNull) _handles.Add(h);
            else _log?.Write("WARN", $"SetWinEventHook failed for range {min:X}-{max:X}");
        }
        lock (s_gate)
        {
            var next = new WindowEventHook[s_live.Length + 1];
            Array.Copy(s_live, next, s_live.Length);
            next[^1] = this;
            s_live = next;
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static void WinEventProc(HWINEVENTHOOK hook, uint eventId, HWND hwnd, int idObject, int idChild, uint thread, uint time)
    {
        try
        {
            if (idObject != (int)OBJECT_IDENTIFIER.OBJID_WINDOW || idChild != (int)PInvoke.CHILDID_SELF) return;
            if (hwnd.IsNull) return;
            var root = PInvoke.GetAncestor(hwnd, GET_ANCESTOR_FLAGS.GA_ROOT);
            if (eventId == WinEventIds.ObjectDestroy)
            {
                if (!root.IsNull && root.Value != hwnd.Value) return;
            }
            else if (root.Value != hwnd.Value) return;

            var live = s_live;
            foreach (var inst in live) inst.Dispatch(eventId, (long)hwnd.Value);
        }
        catch (Exception)
        {
            // never let an exception cross the native boundary
        }
    }

    private void Dispatch(uint eventId, long hwnd)
    {
        if (_disposed) return;
        var handler = EventReceived;
        if (handler is null) return;
        foreach (var d in handler.GetInvocationList())
        {
            try { ((Action<uint, long>)d)(eventId, hwnd); }
            catch (Exception ex)
            {
                try { _log?.Write("ERROR", $"WinEvent subscriber failed for event {eventId}", ex); } catch (Exception) { }
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        lock (s_gate)
        {
            s_live = s_live.Where(x => !ReferenceEquals(x, this)).ToArray();
        }
        foreach (var h in _handles)
        {
            try { PInvoke.UnhookWinEvent(h); } catch (Exception) { }
        }
        _handles.Clear();
    }
}
