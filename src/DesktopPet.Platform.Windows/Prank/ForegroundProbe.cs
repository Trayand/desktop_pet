using DesktopPet.Core.Prank;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DesktopPet.Platform.Windows.Prank;

/// <summary>
/// Token elevation of a process by pid. null means unknown (open or query failed or was denied); callers must
/// treat null as elevated (D-12).
/// </summary>
public static class ElevationProbe
{
    public static bool? IsElevated(int pid, Func<int, bool?>? tokenReader = null)
        => (tokenReader ?? ReadRealToken)(pid);

    private static unsafe bool? ReadRealToken(int pid)
    {
        HANDLE process = default, token = default;
        try
        {
            process = PInvoke.OpenProcess(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (process.IsNull) return null;
            if (!PInvoke.OpenProcessToken(process, TOKEN_ACCESS_MASK.TOKEN_QUERY, &token)) return null;
            TOKEN_ELEVATION elevation = default;
            uint returned = 0;
            if (!PInvoke.GetTokenInformation(token, TOKEN_INFORMATION_CLASS.TokenElevation, &elevation,
                    (uint)sizeof(TOKEN_ELEVATION), &returned)) return null;
            return elevation.TokenIsElevated != 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
        finally
        {
            if (!token.IsNull) PInvoke.CloseHandle(token);
            if (!process.IsNull) PInvoke.CloseHandle(process);
        }
    }
}

/// <summary>PRANK-07 gate input: SM_REMOTESESSION. A failed read is reported as remote (fail-closed).</summary>
public static class SessionProbe
{
    public static bool IsRemote(Func<int>? metricReader = null)
    {
        try
        {
            var v = (metricReader ?? (() => PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_REMOTESESSION)))();
            return v != 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException)
        {
            return true;
        }
    }
}

/// <summary>
/// Foreground safety probe (D-12, D-05). Reads only the foreground window's class name and pid; never a title.
/// Priority: PromptOnScreen, Elevated, Unknown, Safe.
/// </summary>
public sealed class ForegroundProbe : IForegroundProbe
{
    public const string CredentialHostClass = "Credential Dialog Xaml Host";

    private readonly Func<(int Pid, string ClassName)?> _readForeground;
    private readonly Func<bool> _inputDesktopOpenable;
    private readonly Func<int, bool?> _tokenReader;

    public ForegroundProbe(
        Func<(int Pid, string ClassName)?>? readForeground = null,
        Func<bool>? inputDesktopOpenable = null,
        Func<int, bool?>? tokenReader = null)
    {
        _readForeground = readForeground ?? ReadRealForeground;
        _inputDesktopOpenable = inputDesktopOpenable ?? RealInputDesktopOpenable;
        _tokenReader = tokenReader ?? (pid => ElevationProbe.IsElevated(pid));
    }

    public ForegroundState Probe()
    {
        (int Pid, string ClassName)? fg;
        try { fg = _readForeground(); }
        catch (Exception ex) when (ex is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException) { fg = null; }

        bool desktopOk;
        try { desktopOk = _inputDesktopOpenable(); }
        catch (Exception ex) when (ex is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException) { desktopOk = false; }

        if (!desktopOk) return ForegroundState.PromptOnScreen;
        if (fg is { } f && string.Equals(f.ClassName, CredentialHostClass, StringComparison.Ordinal))
            return ForegroundState.PromptOnScreen;
        if (fg is null) return ForegroundState.Unknown;

        var elevated = _tokenReader(fg.Value.Pid);
        return elevated is null or true ? ForegroundState.Elevated : ForegroundState.Safe;
    }

    private static unsafe (int Pid, string ClassName)? ReadRealForeground()
    {
        var hwnd = PInvoke.GetForegroundWindow();
        if (hwnd.IsNull) return null;
        uint pid = 0;
        if (PInvoke.GetWindowThreadProcessId(hwnd, &pid) == 0 || pid == 0) return null;
        char* buf = stackalloc char[128];
        var n = PInvoke.GetClassName(hwnd, buf, 128);
        return ((int)pid, n > 0 ? new string(buf, 0, n) : string.Empty);
    }

    private static bool RealInputDesktopOpenable()
    {
        var desk = PInvoke.OpenInputDesktop(0, false, (global::Windows.Win32.System.StationsAndDesktops.DESKTOP_ACCESS_FLAGS)0x0100);
        if (desk.IsNull) return false;
        PInvoke.CloseDesktop(desk);
        return true;
    }
}
