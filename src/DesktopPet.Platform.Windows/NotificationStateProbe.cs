using Windows.Win32;
using Windows.Win32.UI.Shell;

namespace DesktopPet.Platform.Windows;

public enum NotificationState
{
    Unknown, NotDisplayed, Busy, RunningD3dFullScreen, PresentationMode, AcceptsNotifications, QuietTime, App
}

/// <summary>
/// Thin SHQueryUserNotificationState wrapper. Supplementary signal only (D-03): read on demand, never polled,
/// never used to decide hide or show.
/// </summary>
public static unsafe class NotificationStateProbe
{
    public static NotificationState Read()
    {
        try
        {
            var hr = PInvoke.SHQueryUserNotificationState(out var s);
            if (hr.Failed) return NotificationState.Unknown;
            return s switch
            {
                QUERY_USER_NOTIFICATION_STATE.QUNS_NOT_PRESENT => NotificationState.NotDisplayed,
                QUERY_USER_NOTIFICATION_STATE.QUNS_BUSY => NotificationState.Busy,
                QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN => NotificationState.RunningD3dFullScreen,
                QUERY_USER_NOTIFICATION_STATE.QUNS_PRESENTATION_MODE => NotificationState.PresentationMode,
                QUERY_USER_NOTIFICATION_STATE.QUNS_ACCEPTS_NOTIFICATIONS => NotificationState.AcceptsNotifications,
                QUERY_USER_NOTIFICATION_STATE.QUNS_QUIET_TIME => NotificationState.QuietTime,
                QUERY_USER_NOTIFICATION_STATE.QUNS_APP => NotificationState.App,
                _ => NotificationState.Unknown,
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException)
        {
            return NotificationState.Unknown;
        }
    }

    public static bool IsFullscreenLike(NotificationState s) =>
        s is NotificationState.RunningD3dFullScreen or NotificationState.Busy or NotificationState.PresentationMode;

    public static string Format(NotificationState s) => s switch
    {
        NotificationState.NotDisplayed => "not-displayed",
        NotificationState.Busy => "busy",
        NotificationState.RunningD3dFullScreen => "d3d-fullscreen",
        NotificationState.PresentationMode => "presentation",
        NotificationState.AcceptsNotifications => "accepts",
        NotificationState.QuietTime => "quiet",
        NotificationState.App => "app",
        _ => "unknown",
    };
}
