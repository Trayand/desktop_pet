using DesktopPet.Core.Tests.Fake;
using DesktopPet.Core.Update;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class UpdateCoordinatorTests
{
    private sealed class FakeSource : IUpdateSource
    {
        public bool Configured = true;
        public UpdateOffer? Offer;
        public Exception? CheckThrows;
        public Exception? DownloadThrows;
        public Exception? ApplyThrows;
        public int Checks, Downloads, Applies;
        public bool IsConfigured => Configured;

        public Task<UpdateOffer?> CheckAsync(CancellationToken ct)
        {
            Interlocked.Increment(ref Checks);
            if (CheckThrows is not null) throw CheckThrows;
            return Task.FromResult(Offer);
        }

        public Task DownloadAsync(UpdateOffer offer, CancellationToken ct)
        {
            Interlocked.Increment(ref Downloads);
            if (DownloadThrows is not null) throw DownloadThrows;
            return Task.CompletedTask;
        }

        public void ApplyOnExit(UpdateOffer offer)
        {
            Applies++;
            if (ApplyThrows is not null) throw ApplyThrows;
        }
    }

    private sealed class Rig
    {
        public readonly FakeSource Source = new();
        public bool Auto = true;
        public string? Skipped;
        public string? Notified;
        public readonly List<(string Level, string Text)> Logs = new();
        public readonly UpdateCoordinator C;

        public Rig(string current = "0.1.0")
        {
            C = new UpdateCoordinator(Source, () => new DateTimeOffset(2026, 11, 7, 0, 0, 0, TimeSpan.Zero),
                () => Auto, () => Skipped, v => Skipped = v, () => Notified, v => Notified = v,
                (l, t) => { lock (Logs) Logs.Add((l, t)); }, current);
        }
    }

    private static UpdateOffer Offer(string v) => new(v, new object());

    [Fact]
    public async Task Not_configured_makes_no_source_call()
    {
        var r = new Rig();
        r.Source.Configured = false;
        (await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken)).ShouldBe(UpdateCadence.Interval);
        r.C.Status.ShouldBe(UpdateStatus.NotConfigured);
        r.Source.Checks.ShouldBe(0);
        r.C.StatusText.ShouldBe("Updates are not configured in this build");
    }

    [Fact]
    public async Task Auto_update_off_makes_no_source_call_even_when_manual()
    {
        var r = new Rig { Auto = false };
        await r.C.RunCheckAsync(true, TestContext.Current.CancellationToken);
        r.C.Status.ShouldBe(UpdateStatus.Off);
        r.Source.Checks.ShouldBe(0);
    }

    [Fact]
    public async Task Null_offer_is_up_to_date_and_resets_failures()
    {
        var r = new Rig();
        r.Source.CheckThrows = new HttpRequestException();
        (await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken)).ShouldBe(TimeSpan.FromMinutes(15));
        r.Source.CheckThrows = null;
        (await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken)).ShouldBe(UpdateCadence.Interval);
        r.C.Status.ShouldBe(UpdateStatus.UpToDate);
        r.Source.CheckThrows = new HttpRequestException();
        (await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken)).ShouldBe(TimeSpan.FromMinutes(15));
    }

    [Fact]
    public async Task Offer_equal_to_skipped_is_not_downloaded()
    {
        var r = new Rig { Skipped = "0.2.0" };
        r.Source.Offer = Offer("0.2.0");
        await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken);
        r.Source.Downloads.ShouldBe(0);
        r.C.Status.ShouldBe(UpdateStatus.UpToDate);
    }

    [Fact]
    public async Task Download_ok_stages_the_version()
    {
        var r = new Rig();
        r.Source.Offer = Offer("0.2.0");
        (await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken)).ShouldBe(UpdateCadence.Interval);
        r.C.Status.ShouldBe(UpdateStatus.Staged);
        r.C.StagedVersion.ShouldBe("0.2.0");
        r.C.LastCheckUtc.ShouldNotBeNull();
        r.C.StatusText.ShouldBe("Version 0.2.0 is ready and installs when you quit");
        r.Logs.ShouldContain(l => l.Level == "INFO");
    }

    [Fact]
    public async Task Checksum_failure_skips_the_version_and_logs_error()
    {
        var r = new Rig();
        r.Source.Offer = Offer("0.2.0");
        r.Source.DownloadThrows = new ChecksumFailedException();
        (await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken)).ShouldBe(UpdateCadence.Interval);
        r.C.Status.ShouldBe(UpdateStatus.VerificationFailed);
        r.C.StagedVersion.ShouldBeNull();
        r.Skipped.ShouldBe("0.2.0");
        r.Logs.ShouldContain(l => l.Level == "ERROR");
        r.C.StatusText.ShouldBe("Update failed verification; still on v0.1.0");

        // and the skipped version is never downloaded again
        r.Source.DownloadThrows = null;
        await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken);
        r.Source.Downloads.ShouldBe(1);
    }

    [Fact]
    public async Task Offline_back_off_steps_up_then_resets()
    {
        var r = new Rig();
        r.Source.CheckThrows = new HttpRequestException();
        (await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken)).ShouldBe(TimeSpan.FromMinutes(15));
        r.C.Status.ShouldBe(UpdateStatus.CheckFailedOffline);
        (await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken)).ShouldBe(TimeSpan.FromHours(1));
        (await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken)).ShouldBe(TimeSpan.FromHours(6));
        (await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken)).ShouldBe(TimeSpan.FromHours(6));
        r.Logs.ShouldAllBe(l => l.Level == "WARN");
        r.Source.CheckThrows = null;
        await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken);
        r.Source.CheckThrows = new HttpRequestException();
        (await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken)).ShouldBe(TimeSpan.FromMinutes(15));
    }

    [Fact]
    public async Task Offline_during_download_backs_off()
    {
        var r = new Rig();
        r.Source.Offer = Offer("0.2.0");
        r.Source.DownloadThrows = new HttpRequestException();
        (await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken)).ShouldBe(TimeSpan.FromMinutes(15));
        r.C.Status.ShouldBe(UpdateStatus.CheckFailedOffline);
        r.C.StagedVersion.ShouldBeNull();
    }

    [Fact]
    public async Task Not_installed_disables_for_good()
    {
        var r = new Rig();
        r.Source.CheckThrows = new NotInstalledException();
        (await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken)).ShouldBeNull();
        r.C.Status.ShouldBe(UpdateStatus.Disabled);
        r.Source.CheckThrows = null;
        (await r.C.RunCheckAsync(true, TestContext.Current.CancellationToken)).ShouldBeNull();
        r.Source.Checks.ShouldBe(1);
        r.C.StatusText.ShouldBe("Updates work in the installed version");
    }

    [Fact]
    public async Task Notification_once_per_version_and_not_while_busy()
    {
        var r = new Rig();
        r.C.TakeNotification(false).ShouldBeNull();
        r.Source.Offer = Offer("0.2.0");
        await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken);
        r.C.TakeNotification(true).ShouldBeNull();
        r.Notified.ShouldBeNull();
        r.C.TakeNotification(false).ShouldBe("0.2.0");
        r.Notified.ShouldBe("0.2.0");
        r.C.TakeNotification(false).ShouldBeNull();
    }

    [Fact]
    public async Task Notification_not_repeated_after_restart()
    {
        var r = new Rig { Notified = "0.2.0" };
        r.Source.Offer = Offer("0.2.0");
        await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken);
        r.C.Status.ShouldBe(UpdateStatus.Staged);
        r.C.TakeNotification(false).ShouldBeNull();
    }

    [Fact]
    public async Task Apply_on_quit_once_only_when_staged()
    {
        var r = new Rig();
        r.C.ApplyOnQuit();
        r.Source.Applies.ShouldBe(0);
        r.Source.Offer = Offer("0.2.0");
        await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken);
        r.C.ApplyOnQuit();
        r.C.ApplyOnQuit();
        r.Source.Applies.ShouldBe(1);
    }

    [Fact]
    public async Task Apply_on_quit_swallows_source_exception()
    {
        var r = new Rig();
        r.Source.Offer = Offer("0.2.0");
        r.Source.ApplyThrows = new InvalidOperationException("boom");
        await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken);
        Should.NotThrow(() => r.C.ApplyOnQuit());
        r.Logs.ShouldContain(l => l.Level == "ERROR");
    }

    [Theory]
    [InlineData("0.1.0", "0.1.0")]
    [InlineData("0.1.0", "0.0.9")]
    [InlineData("1.0.0", "1.0.0-beta.1")]
    [InlineData("1.0.0", "1.0.0")]
    public async Task Offer_not_greater_than_current_is_ignored(string current, string offered)
    {
        var r = new Rig(current);
        r.Source.Offer = Offer(offered);
        await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken);
        r.Source.Downloads.ShouldBe(0);
        r.C.Status.ShouldBe(UpdateStatus.UpToDate);
    }

    [Theory]
    [InlineData("1.0.0-beta.1", "1.0.0")]
    [InlineData("1.0.0-beta.1", "1.0.0-beta.2")]
    [InlineData("1.0.0-alpha", "1.0.0-beta")]
    [InlineData("0.9.9", "0.10.0")]
    public async Task Greater_offer_is_downloaded(string current, string offered)
    {
        var r = new Rig(current);
        r.Source.Offer = Offer(offered);
        await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken);
        r.Source.Downloads.ShouldBe(1);
    }

    [Fact]
    public async Task Garbage_offer_version_is_ignored()
    {
        var r = new Rig();
        r.Source.Offer = Offer("not-a-version");
        await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken);
        r.Source.Downloads.ShouldBe(0);
    }

    [Fact]
    public async Task Caller_cancellation_is_not_a_failure()
    {
        var r = new Rig();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        r.Source.CheckThrows = new OperationCanceledException(cts.Token);
        await Should.ThrowAsync<OperationCanceledException>(() => r.C.RunCheckAsync(false, cts.Token));
        r.C.Status.ShouldNotBe(UpdateStatus.CheckFailedOffline);
        r.Source.CheckThrows = null;
        r.Source.CheckThrows = new HttpRequestException();
        (await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken)).ShouldBe(TimeSpan.FromMinutes(15)); // counter was not advanced
    }

    [Fact]
    public async Task Concurrent_readers_never_throw_or_see_a_torn_pair()
    {
        var r = new Rig();
        r.Source.Offer = Offer("0.2.0");
        var stop = false;
        var readers = Enumerable.Range(0, 4).Select(idx => Task.Run(() =>
        {
            while (!Volatile.Read(ref stop))
            {
                var s = r.C.Current;
                if (s.Status == UpdateStatus.Staged) s.StagedVersion.ShouldBe("0.2.0");
                _ = r.C.StatusText;
                _ = r.C.StagedVersion;
            }
        })).ToArray();
        for (var i = 0; i < 200; i++) await Task.Run(() => r.C.RunCheckAsync(i % 2 == 0, default));
        Volatile.Write(ref stop, true);
        await Task.WhenAll(readers);
    }

    [Fact]
    public async Task Changed_is_raised()
    {
        var r = new Rig();
        var n = 0;
        r.C.Changed += () => n++;
        await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken);
        n.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Logs_carry_no_paths_or_urls()
    {
        var r = new Rig();
        r.Source.Offer = Offer("0.2.0");
        r.Source.DownloadThrows = new HttpRequestException("https://example.invalid/x C:\\Users\\bob");
        await r.C.RunCheckAsync(false, TestContext.Current.CancellationToken);
        foreach (var l in r.Logs)
        {
            l.Text.ShouldNotContain("http");
            l.Text.ShouldNotContain("\\");
        }
    }
}
