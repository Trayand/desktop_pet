using Xunit;
using DesktopPet.Core.Logging;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class LocalLogTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dp-log-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void Write_creates_dir_and_appends_entry()
    {
        var log = new LocalLog(Path.Combine(_dir, "nested"));
        log.Write("WARN", "first\nsecond line", new InvalidOperationException("boom"));
        log.Write("INFO", "another");

        var text = File.ReadAllText(Path.Combine(_dir, "nested", LocalLog.FileName));
        text.ShouldContain("WARN first");
        text.ShouldContain("second line");
        text.ShouldContain("InvalidOperationException");
        text.ShouldContain("INFO another");
        text.ShouldContain(DateTime.UtcNow.ToString("yyyy-MM-dd"));
    }

    [Fact]
    public void Rotates_when_over_one_megabyte()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, LocalLog.FileName);
        File.WriteAllText(path, new string('x', (int)LocalLog.MaxBytes + 10));
        File.WriteAllText(path + ".1", "old");

        new LocalLog(_dir).Write("INFO", "fresh");

        File.ReadAllText(path).ShouldContain("fresh");
        File.ReadAllText(path).Length.ShouldBeLessThan(1000);
        new FileInfo(path + ".1").Length.ShouldBeGreaterThan(LocalLog.MaxBytes);
    }

    [Fact]
    public void Write_to_a_file_used_as_directory_does_not_throw()
    {
        Directory.CreateDirectory(_dir);
        var filePath = Path.Combine(_dir, "iamafile");
        File.WriteAllText(filePath, "x");

        Should.NotThrow(() => new LocalLog(filePath).Write("ERROR", "msg", new Exception("e")));
    }

    private const string FakeProfile = @"C:\Users\Pat";

    [Fact]
    public void Write_redacts_profile_path_case_insensitively()
    {
        var log = new LocalLog(_dir, FakeProfile);
        log.Write("INFO", @"loaded C:\Users\Pat\skins\x");
        log.Write("INFO", @"loaded c:\users\pat\skins\y");

        var text = File.ReadAllText(Path.Combine(_dir, LocalLog.FileName));
        text.ShouldContain(@"%USERPROFILE%\skins\x");
        text.ShouldContain(@"%USERPROFILE%\skins\y");
        text.ToLowerInvariant().ShouldNotContain(@"c:\users\pat");
    }

    [Fact]
    public void Write_cannot_forge_a_second_log_line()
    {
        var log = new LocalLog(_dir, FakeProfile);
        log.Write("INFO", "ok\n2026-11-06T00:00:00.0000000Z ERROR forged");

        var lines = File.ReadAllLines(Path.Combine(_dir, LocalLog.FileName));
        lines.Count(l => System.Text.RegularExpressions.Regex.IsMatch(l, @"^\d{4}-\d{2}-\d{2}T")).ShouldBe(1);
    }

    [Fact]
    public void Write_sanitises_exception_message_and_redacts_stack()
    {
        var log = new LocalLog(_dir, FakeProfile);
        Exception ex;
        try { Throw("bad\r\nC:\\Users\\Pat\\secret"); ex = null!; }
        catch (Exception e) { ex = e; }

        log.Write("ERROR", "failed", ex);

        var path = Path.Combine(_dir, LocalLog.FileName);
        var raw = File.ReadAllText(path);
        raw.ShouldNotContain(@"C:\Users\Pat");
        var lines = File.ReadAllLines(path);
        lines[1].ShouldBe(@"System.InvalidOperationException: bad\r\n%USERPROFILE%\secret");
        lines.Any(l => l.TrimStart().StartsWith("at ")).ShouldBeTrue();
    }

    private static void Throw(string m) => throw new InvalidOperationException(m);

    [Fact]
    public void Write_to_invalid_path_does_not_throw()
    {
        Should.NotThrow(() => new LocalLog("bad\0path").Write("ERROR", "msg"));
    }
}
