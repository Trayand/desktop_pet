using DesktopPet.Core;
using DesktopPet.Core.Prank;
using DesktopPet.Core.Shell;
using DesktopPet.Platform.Windows.Prank;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>
/// Guard and probe facts. Every fact uses a counting seam, a fake candidate source or a fake token reader, so no
/// real cursor, window or desktop read happens here.
/// </summary>
public class PrankAdapterGuardTests
{
    private static readonly PxRect R = new(0, 0, 100, 100);

    private static WindowCandidate Cand(long hwnd, int pid, bool elevated = false)
        => new(hwnd, pid, R, "Cls", R, true, false, false, false, false, true, false, elevated, false);

    private static IReadOnlyList<WindowCandidate> One() => new[] { Cand(1, 100) };

    // ---- cursor guard ---------------------------------------------------------------------------------------------

    [Fact]
    public void Cursor_unverified_refuses_and_makes_no_native_call()
    {
        int calls = 0;
        var c = new CursorHost(cursorVerified: () => false, nativeSetPos: (_, _) => { calls++; return true; });
        c.TrySetPos(5, 5).ShouldBeFalse();
        calls.ShouldBe(0);
    }

    [Fact]
    public void Cursor_verified_seam_reaches_counting_delegate_once()
    {
        int calls = 0;
        var c = new CursorHost(cursorVerified: () => true, nativeSetPos: (_, _) => { calls++; return true; });
        c.TrySetPos(5, 5).ShouldBeTrue();
        calls.ShouldBe(1);
    }

    [Fact]
    public void Cursor_defaults_use_the_constant_and_reach_only_the_counting_seam()
    {
        // Owner decision 2026-12-11: CursorVerified is true. A counting seam stands in for SetCursorPos, so the
        // real cursor is never moved by this test. The explicit-false refusal stays covered by the unverified test.
        PrankVerification.CursorVerified.ShouldBeTrue();
        int calls = 0;
        new CursorHost(nativeSetPos: (_, _) => { calls++; return true; }).TrySetPos(1, 1).ShouldBeTrue();
        calls.ShouldBe(1);
        new CursorHost(cursorVerified: () => false, nativeSetPos: (_, _) => { calls++; return true; }).TrySetPos(1, 1).ShouldBeFalse();
        calls.ShouldBe(1);
    }

    // ---- window guard ---------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(MovePurpose.Apply)]
    [InlineData(MovePurpose.Restore)]
    public void Window_unverified_refuses_both_purposes_before_native_call(MovePurpose purpose)
    {
        int calls = 0;
        var w = new WindowMover(1, windowsVerified: () => false, nativeSetPos: (_, _, _) => { calls++; return true; }, candidateSource: One);
        var r = w.SetPosition(7, 1, 2, purpose);
        r.Failure.ShouldBe(WindowMoveFailure.Refused);
        r.Ok.ShouldBeFalse();
        calls.ShouldBe(0);
    }

    [Theory]
    [InlineData(MovePurpose.Apply)]
    [InlineData(MovePurpose.Restore)]
    public void Window_verified_seam_reaches_counting_delegate_for_both_purposes(MovePurpose purpose)
    {
        int calls = 0;
        var w = new WindowMover(1, windowsVerified: () => true, nativeSetPos: (_, _, _) => { calls++; return true; }, candidateSource: One);
        w.SetPosition(7, 1, 2, purpose);
        calls.ShouldBe(1);
    }

    [Fact]
    public void Window_verified_but_seam_fails_maps_to_Denied()
    {
        var w = new WindowMover(1, windowsVerified: () => true, nativeSetPos: (_, _, _) => false, candidateSource: One);
        w.SetPosition(7, 1, 2, MovePurpose.Apply).Failure.ShouldBe(WindowMoveFailure.Denied);
    }

