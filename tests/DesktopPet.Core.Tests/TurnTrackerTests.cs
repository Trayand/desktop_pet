using System.Text.RegularExpressions;
using DesktopPet.Core.Expression;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class TurnTrackerTests
{
    private static TimeSpan S(double v) => TimeSpan.FromSeconds(v);

    [Fact]
    public void First_observation_never_turns()
        => new TurnTracker().Observe(true, true, S(0)).ShouldBeFalse();

    [Fact]
    public void Flip_while_moving_reports_once()
    {
        var t = new TurnTracker();
        t.Observe(false, true, S(0));
        t.Observe(true, true, S(1)).ShouldBeTrue();
        t.Observe(true, true, S(1.1)).ShouldBeFalse();
    }

    [Fact]
    public void Flip_while_not_moving_is_silent_but_remembered()
    {
        var t = new TurnTracker();
        t.Observe(false, true, S(0));
        t.Observe(true, false, S(1)).ShouldBeFalse();
        t.Observe(true, true, S(2)).ShouldBeFalse(); // facing already updated, no flip now
    }

    [Fact]
    public void Two_flips_within_half_second_report_only_first()
    {
        var t = new TurnTracker();
        t.Observe(false, true, S(0));
        t.Observe(true, true, S(1)).ShouldBeTrue();
        t.Observe(false, true, S(1.3)).ShouldBeFalse();
    }

    [Fact]
    public void Flip_after_0_6_seconds_reports()
    {
        var t = new TurnTracker();
        t.Observe(false, true, S(0));
        t.Observe(true, true, S(1)).ShouldBeTrue();
        t.Observe(false, true, S(1.6)).ShouldBeTrue();
        TurnTracker.MinGapSeconds.ShouldBe(0.5);
    }

    [Fact]
    public void Expression_folder_has_no_blend_or_pixel_tokens()
    {
        // D-14: no cross-fade API; alpha stays 0/255.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DesktopPet.sln"))) dir = dir.Parent;
        dir.ShouldNotBeNull();
        var files = Directory.GetFiles(Path.Combine(dir!.FullName, "src", "DesktopPet.Core", "Expression"), "*.cs");
        files.ShouldNotBeEmpty();
        foreach (var file in files)
        {
            var text = Regex.Replace(File.ReadAllText(file), @"//[^\r\n]*|/\*.*?\*/", "", RegexOptions.Singleline);
            // 09-12: the planned director types are named Blend*; they are frame holds, not pixel blending. Any other Blend token still fails.
            text = Regex.Replace(text, @"\bBlend(Director|View|Frame)\b", "");
            foreach (var token in new[] { "CrossFade", "Blend", "Alpha", "SKBitmap" })
                text.ShouldNotContain(token, customMessage: file);
        }
    }
}
