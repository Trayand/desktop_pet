using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace DesktopPet.Core.Persistence;

/// <summary>Atomic JSON load/save for settings.json and state.json with a size cap and .bad recovery (SHELL-05).</summary>
public sealed class StateStore
{
    public const long MaxFileBytes = 64 * 1024;

    private readonly string _root;
    private readonly Func<DateTimeOffset>? _clock;
    private readonly Logging.LocalLog? _log;
    private int _futureVersion;

    public StateStore(string root, Func<DateTimeOffset>? clock = null, Logging.LocalLog? log = null)
    {
        _root = root;
        _clock = clock;
        _log = log;
    }

    /// <summary>True after LoadSettings met a newer schema; cleared by the next SaveSettings (D-22).</summary>
    public bool SettingsFromFutureSchema => _futureVersion > 0;

    private DateTimeOffset Now => _clock?.Invoke() ?? DateTimeOffset.UtcNow;

    private string StatePath => Path.Combine(_root, "state.json");
    private string SettingsPath => Path.Combine(_root, "settings.json");

    public void EnsureFilesExist()
    {
        Directory.CreateDirectory(_root);
        if (!File.Exists(StatePath)) SaveState(DefaultState());
        if (!File.Exists(SettingsPath)) SaveSettings(AppSettingsFile.Defaults);
    }

    public PetStateFile LoadState()
    {
        var s = Load(StatePath, DesktopPetJsonContext.Default.PetStateFile, f => f.SchemaVersion,
            v => v == 1 || v == NeedsMigration.CurrentSchema);
        if (s is null) return DefaultState();
        var now = Now;
        // D-19: a v1 file is upgraded in memory only; it is never renamed or rewritten here.
        if (s.SchemaVersion == 1) s = NeedsMigration.Upgrade(s, now);
        return NeedsMigration.Sanitize(s, now);
    }

    public void SaveState(PetStateFile s) =>
        Save(StatePath, s with { SchemaVersion = NeedsMigration.CurrentSchema }, DesktopPetJsonContext.Default.PetStateFile);

    private PetStateFile DefaultState() => NeedsMigration.Upgrade(new PetStateFile(1, null, null), Now);

    public AppSettingsFile LoadSettings()
    {
        try
        {
            var fi = new FileInfo(SettingsPath);
            if (!fi.Exists) return AppSettingsFile.Defaults;
            if (fi.Length > MaxFileBytes) throw new InvalidDataException("file too large");
            var raw = JsonSerializer.Deserialize(File.ReadAllText(SettingsPath), DesktopPetJsonContext.Default.AppSettingsFile);
            if (raw is null || raw.SchemaVersion < 1) throw new InvalidDataException("bad schema");
            if (raw.SchemaVersion > AppSettingsFile.CurrentSchema)
            {
                // D-22/T-03: never rename or rewrite a newer file; keep a one-time backup on the first save.
                _futureVersion = raw.SchemaVersion;
                _log?.Write("WARN", "settings.json has newer schema " + raw.SchemaVersion + "; using defaults");
                return AppSettingsFile.Defaults;
            }
            return SettingsMigration.Normalize(raw);
        }
        catch (Exception ex) when (ex is JsonException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            try { File.Move(SettingsPath, SettingsPath + ".bad", overwrite: true); }
            catch (Exception moveEx) when (moveEx is IOException or UnauthorizedAccessException) { }
            return AppSettingsFile.Defaults;
        }
    }

    public void SaveSettings(AppSettingsFile s)
    {
        if (_futureVersion > 0)
        {
            try
            {
                var bak = SettingsPath + ".v" + _futureVersion + ".bak";
                if (File.Exists(SettingsPath) && !File.Exists(bak)) File.Copy(SettingsPath, bak);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _log?.Write("WARN", "settings backup copy failed");
            }
            _futureVersion = 0;
        }
        Save(SettingsPath, SettingsMigration.Normalize(s), DesktopPetJsonContext.Default.AppSettingsFile);
    }

    internal static T? Load<T>(string path, JsonTypeInfo<T> info, Func<T, int> schema, Func<int, bool> accepts) where T : class
    {
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists) return null;
            if (fi.Length > MaxFileBytes) throw new InvalidDataException("file too large");
            var value = JsonSerializer.Deserialize(File.ReadAllText(path), info);
            if (value is null || !accepts(schema(value))) throw new InvalidDataException("bad schema");
            return value;
        }
        catch (Exception ex) when (ex is JsonException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            try { File.Move(path, path + ".bad", overwrite: true); }
            catch (Exception moveEx) when (moveEx is IOException or UnauthorizedAccessException) { }
            return null;
        }
    }

    internal static void Save<T>(string path, T value, JsonTypeInfo<T> info)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(fs, value, info);
            fs.Flush(true); // T-04: durable before the atomic replace
        }
        File.Move(tmp, path, overwrite: true); // atomic replace on NTFS
    }
}
