using DesktopPet.Core.Persistence;
using DesktopPet.Core.Update;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class UpdateStateOverlayTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dpet-" + Guid.NewGuid().ToString("N"));

    public UpdateStateOverlayTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    [Fact]
    public void Initial_values_and_setters()
    {
        var o = new UpdateStateOverlay("0.1.0", null);
        o.Skipped.ShouldBe("0.1.0");
        o.LastNotified.ShouldBeNull();
        o.SetLastNotified("0.2.0");
        o.SetSkipped("0.3.0");
        o.LastNotified.ShouldBe("0.2.0");
        o.Skipped.ShouldBe("0.3.0");
    }

    [Fact]
    public void Apply_replaces_both_fields()
    {
        var o = new UpdateStateOverlay("a", "b");
        var r = o.Apply(new PetStateFile(2, 1, 2, SkippedUpdateVersion: "x", LastNotifiedVersion: "y"));
        r.SkippedUpdateVersion.ShouldBe("a");
        r.LastNotifiedVersion.ShouldBe("b");
        r.PetX.ShouldBe(1);
    }

    [Fact]
    public void Stale_startup_snapshot_cannot_erase_in_session_writes()
    {
        var store = new StateStore(_dir, () => Now);
        store.EnsureFilesExist();
        var snapshot = store.LoadState(); // startup snapshot with null update fields
        snapshot.SkippedUpdateVersion.ShouldBeNull();
        var overlay = new UpdateStateOverlay(snapshot.SkippedUpdateVersion, snapshot.LastNotifiedVersion);

        overlay.SetSkipped("0.1.1");
        overlay.SetLastNotified("0.1.2");

        store.SaveState(overlay.Apply(snapshot with { PetX = 50, PetY = 60 }));
        var afterPosition = store.LoadState();
        afterPosition.SkippedUpdateVersion.ShouldBe("0.1.1");
        afterPosition.LastNotifiedVersion.ShouldBe("0.1.2");
        afterPosition.PetX.ShouldBe(50);

        store.SaveState(overlay.Apply(snapshot with { Hunger = 12 }));
        var afterNeeds = store.LoadState();
        afterNeeds.SkippedUpdateVersion.ShouldBe("0.1.1");
        afterNeeds.LastNotifiedVersion.ShouldBe("0.1.2");
        afterNeeds.Hunger.ShouldBe(12);
    }

    [Fact]
    public async Task Concurrent_set_and_apply_never_throw()
    {
        var o = new UpdateStateOverlay(null, null);
        var snap = new PetStateFile(2, 1, 1);
        var tasks = Enumerable.Range(0, 4).Select(i => Task.Run(() =>
        {
            for (var n = 0; n < 5000; n++)
            {
                if (i % 2 == 0) { o.SetSkipped("v" + n); o.SetLastNotified("v" + n); }
                else { _ = o.Apply(snap); _ = o.Skipped; }
            }
        })).ToArray();
        await Task.WhenAll(tasks);
    }
}
