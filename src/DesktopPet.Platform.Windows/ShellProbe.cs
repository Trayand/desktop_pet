using System.Text;
using DesktopPet.Core;
using DesktopPet.Core.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Shell;

namespace DesktopPet.Platform.Windows;

/// <summary>
/// Reads shell facts (auto-hide, taskbar edge, tray presence) and, when DESKTOPPET_PROBE=1, logs them so the
/// owner can confirm rcWork behaviour on their build (D-12, D-26). Off by default.
/// </summary>
public static unsafe class ShellProbe
{
    /// <param name="AbeEdge">Raw ABE_* code: 0 left, 1 top, 2 right, 3 bottom, -1 unknown.</param>
    public readonly record struct TaskbarState(bool AutoHide, int AbeEdge, bool Known);

    private const uint ABM_GETSTATE = 0x4, ABM_GETTASKBARPOS = 0x5, ABS_AUTOHIDE = 0x1;
    private const uint SPI_SETWORKAREA = 47;

    private static readonly Lazy<bool> s_enabled =
        new(() => Environment.GetEnvironmentVariable("DESKTOPPET_PROBE") == "1");

    public static bool Enabled => s_enabled.Value;

    private static HWND FindTray()
    {
        fixed (char* cls = "Shell_TrayWnd")
            return PInvoke.FindWindow(cls, null);
    }

    public static bool IsTrayWindowPresent()
    {
        try { return !FindTray().IsNull; }
        catch (Exception ex) when (ex is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    public static TaskbarState ReadTaskbarState()
    {
        try
        {
            var tray = FindTray();
            if (tray.IsNull) return new TaskbarState(false, -1, false);

            var abd = new APPBARDATA { cbSize = (uint)sizeof(APPBARDATA), hWnd = tray };
            var state = (uint)PInvoke.SHAppBarMessage(ABM_GETSTATE, ref abd);
            var autoHide = (state & ABS_AUTOHIDE) != 0;

            var pos = new APPBARDATA { cbSize = (uint)sizeof(APPBARDATA), hWnd = tray };
            if (PInvoke.SHAppBarMessage(ABM_GETTASKBARPOS, ref pos) == 0)
                return new TaskbarState(autoHide, -1, false);
            var edge = (int)pos.uEdge;
            return edge is >= 0 and <= 3
                ? new TaskbarState(autoHide, edge, true)
                : new TaskbarState(autoHide, -1, false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException)
        {
            return new TaskbarState(false, -1, false);
        }
    }

    public static string FormatSnapshot(string reason, IReadOnlyList<MonitorInfo> monitors)
        => FormatSnapshot(reason, monitors, ReadTaskbarState(), IsTrayWindowPresent());

    private static string FormatSnapshot(string reason, IReadOnlyList<MonitorInfo> monitors, TaskbarState tb, bool trayPresent)
    {
        var sb = new StringBuilder();
        sb.Append("snapshot reason=").Append(reason)
          .Append(" AutoHide=").Append(tb.AutoHide)
          .Append(" AbeEdge=").Append(tb.AbeEdge)
          .Append(" trayPresent=").Append(trayPresent);
        foreach (var m in monitors)
        {
            sb.AppendLine();
            sb.Append("monitor ").Append(m.Index)
              .Append(" rcMonitor=").Append(Rect(m.Bounds))
              .Append(" rcWork=").Append(Rect(m.WorkArea))
              .Append(" dpi=").Append(m.Dpi)
              .Append(" primary=").Append(m.IsPrimary);
        }
        return sb.ToString();
    }

    private static string Rect(PxRect r) => $"({r.Left},{r.Top},{r.Right},{r.Bottom})";

    /// <summary>lParam is printed as a number only; it is never dereferenced (foreign pointer).</summary>
    public static string FormatSettingChange(nuint wParam, nint lParam)
    {
        var name = wParam == SPI_SETWORKAREA ? " SPI_SETWORKAREA" : "";
        return $"WM_SETTINGCHANGE wParam={wParam}{name} lParam={lParam}";
    }

    /// <summary>One title-free diagnostic line (research Pitfall 18): booleans lowercase, unknown desktop as "unknown".</summary>
    public static string FormatWindowProbe(string reason, bool petCloaked, bool? onCurrentDesktop, WindowShellKind fgShell,
        int fullscreenMonitorCount, bool hidden, string quns)
    {
        static string B(bool v) => v ? "true" : "false";
        return $"reason={reason} petCloaked={B(petCloaked)} onCurrentDesktop={(onCurrentDesktop is { } o ? B(o) : "unknown")} "
             + $"fgShell={fgShell} fullscreen={fullscreenMonitorCount} hidden={B(hidden)} quns={quns}";
    }

    /// <summary>D-03: true when the rect-based hide decision and SHQueryUserNotificationState disagree. Diagnostic only.</summary>
    public static bool NotificationDisagreement(bool rectHidden, NotificationState state)
        => rectHidden != NotificationStateProbe.IsFullscreenLike(state);

    public static void LogWindowProbe(string line)
    {
        if (!Enabled) return;
        LocalLog.Default.Write("PROBE", line);
    }

    public static void LogSnapshot(string reason, IReadOnlyList<MonitorInfo> monitors)
    {
        if (!Enabled) return;
        LocalLog.Default.Write("PROBE", FormatSnapshot(reason, monitors));
    }

    public static void LogSettingChange(nuint wParam, nint lParam)
    {
        if (!Enabled) return;
        LocalLog.Default.Write("PROBE", FormatSettingChange(wParam, lParam));
    }
}
