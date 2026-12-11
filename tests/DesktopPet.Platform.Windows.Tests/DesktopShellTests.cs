using System.Runtime.InteropServices;
using DesktopPet.Core;
using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;
using DesktopPet.Platform.Windows.Shell;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>
/// Every DesktopShell here is built with a fake source (named sourceFactory:). No test creates a COM object or reads the
/// real desktop; the public-constructor / live-read facts live only in the env-gated DesktopShellReadTests.
/// </summary>
public class DesktopShellTests
{
    private sealed class FakeSource : IShellViewSource
    {
        public RawShellView View = Make(("alpha.txt", 10, 20), ("Beta", 30, 40));
        public Exception? ReadThrows;
        public bool MoveResult = true;
        public PxPoint? Position = new PxPoint(77, 88);
        public int Reads, Moves, Disposed;
        public (int Index, int X, int Y)? LastMove;

        public RawShellView Read()
        {
            Reads++;
            if (ReadThrows is not null) throw ReadThrows;
            return View;
        }

        public bool TryMoveByIndex(int index, int x, int y)
        {
            Moves++;
            LastMove = (index, x, y);
            return MoveResult;
        }

        public PxPoint? PositionByIndex(int index) => Position;
        public void Dispose() => Disposed++;
    }

    private static RawShellView Make(params (string Name, int X, int Y)[] icons)
        => new(icons.Select(i => new RawIcon(i.Name, i.X, i.Y, true)).ToArray(), 75, 80, 70, 75, 48, false, null);

    private sealed class Rig : IDisposable
    {
        public readonly FakeSource Source = new();
        public readonly ShellWorker Worker = new("DesktopPet.Shell", 2, TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(5), false);
        public int FactoryCalls;
        public DesktopShell Shell;

        public Rig(bool verified = false, Func<bool?>? hidden = null)
        {
            Shell = new DesktopShell(
                sourceFactory: () => { FactoryCalls++; return Source; },
                worker: Worker,
                iconsVerified: () => verified,
                hiddenReader: hidden ?? (() => false));
        }

        public void Dispose() => Shell.Dispose();
    }

    [Fact]
    public void ReadSnapshot_hashes_names_and_copies_flags()
    {
        using var r = new Rig(hidden: () => true);
        var res = r.Shell.ReadSnapshot();
        res.Ok.ShouldBeTrue();
        var snap = res.Snapshot!;
        snap.Icons.Count.ShouldBe(2);
        snap.Icons[0].NameHash.ShouldBe(IconNameHash.Compute("alpha.txt"));
        snap.Icons[0].X.ShouldBe(10);
        snap.Icons[0].Y.ShouldBe(20);
        snap.SpacingX.ShouldBe(75);
        snap.DefaultSpacingY.ShouldBe(75);
        snap.IconSizePx.ShouldBe(48);
        snap.AutoArrange.ShouldBeFalse();
        snap.IconsHidden.ShouldBeTrue();
        snap.ToString().ShouldNotContain("alpha");
    }

    [Fact]
    public void ReadSnapshot_caps_at_400_icons()
    {
        using var r = new Rig();
        r.Source.View = Make(Enumerable.Range(0, 450).Select(i => ($"n{i}", i, i)).ToArray());
        r.Shell.ReadSnapshot().Snapshot!.Icons.Count.ShouldBe(DesktopSnapshot.MaxIcons);
    }

    [Fact]
    public void Absent_hidden_value_means_not_hidden()
    {
        using var r = new Rig(hidden: () => null);
        r.Shell.ReadSnapshot().Snapshot!.IconsHidden.ShouldBeFalse();
    }

    [Fact]
    public void Com_exception_maps_to_DeadObject_and_drops_the_source()
    {
        using var r = new Rig();
        r.Source.ReadThrows = new COMException("x", unchecked((int)0x800706BA));
        r.Shell.ReadSnapshot().Failure.ShouldBe(ShellFailure.DeadObject);
        r.Source.Disposed.ShouldBe(1);
    }

    [Theory]
    [InlineData(typeof(InvalidCastException))]
    [InlineData(typeof(NotSupportedException))]
    public void Interface_failures_map_to_Unsupported(Type ex)
    {
        using var r = new Rig();
        r.Source.ReadThrows = (Exception)Activator.CreateInstance(ex)!;
        r.Shell.ReadSnapshot().Failure.ShouldBe(ShellFailure.Unsupported);
    }

