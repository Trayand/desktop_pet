using DesktopPet.Core;
using DesktopPet.Core.Prank;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace DesktopPet.Platform.Windows.Prank;

/// <summary>
/// Real cursor adapter (D-04, D-14, D-17). Reads are query-only. The single write, SetCursorPos, is refused
/// before any native call unless the cursor prank is verified. There is no cursor confinement, no hook and no
/// Raw Input; which key or button is down is never recorded.
/// </summary>
public sealed class CursorHost : ICursorPort
{
    private const int VkLButton = 0x01, VkRButton = 0x02;

    private readonly Func<bool> _cursorVerified;
    private readonly Func<int, int, bool>? _nativeSetPos;

    /// <summary>Both seams null means production: the real flag and the real Win32 call.</summary>
    public CursorHost(Func<bool>? cursorVerified = null, Func<int, int, bool>? nativeSetPos = null)
    {
        _cursorVerified = cursorVerified ?? (() => PrankVerification.CursorVerified);
        _nativeSetPos = nativeSetPos;
    }

    public bool TryGetPos(out PxPoint p)
    {
        p = default;
        try
        {
            if (!PInvoke.GetCursorPos(out var pt)) return false;
            p = new PxPoint(pt.X, pt.Y);
            return true;
        }
        catch (Exception ex) when (IsNativeFailure(ex)) { return false; }
    }

    public bool TrySetPos(int x, int y)
    {
        if (!_cursorVerified()) return false; // D-14: refuse before any native call
        try
        {
            return _nativeSetPos is not null ? _nativeSetPos(x, y) : (bool)PInvoke.SetCursorPos(x, y);
        }
        catch (Exception ex) when (IsNativeFailure(ex)) { return false; }
    }

    public unsafe bool TryGetLastInputTick(out uint tick)
    {
        tick = 0;
        try
        {
            var info = new LASTINPUTINFO { cbSize = (uint)sizeof(LASTINPUTINFO) };
            if (!PInvoke.GetLastInputInfo(ref info)) return false;
            tick = info.dwTime;
            return true;
        }
        catch (Exception ex) when (IsNativeFailure(ex)) { return false; }
    }

    public bool TryGetIdle(out TimeSpan idle)
    {
        idle = TimeSpan.Zero;
        if (!IdleProbe.TryGetIdleMs(out var ms)) return false;
        idle = TimeSpan.FromMilliseconds(ms);
        return true;
    }

    public bool AnyKeyDown()
    {
        try
        {
            for (int vk = 0x01; vk <= 0xFE; vk++)
                if ((PInvoke.GetAsyncKeyState(vk) & 0x8000) != 0) return true;
            return false;
        }
        catch (Exception ex) when (IsNativeFailure(ex)) { return true; } // fail-safe: treat as user input
    }

    public bool PrimaryButtonDown()
    {
        try
        {
            return (PInvoke.GetAsyncKeyState(VkLButton) & 0x8000) != 0
                || (PInvoke.GetAsyncKeyState(VkRButton) & 0x8000) != 0;
        }
        catch (Exception ex) when (IsNativeFailure(ex)) { return true; }
    }

    private static bool IsNativeFailure(Exception ex)
        => ex is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException;
}
