using Xunit;
using DesktopPet.Core.Logging;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class LogRedactionTests
{
    private const string Profile = @"C:\Users\Pat";

    [Fact]
    public void Redacts_profile_path()
    {
        LogRedaction.RedactProfilePath(@"open C:\Users\Pat\x.png", Profile)
            .ShouldBe(@"open %USERPROFILE%\x.png");
    }

    [Fact]
    public void Redaction_is_case_insensitive()
    {
        LogRedaction.RedactProfilePath(@"open c:\users\PAT\x.png", Profile)
            .ShouldBe(@"open %USERPROFILE%\x.png");
    }

    [Fact]
    public void Null_or_empty_text_returns_empty()
    {
        LogRedaction.RedactProfilePath(null, Profile).ShouldBe("");
        LogRedaction.RedactProfilePath("", Profile).ShouldBe("");
    }

    [Fact]
    public void Null_or_empty_profile_returns_text_unchanged()
    {
        LogRedaction.RedactProfilePath(@"C:\Users\Pat\x", null).ShouldBe(@"C:\Users\Pat\x");
        LogRedaction.RedactProfilePath(@"C:\Users\Pat\x", "").ShouldBe(@"C:\Users\Pat\x");
    }

    [Fact]
    public void Trailing_backslash_profile_still_matches()
    {
        LogRedaction.RedactProfilePath(@"a C:\Users\Pat\b", @"C:\Users\Pat\")
            .ShouldBe(@"a %USERPROFILE%\b");
    }

    [Fact]
    public void Drive_root_profile_is_never_replaced()
    {
        LogRedaction.RedactProfilePath(@"C:\Windows\x", @"C:\").ShouldBe(@"C:\Windows\x");
    }

    [Fact]
    public void SanitizeInline_removes_cr_and_lf_but_keeps_content()
    {
        var s = LogRedaction.SanitizeInline("a\r\n2026-11-06T00:00:00Z ERROR forged");
        s.ShouldNotContain("\r");
        s.ShouldNotContain("\n");
        s.ShouldContain("a\\r\\n2026-11-06T00:00:00Z ERROR forged");
    }

    [Fact]
    public void SanitizeInline_handles_null()
    {
        LogRedaction.SanitizeInline(null).ShouldBe("");
    }

    [Fact]
    public void FormatException_sanitises_message_and_keeps_stack_lines()
    {
        Exception ex;
        try { Thrower(@"bad" + "\r\n" + @"C:\Users\Pat\file"); ex = null!; }
        catch (Exception e) { ex = e; }

        var text = LogRedaction.FormatException(ex, Profile);

        text.ShouldStartWith("System.InvalidOperationException: bad\\r\\n%USERPROFILE%\\file");
        text.ShouldContain(Environment.NewLine + "   at ");
        text.ShouldNotContain(@"C:\Users\Pat");
    }

    [Fact]
    public void FormatException_includes_inner_exceptions_each_sanitised()
    {
        var ex = new InvalidOperationException("outer", new ArgumentException("in\nner C:\\USERS\\pat\\q"));

        var text = LogRedaction.FormatException(ex, Profile);

        text.ShouldContain("---> System.ArgumentException: in\\nner %USERPROFILE%\\q");
        text.Split('\n').Length.ShouldBe(2); // outer header + inner header only (no stack for unthrown)
    }

    [Fact]
    public void FormatException_walks_aggregate_exceptions()
    {
        var ex = new AggregateException("agg", new Exception("one"), new Exception("two"));

        var text = LogRedaction.FormatException(ex, Profile);

        text.ShouldContain("---> System.Exception: one");
        text.ShouldContain("---> System.Exception: two");
    }

    [Fact]
    public void FormatException_caps_inner_depth()
    {
        Exception ex = new Exception("leaf");
        for (var i = 0; i < 30; i++) ex = new Exception("n" + i, ex);

        var text = LogRedaction.FormatException(ex, Profile);

        text.ShouldNotContain("leaf");
    }

    private static void Thrower(string message) => throw new InvalidOperationException(message);
}
