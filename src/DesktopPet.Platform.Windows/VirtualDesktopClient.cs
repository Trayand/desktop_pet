using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Shell;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Thin wrapper over the documented IVirtualDesktopManager (shobjidl_core.h) (D-01): IsWindowOnCurrentVirtualDesktop,
/// GetWindowDesktopId, MoveWindowToDesktop only. No pin, view or internal interface is referenced.
/// Must be used from the UI thread (an STA already initialized by Avalonia) and is created once by the controller.
/// Every method returns null/false on any failure; no window titles or process names are read or logged.
/// Writes touch only the pet's own window handle (D-07).
/// </summary>
public sealed unsafe class VirtualDesktopClient : IDisposable
{
    private IVirtualDesktopManager* _mgr;

    public VirtualDesktopClient()
    {
        try
        {
            var clsid = typeof(VirtualDesktopManager).GUID;
            var iid = IVirtualDesktopManager.IID_Guid;
            void* p;
            var hr = PInvoke.CoCreateInstance(&clsid, null, CLSCTX.CLSCTX_INPROC_SERVER, &iid, &p);
            if (hr.Succeeded) _mgr = (IVirtualDesktopManager*)p;
        }
        catch (Exception e) when (IsExpected(e))
        {
            _mgr = null;
        }
    }

    private static bool IsExpected(Exception e) =>
        e is COMException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException;

    /// <summary>Null when COM is unavailable or the handle is invalid.</summary>
    public bool? IsOnCurrentDesktop(long hwnd)
    {
        if (_mgr is null || hwnd == 0) return null;
        try
        {
            BOOL on;
            _mgr->IsWindowOnCurrentVirtualDesktop(new HWND((nint)hwnd), &on);
            return on.Value != 0;
        }
        catch (Exception e) when (IsExpected(e)) { return null; }
    }

    public Guid? TryGetDesktopId(long hwnd)
    {
        if (_mgr is null || hwnd == 0) return null;
        try
        {
            Guid id;
            _mgr->GetWindowDesktopId(new HWND((nint)hwnd), &id);
            return id != Guid.Empty ? id : null;
        }
        catch (Exception e) when (IsExpected(e)) { return null; }
    }

    /// <summary>Moves the pet window to the desktop of the foreground window. True only on S_OK.</summary>
    public bool TryMoveToDesktopOf(long petHwnd, long foregroundHwnd)
    {
        if (_mgr is null || petHwnd == 0 || foregroundHwnd == 0) return false;
        try
        {
            if (TryGetDesktopId(foregroundHwnd) is not { } id) return false;
            _mgr->MoveWindowToDesktop(new HWND((nint)petHwnd), &id);
            return true; // projection throws COMException on any failure HRESULT
        }
        catch (Exception e) when (IsExpected(e)) { return false; }
    }

    public void Dispose()
    {
        var m = _mgr;
        _mgr = null;
        if (m is not null)
        {
            try { m->Release(); }
            catch (Exception e) when (IsExpected(e)) { }
        }
    }
}