    [Fact]
    public void No_interface_com_error_maps_to_Unsupported()
    {
        using var r = new Rig();
        r.Source.ReadThrows = new COMException("x", unchecked((int)0x80004002));
        r.Shell.ReadSnapshot().Failure.ShouldBe(ShellFailure.Unsupported);
    }

    [Fact]
    public void Not_ready_maps_to_NotReady_and_keeps_the_source()
    {
        using var r = new Rig();
        r.Source.ReadThrows = new ShellNotReadyException("none");
        r.Shell.ReadSnapshot().Failure.ShouldBe(ShellFailure.NotReady);
        r.Source.Disposed.ShouldBe(0);
    }

    [Fact]
    public void Invalidate_disposes_the_cached_source_and_the_next_call_recreates_it()
    {
        using var r = new Rig();
        r.Shell.ReadSnapshot();
        r.Shell.ReadSnapshot();
        r.FactoryCalls.ShouldBe(1);
        r.Shell.Invalidate();
        r.Shell.ReadSnapshot().Ok.ShouldBeTrue();
        r.FactoryCalls.ShouldBe(2);
        r.Source.Disposed.ShouldBe(1);
    }

    [Fact]
    public void ReadPosition_returns_the_unique_match_else_NotReady()
    {
        using var r = new Rig();
        var ok = r.Shell.ReadPosition(IconNameHash.Compute("Beta"));
        ok.Ok.ShouldBeTrue();
        ok.Position.ShouldBe(new PxPoint(77, 88));
        r.Shell.ReadPosition(IconNameHash.Compute("missing")).Failure.ShouldBe(ShellFailure.NotReady);
    }

    [Fact]
    public void Unverified_Apply_is_Refused_before_any_job_or_factory_call()
    {
        using var r = new Rig(verified: false);
        var res = r.Shell.MoveIcon(IconNameHash.Compute("alpha.txt"), 1, 2, MovePurpose.Apply);
        res.Failure.ShouldBe(ShellFailure.Refused);
        r.Worker.JobsEnqueued.ShouldBe(0);
        r.FactoryCalls.ShouldBe(0);
        r.Source.Moves.ShouldBe(0);
    }

    [Fact]
    public void Unverified_Restore_is_Refused_the_same_way()
    {
        using var r = new Rig(verified: false);
        var res = r.Shell.MoveIcon(IconNameHash.Compute("alpha.txt"), 1, 2, MovePurpose.Restore);
        res.Failure.ShouldBe(ShellFailure.Refused);
        r.Worker.JobsEnqueued.ShouldBe(0);
        r.FactoryCalls.ShouldBe(0);
    }

    [Theory]
    [InlineData(MovePurpose.Apply)]
    [InlineData(MovePurpose.Restore)]
    public void Verified_seam_moves_by_unique_index_and_reads_back(MovePurpose purpose)
    {
        using var r = new Rig(verified: true);
        var res = r.Shell.MoveIcon(IconNameHash.Compute("Beta"), 5, 6, purpose);
        res.Ok.ShouldBeTrue();
        res.ReadBack.ShouldBe(new PxPoint(77, 88));
        r.Source.LastMove.ShouldBe((1, 5, 6));
    }

    [Fact]
    public void Verified_move_of_absent_or_ambiguous_icon_is_Refused()
    {
        using var r = new Rig(verified: true);
        r.Shell.MoveIcon(IconNameHash.Compute("nope"), 1, 1, MovePurpose.Apply).Failure.ShouldBe(ShellFailure.Refused);
        r.Source.View = Make(("dup", 1, 1), ("DUP", 2, 2));
        r.Shell.MoveIcon(IconNameHash.Compute("dup"), 1, 1, MovePurpose.Restore).Failure.ShouldBe(ShellFailure.Refused);
        r.Source.Moves.ShouldBe(0);
    }

    [Fact]
    public void Default_verifier_is_PrankVerification_and_reaches_the_fake_source()
    {
        // Owner decision 2026-12-11: IconsVerified is true, so the default verifier lets a move reach the source.
        // Only a fake source is used here; the explicit-false verifier refusal is covered by the Rig tests above.
        PrankVerification.IconsVerified.ShouldBeTrue();
        var factoryCalls = 0;
        var src = new FakeSource();
        using var worker = new ShellWorker("DesktopPet.Shell", 2, null, null, false);
        using var shell = new DesktopShell(
            sourceFactory: () => { factoryCalls++; return src; },
            worker: worker,
            iconsVerified: null,
            hiddenReader: () => false);
        shell.MoveIcon(IconNameHash.Compute("Beta"), 5, 6, MovePurpose.Apply).Ok.ShouldBeTrue();
        src.LastMove.ShouldBe((1, 5, 6));
        factoryCalls.ShouldBeGreaterThan(0);
    }

