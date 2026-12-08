using DesktopPet.Core.Logging;
using DesktopPet.Core.Persistence;

namespace DesktopPet.Core.Settings;

/// <summary>
/// Live-apply settings session (D-12): every edit is normalised, saved durably and announced.
/// Only settings.json is read or written; pet position is never touched (D-22).
/// </summary>
public sealed class SettingsSession
{
    public const int ResetConfirmSeconds = 5;
    private const string SaveError = "Could not save settings.";

    private readonly StateStore _store;
    private readonly Func<DateTimeOffset> _clock;
    private readonly LocalLog? _log;
    private DateTimeOffset? _armedUntil;

    public SettingsSession(StateStore store, Func<DateTimeOffset> clock, LocalLog? log = null)
    {
        _store = store;
        _clock = clock;
        _log = log;
        Current = SettingsMigration.Normalize(store.LoadSettings());
    }

    public AppSettingsFile Current { get; private set; }

    public event Action<AppSettingsFile, AppSettingsFile>? Changed;

    public bool IsResetArmed => _armedUntil is { } until && _clock() < until;

    public void ArmReset() => _armedUntil = _clock().AddSeconds(ResetConfirmSeconds);

    public void Disarm() => _armedUntil = null;

    public bool TryUpdate(Func<AppSettingsFile, AppSettingsFile> edit, out string? error)
    {
        Disarm();
        return Apply(SettingsMigration.Normalize(edit(Current)), out error);
    }

    public bool ConfirmReset(out string? error)
    {
        error = null;
        var armed = IsResetArmed;
        Disarm();
        if (!armed) return false;
        // Reset must not re-trigger the first-run screen, so FirstRunDone is preserved.
        var next = AppSettingsFile.Defaults with { FirstRunDone = Current.FirstRunDone };
        return Apply(SettingsMigration.Normalize(next), out error);
    }

    private bool Apply(AppSettingsFile next, out string? error)
    {
        error = null;
        var previous = Current;
        if (next == previous) return true;
        try
        {
            _store.SaveSettings(next);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log?.Write("WARN", "settings save failed");
            error = SaveError;
            return false;
        }
        Current = next;
        var handlers = Changed;
        if (handlers is null) return true;
        foreach (var h in handlers.GetInvocationList())
        {
            try { ((Action<AppSettingsFile, AppSettingsFile>)h)(previous, next); }
            catch (Exception ex)
            {
                _log?.Write("ERROR", "settings change handler failed", ex);
            }
        }
        return true;
    }
}