    [Fact]
    public void Window_defaults_use_the_constant_and_reach_only_the_counting_seam()
    {
        // Owner decision 2026-12-11: WindowsVerified is true. Counting seams stand in for SetWindowPos and
        // SetCursorPos, so no real window or cursor is moved by this test.
        PrankVerification.WindowsVerified.ShouldBeTrue();
        int calls = 0;
        var w = new WindowMover(1, nativeSetPos: (_, _, _) => { calls++; return true; }, candidateSource: One);
        w.SetPosition(7, 1, 2, MovePurpose.Apply);
        w.SetPosition(7, 1, 2, MovePurpose.Restore);
        calls.ShouldBe(2);
        var refused = new WindowMover(1, windowsVerified: () => false, nativeSetPos: (_, _, _) => { calls++; return true; }, candidateSource: One);
        refused.SetPosition(7, 1, 2, MovePurpose.Apply).Failure.ShouldBe(WindowMoveFailure.Refused);
        refused.SetPosition(7, 1, 2, MovePurpose.Restore).Failure.ShouldBe(WindowMoveFailure.Refused);
        calls.ShouldBe(2);
    }

    // ---- candidates (fake source only) ---------------------------------------------------------------------------

    [Fact]
    public void Candidates_never_include_own_pid()
    {
        var src = new[] { Cand(1, 50), Cand(2, 60), Cand(3, 50) };
        var w = new WindowMover(50, candidateSource: () => src);
        w.EnumerateCandidates().Select(c => c.Pid).ShouldBe(new[] { 60 });
    }

    [Fact]
    public void Candidates_are_capped_at_256()
    {
        var src = Enumerable.Range(1, 400).Select(i => Cand(i, 1000 + i)).ToList();
        new WindowMover(1, candidateSource: () => src).EnumerateCandidates().Count.ShouldBe(256);
    }

    [Fact]
    public void Candidate_type_exposes_no_title_member()
    {
        typeof(WindowCandidate).GetProperties()
            .Select(p => p.Name)
            .ShouldNotContain(n => n.Contains("Title", StringComparison.OrdinalIgnoreCase) || n.Contains("Text", StringComparison.OrdinalIgnoreCase));
    }

    // ---- elevation probe (fake reader only) ----------------------------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Elevation_passes_through_reader_result(bool value)
        => ElevationProbe.IsElevated(1, _ => value).ShouldBe(value);

    [Fact]
    public void Elevation_failed_read_is_null()
        => ElevationProbe.IsElevated(1, _ => null).ShouldBeNull();

    // ---- foreground probe ----------------------------------------------------------------------------------------

    private static ForegroundProbe Fg((int, string)? fg, bool desktopOk = true, bool? elevated = false)
        => new(() => fg, () => desktopOk, _ => elevated);

    [Fact]
    public void Foreground_none_is_Unknown()
        => Fg(null).Probe().ShouldBe(ForegroundState.Unknown);

    [Fact]
    public void Foreground_elevated_true_or_null_is_Elevated()
    {
        Fg((5, "Notepad"), elevated: true).Probe().ShouldBe(ForegroundState.Elevated);
        Fg((5, "Notepad"), elevated: null).Probe().ShouldBe(ForegroundState.Elevated);
    }

    [Fact]
    public void Foreground_input_desktop_unopenable_is_PromptOnScreen()
        => Fg((5, "Notepad"), desktopOk: false).Probe().ShouldBe(ForegroundState.PromptOnScreen);

    [Fact]
    public void Foreground_credential_host_is_PromptOnScreen_over_Elevated()
        => Fg((5, "Credential Dialog Xaml Host"), elevated: true).Probe().ShouldBe(ForegroundState.PromptOnScreen);

    [Fact]
    public void Foreground_not_elevated_is_Safe()
        => Fg((5, "Notepad")).Probe().ShouldBe(ForegroundState.Safe);

    [Fact]
    public void Foreground_prompt_outranks_unknown()
        => Fg(null, desktopOk: false).Probe().ShouldBe(ForegroundState.PromptOnScreen);

    // ---- session probe -------------------------------------------------------------------------------------------

    [Fact]
    public void Session_remote_when_metric_nonzero_and_fail_closed_on_error()
    {
        SessionProbe.IsRemote(() => 1).ShouldBeTrue();
        SessionProbe.IsRemote(() => 0).ShouldBeFalse();
        SessionProbe.IsRemote(() => throw new EntryPointNotFoundException()).ShouldBeTrue();
    }
}
