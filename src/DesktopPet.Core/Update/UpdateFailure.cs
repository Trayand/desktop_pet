namespace DesktopPet.Core.Update;

public enum UpdateFailureKind { Offline, Locked, VerificationFailed, NotInstalled, Other }

/// <summary>
/// Classifies update exceptions by type-name suffix so Core never references the updater library (the real
/// names are confirmed against the DLL in 08-06).
/// </summary>
public static class UpdateFailure
{
    public static UpdateFailureKind Classify(Exception ex)
    {
        var offline = false;
        for (Exception? e = ex; e is not null; e = e.InnerException)
        {
            var name = e.GetType().FullName ?? e.GetType().Name;
            if (name.EndsWith("NotInstalledException", StringComparison.Ordinal)) return UpdateFailureKind.NotInstalled;
            if (name.EndsWith("ChecksumFailedException", StringComparison.Ordinal)) return UpdateFailureKind.VerificationFailed;
            if (name.EndsWith("AcquireLockFailedException", StringComparison.Ordinal)) return UpdateFailureKind.Locked;
            if (e is HttpRequestException or System.Net.Sockets.SocketException or TaskCanceledException
                or OperationCanceledException) offline = true;
        }
        return offline ? UpdateFailureKind.Offline : UpdateFailureKind.Other;
    }
}
