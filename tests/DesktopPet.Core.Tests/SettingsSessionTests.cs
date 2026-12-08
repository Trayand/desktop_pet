using DesktopPet.Core.Persistence;
using DesktopPet.Core.Settings;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class SettingsSessionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dp-sess-" + Guid.NewGuid().ToString("N"));
    private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public SettingsSessionTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private SettingsSession Make(string? root = null) => new(new StateStore(root ?? _dir), () => _now);

    [Fact]
    public void EmptyFolderGivesDefaults() => Assert.Equal(AppSettingsFile.Defaults, Make().Current);

    [Fact]
    public void SavedFileIsLoaded()
    {
        var s = Make();
        s.TryUpdate(x => x with { PetScale = 150 }, out _);
        Assert.Equal(150, Make().Current.PetScale);
    }

    [Fact]
    public void UpdateAppliesPersistsAndRaisesChanged()
    {
        var s = Make();
        var n = 0;
        AppSettingsFile? prev = null;
        s.Changed += (p, _) => { n++; prev = p; };
        Assert.True(s.TryUpdate(x => x with { PetScale = 150 }, out var err));
        Assert.Null(err);
        Assert.Equal(150, s.Current.PetScale);
        Assert.Equal(1, n);
        Assert.Equal(100, prev!.PetScale);
        Assert.Equal(150, new StateStore(_dir).LoadSettings().PetScale);
    }

    [Fact]
    public void EqualUpdateDoesNotNotifyOrWrite()
    {
        var s = Make();
        var n = 0;
        s.Changed += (_, _) => n++;
        Assert.True(s.TryUpdate(x => x with { Bubbles = true }, out _));
        Assert.Equal(0, n);
        Assert.False(File.Exists(Path.Combine(_dir, "settings.json")));
    }

    [Fact]
    public void OutOfRangeIsNormalised()
    {
        var s = Make();
        s.TryUpdate(x => x with { PetScale = 999 }, out _);
        Assert.Equal(200, s.Current.PetScale);
    }

    [Fact]
    public void SaveFailureLeavesCurrentAndHidesPath()
    {
        var file = Path.Combine(_dir, "blocker");
        File.WriteAllText(file, "x");
        var s = Make(Path.Combine(file, "sub"));
        var n = 0;
        s.Changed += (_, _) => n++;
        Assert.False(s.TryUpdate(x => x with { PetScale = 150 }, out var err));
        Assert.Equal("Could not save settings.", err);
        Assert.Equal(100, s.Current.PetScale);
        Assert.Equal(0, n);
    }

    [Fact]
    public void ThrowingSubscriberDoesNotStopOthers()
    {
        var s = Make();
        var n = 0;
        s.Changed += (_, _) => throw new InvalidOperationException();
        s.Changed += (_, _) => n++;
        Assert.True(s.TryUpdate(x => x with { PetScale = 150 }, out _));
        Assert.Equal(1, n);
    }

    [Fact]
    public void ArmExpiresAfterFiveSeconds()
    {
        var s = Make();
        s.ArmReset();
        Assert.True(s.IsResetArmed);
        _now = _now.AddSeconds(4.9);
        Assert.True(s.IsResetArmed);
        _now = _now.AddSeconds(0.1);
        Assert.False(s.IsResetArmed);
    }

    [Fact]
    public void ConfirmUnarmedOrExpiredDoesNothing()
    {
        var s = Make();
        s.TryUpdate(x => x with { PetScale = 150 }, out _);
        Assert.False(s.ConfirmReset(out _));
        s.ArmReset();
        _now = _now.AddSeconds(5);
        Assert.False(s.ConfirmReset(out _));
        Assert.Equal(150, s.Current.PetScale);
    }

    [Fact]
    public void ConfirmResetsKeepingFirstRunDoneThenDisarms()
    {
        var s = Make();
        s.TryUpdate(x => x with
        {
            FirstRunDone = true, ConfirmQuit = false, PetScale = 150, Activity = "chaotic", Bubbles = false,
            Chase = false, Sound = new SoundSettings(true, 80), StartWithWindows = true,
            PanicHotkey = "Ctrl+Alt+F9", AutoUpdate = false,
            Pranks = new PrankSettings(true, true, true, true, true, true),
        }, out _);
        var n = 0;
        s.Changed += (_, _) => n++;
        s.ArmReset();
        Assert.True(s.ConfirmReset(out var err));
        Assert.Null(err);
        var c = s.Current;
        Assert.True(c.FirstRunDone);
        Assert.True(c.ConfirmQuit);
        Assert.Equal(100, c.PetScale);
        Assert.Equal("normal", c.Activity);
        Assert.True(c.Bubbles);
        Assert.True(c.Chase);
        Assert.Equal(new SoundSettings(false, 50), c.Sound);
        Assert.Null(c.Skin);
        Assert.Equal("Ctrl+Alt+Shift+P", c.PanicHotkey);
        Assert.False(c.StartWithWindows);
        Assert.True(c.AutoUpdate);
        // D-06: reset clears every acknowledgement and turns every toggle off.
        Assert.Equal(new PrankSettings(false, false, false, false, false, false), c.Pranks);
        Assert.Equal(1, n);
        Assert.False(s.ConfirmReset(out _));
    }

    [Fact]
    public void ExpressiveAnimationsAppliesLiveOnceAndResetsToTrue()
    {
        var s = Make();
        var n = 0;
        AppSettingsFile? prev = null, next = null;
        s.Changed += (p, c) => { n++; prev = p; next = c; };
        Assert.True(s.TryUpdate(x => x with { ExpressiveAnimations = false }, out _));
        Assert.Equal(1, n);
        Assert.True(prev!.ExpressiveAnimations);
        Assert.False(next!.ExpressiveAnimations);
        Assert.False(new StateStore(_dir).LoadSettings().ExpressiveAnimations);
        s.ArmReset();
        Assert.True(s.ConfirmReset(out _));
        Assert.True(s.Current.ExpressiveAnimations);
    }

    [Fact]
    public void Phase10ReactionFlagsResetToDefaultsAndFirstRunDoneIsKept()
    {
        var s = Make();
        Assert.True(s.TryUpdate(x => x with
        {
            FirstRunDone = true,
            PlayfulDodge = false,
            ReactTimeOfDay = false,
            ReactBattery = false,
            ReactWindows = true,
        }, out _));
        var saved = new StateStore(_dir).LoadSettings();
        Assert.False(saved.PlayfulDodge);
        Assert.True(saved.ReactWindows);
        s.ArmReset();
        Assert.True(s.ConfirmReset(out _));
        Assert.True(s.Current.PlayfulDodge);
        Assert.True(s.Current.ReactTimeOfDay);
        Assert.True(s.Current.ReactBattery);
        Assert.False(s.Current.ReactWindows);
        Assert.True(s.Current.FirstRunDone);
    }

    [Fact]
    public void UpdateDisarms()
    {
        var s = Make();
        s.ArmReset();
        s.TryUpdate(x => x with { PetScale = 150 }, out _);
        Assert.False(s.IsResetArmed);
    }

    [Fact]
    public void ResetNeverTouchesStateJson()
    {
        var path = Path.Combine(_dir, "state.json");
        File.WriteAllText(path, "{\"schemaVersion\":1}");
        var before = File.ReadAllBytes(path);
        var s = Make();
        s.TryUpdate(x => x with { PetScale = 150 }, out _);
        s.ArmReset();
        s.ConfirmReset(out _);
        Assert.Equal(before, File.ReadAllBytes(path));
    }
}