    [Fact]
    public void Explicit_false_verifier_refuses_before_any_work()
    {
        var factoryCalls = 0;
        using var worker = new ShellWorker("DesktopPet.Shell", 2, null, null, false);
        using var shell = new DesktopShell(
            sourceFactory: () => { factoryCalls++; return new FakeSource(); },
            worker: worker,
            iconsVerified: () => false);
        shell.MoveIcon(IconNameHash.Compute("a"), 1, 1, MovePurpose.Apply).Failure.ShouldBe(ShellFailure.Refused);
        worker.JobsEnqueued.ShouldBe(0);
        factoryCalls.ShouldBe(0);
    }

    [Fact]
    public void Default_source_factory_refuses_without_calling_com_when_layouts_unconfirmed()
    {
        var comCalls = 0;
        var factory = DefaultSourceFactory.Create(() => false, () => { comCalls++; return new FakeSource(); });
        Should.Throw<NotSupportedException>(() => factory());
        comCalls.ShouldBe(0);

        using var worker = new ShellWorker("DesktopPet.Shell", 2, null, null, false);
        using var shell = new DesktopShell(sourceFactory: factory, worker: worker, iconsVerified: null);
        shell.ReadSnapshot().Failure.ShouldBe(ShellFailure.Unsupported);
        comCalls.ShouldBe(0);
    }

    [Fact]
    public void Default_source_factory_calls_com_only_when_a_read_happens_and_layouts_are_confirmed()
    {
        var comCalls = 0;
        var factory = DefaultSourceFactory.Create(() => true, () => { comCalls++; return new FakeSource(); });
        comCalls.ShouldBe(0);
        using var worker = new ShellWorker("DesktopPet.Shell", 2, null, null, false);
        using var shell = new DesktopShell(sourceFactory: factory, worker: worker, iconsVerified: null);
        comCalls.ShouldBe(0);
        shell.ReadSnapshot().Ok.ShouldBeTrue();
        comCalls.ShouldBe(1);
    }

    [Fact]
    public void Layouts_are_confirmed_on_this_build()
        => ShellIds.LayoutsConfirmed.ShouldBeTrue();

    [Fact]
    public void Hidden_icons_read_never_throws()
        => Should.NotThrow(() => DesktopIconsHidden.Read());

    // ---- null shell and factory ---------------------------------------------------------------------------------

    [Fact]
    public void NullDesktopShell_reads_NotReady_and_writes_Refused()
    {
        var n = new NullDesktopShell();
        n.ReadSnapshot().Failure.ShouldBe(ShellFailure.NotReady);
        n.ReadPosition(IconNameHash.Compute("a")).Failure.ShouldBe(ShellFailure.NotReady);
        n.MoveIcon(IconNameHash.Compute("a"), 1, 1, MovePurpose.Apply).Failure.ShouldBe(ShellFailure.Refused);
        n.MoveIcon(IconNameHash.Compute("a"), 1, 1, MovePurpose.Restore).Failure.ShouldBe(ShellFailure.Refused);
        Should.NotThrow(() => n.Invalidate());
    }

    [Theory]
    [InlineData("none")]
    [InlineData("NONE")]
    [InlineData(" None ")]
    public void Factory_returns_null_shell_for_none(string value)
        => DesktopShellFactory.Create(() => value).ShouldBeOfType<NullDesktopShell>();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("real")]
    public void Factory_returns_the_real_shell_otherwise(string? value)
    {
        var reader = DesktopShellFactory.Create(() => value);
        reader.ShouldBeOfType<DesktopShell>();
        (reader as IDisposable)?.Dispose(); // construction did no COM work and started no thread
    }

    [Fact]
    public void WriterOf_returns_same_instance_for_known_shells_and_null_shell_otherwise()
    {
        var n = new NullDesktopShell();
        DesktopShellFactory.WriterOf(n).ShouldBeSameAs(n);
        var real = DesktopShellFactory.Create(() => null);
        DesktopShellFactory.WriterOf(real).ShouldBeSameAs(real);
        (real as IDisposable)?.Dispose();
        DesktopShellFactory.WriterOf(new OtherReader()).ShouldBeOfType<NullDesktopShell>();
    }

    private sealed class OtherReader : IDesktopShellReader
    {
        public ShellReadResult ReadSnapshot() => new(ShellFailure.NotReady, null);
        public ShellPositionResult ReadPosition(string nameHash) => new(ShellFailure.NotReady, null);
        public void Invalidate() { }
    }
}
