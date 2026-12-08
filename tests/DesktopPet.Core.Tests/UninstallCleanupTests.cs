using System.Text.RegularExpressions;
using DesktopPet.Core.Persistence;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class UninstallCleanupTests
{
    private static string NewRoot()
    {
        var d = Path.Combine(Path.GetTempPath(), "dp-unin-" + Guid.NewGuid().ToString("N"), "AnyName");
        Directory.CreateDirectory(d);
        return d;
    }

    private static void Cleanup(string root)
    {
        try { Directory.Delete(Path.GetDirectoryName(root)!, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    private static void Touch(string root, string rel, string text = "x")
    {
        var p = Path.Combine(root, rel);
        Directory.CreateDirectory(Path.GetDirectoryName(p)!);
        File.WriteAllText(p, text);
    }

    private static void SeedApp(string root)
    {
        Touch(root, "settings.json");
        Touch(root, "state.json");
        Touch(root, "state.json.bad");
        Touch(root, @"logs\desktoppet.log");
        Touch(root, @"logs\desktoppet.log.1");
        Touch(root, "prank-journal.json");
    }

    [Fact]
    public void Removes_everything_and_root_when_no_skins()
    {
        var root = NewRoot();
        try
        {
            SeedApp(root);
            var r = UninstallCleanup.Run(root);
            Assert.Null(r.Refused);
            Assert.True(r.RootRemoved);
            Assert.False(r.SkinsKept);
            Assert.Equal(6, r.FilesDeleted);
            Assert.False(Directory.Exists(root));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void Keeps_skins_with_content_and_root()
    {
        var root = NewRoot();
        try
        {
            SeedApp(root);
            Touch(root, @"skins\mypack\pet.json");
            var r = UninstallCleanup.Run(root);
            Assert.True(r.SkinsKept);
            Assert.False(r.RootRemoved);
            Assert.True(File.Exists(Path.Combine(root, @"skins\mypack\pet.json")));
            Assert.False(File.Exists(Path.Combine(root, "settings.json")));
            Assert.False(Directory.Exists(Path.Combine(root, "logs")));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void Empty_skins_removed_then_root_removed()
    {
        var root = NewRoot();
        try
        {
            SeedApp(root);
            Directory.CreateDirectory(Path.Combine(root, "skins"));
            var r = UninstallCleanup.Run(root);
            Assert.False(r.SkinsKept);
            Assert.True(r.RootRemoved);
            Assert.False(Directory.Exists(root));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void Unknown_user_files_are_kept_and_root_kept()
    {
        var root = NewRoot();
        try
        {
            SeedApp(root);
            Touch(root, "notes.txt");
            Touch(root, "notes.tmp.txt");
            Touch(root, "keep.docx");
            var r = UninstallCleanup.Run(root);
            Assert.False(r.RootRemoved);
            Assert.True(File.Exists(Path.Combine(root, "notes.txt")));
            Assert.True(File.Exists(Path.Combine(root, "notes.tmp.txt")));
            Assert.True(File.Exists(Path.Combine(root, "keep.docx")));
            Assert.False(File.Exists(Path.Combine(root, "settings.json")));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void Journal_and_tmp_only_root_is_removed()
    {
        var root = NewRoot();
        try
        {
            Touch(root, "prank-journal.json");
            Touch(root, "prank-journal.json.tmp");
            Touch(root, "state.json.tmp");
            var r = UninstallCleanup.Run(root);
            Assert.True(r.RootRemoved);
            Assert.Equal(3, r.FilesDeleted);
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void Second_run_is_harmless()
    {
        var root = NewRoot();
        try
        {
            SeedApp(root);
            Touch(root, @"skins\p\pet.json");
            UninstallCleanup.Run(root);
            var r = UninstallCleanup.Run(root);
            Assert.Equal(0, r.FilesDeleted);
            Assert.Null(r.Refused);
            Assert.True(r.SkinsKept);
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void Missing_root_is_harmless()
    {
        var root = NewRoot();
        Cleanup(root);
        var r = UninstallCleanup.Run(root);
        Assert.Equal(0, r.FilesDeleted);
        Assert.False(r.RootRemoved);
    }

    [Fact]
    public void Symlinked_logs_is_unlinked_not_followed()
    {
        var root = NewRoot();
        var target = Path.Combine(Path.GetDirectoryName(root)!, "target");
        try
        {
            Directory.CreateDirectory(target);
            File.WriteAllText(Path.Combine(target, "precious.log"), "keep");
            try { Directory.CreateSymbolicLink(Path.Combine(root, "logs"), target); }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException)
            {
                // Process lacks the symlink privilege; nothing to assert on this machine.
                return;
            }
            UninstallCleanup.Run(root);
            Assert.True(File.Exists(Path.Combine(target, "precious.log")));
            Assert.False(Directory.Exists(Path.Combine(root, "logs")));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void Locked_file_is_skipped_others_deleted()
    {
        var root = NewRoot();
        try
        {
            SeedApp(root);
            using var fs = new FileStream(Path.Combine(root, "state.json"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            var r = UninstallCleanup.Run(root);
            Assert.Null(r.Refused);
            Assert.False(r.RootRemoved);
            Assert.False(File.Exists(Path.Combine(root, "settings.json")));
            Assert.True(File.Exists(Path.Combine(root, "state.json")));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void IsSafeRoot_rules()
    {
        const string profile = @"C:\Users\u";
        Assert.False(UninstallCleanup.IsSafeRoot("", profile));
        Assert.False(UninstallCleanup.IsSafeRoot(@"C:\", profile));
        Assert.False(UninstallCleanup.IsSafeRoot(profile, profile));
        Assert.False(UninstallCleanup.IsSafeRoot(profile + @"\", profile));
        Assert.False(UninstallCleanup.IsSafeRoot(@"C:\Users", profile));
        Assert.False(UninstallCleanup.IsSafeRoot(@"relative\DesktopPet", profile));
        Assert.True(UninstallCleanup.IsSafeRoot(profile + @"\AppData\Roaming\DesktopPet", profile));
        Assert.True(UninstallCleanup.IsSafeRoot(Path.Combine(Path.GetTempPath(), "whatever"), profile));
    }

    [Fact]
    public void Run_refuses_drive_root()
    {
        var r = UninstallCleanup.Run(@"C:\");
        Assert.NotNull(r.Refused);
        Assert.Equal(0, r.FilesDeleted);
    }

    [Fact]
    public void Journal_literal_matches_PrankJournalStore()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "DesktopPet.slnx")) && !File.Exists(Path.Combine(dir, "DesktopPet.sln")))
            dir = Path.GetDirectoryName(dir);
        Assert.NotNull(dir);
        var src = File.ReadAllText(Path.Combine(dir!, "src", "DesktopPet.Platform.Windows", "Prank", "PrankJournalStore.cs"));
        Assert.Matches(new Regex(@"const\s+string\s+FileName\s*=\s*""prank-journal\.json""\s*;"), src);
        var own = File.ReadAllText(Path.Combine(dir!, "src", "DesktopPet.Core", "Persistence", "UninstallCleanup.cs"));
        Assert.Contains("\"prank-journal.json\"", own);
    }

    [Fact]
    public void Source_has_no_registry_log_or_process()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "DesktopPet.slnx")) && !File.Exists(Path.Combine(dir, "DesktopPet.sln")))
            dir = Path.GetDirectoryName(dir);
        var own = File.ReadAllText(Path.Combine(dir!, "src", "DesktopPet.Core", "Persistence", "UninstallCleanup.cs"));
        Assert.DoesNotContain("Registry", own);
        Assert.DoesNotContain("LocalLog", own);
        Assert.DoesNotContain("Process", own);
    }
}
