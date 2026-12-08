using System.Text.RegularExpressions;
using DesktopPet.Core.Prank;
using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class PrankNoticeCopyTests
{
    private static PrankNotice N(PrankNoticeKind k, int r, int t) => new(k, new RestoreCounts(r, t));

    [Fact]
    public void Restored_all() =>
        PrankCopy.NoticeText(N(PrankNoticeKind.StartupRestored, 3, 3)).ShouldBe("Restored 3 icons.");

    [Fact]
    public void Restored_partial() =>
        PrankCopy.NoticeText(N(PrankNoticeKind.StartupRestored, 2, 3))
            .ShouldBe("Restored 2 of 3. I left some alone because you moved them.");

    [Fact]
    public void Restored_none() =>
        PrankCopy.NoticeText(N(PrankNoticeKind.StartupRestored, 0, 0)).ShouldBe("No icon moves to undo.");

    [Fact]
    public void Pending_never_uses_moved_them_wording()
    {
        var t = PrankCopy.NoticeText(N(PrankNoticeKind.StartupRestorePending, 1, 3));
        t.ShouldBe(PrankCopy.RestorePending);
        t.ShouldNotContain("moved them");
    }

    [Fact]
    public void Rejected_text() =>
        PrankCopy.NoticeText(N(PrankNoticeKind.JournalRejected, 0, 0)).ShouldBe(PrankCopy.JournalRejected);

    [Fact]
    public void Constants_are_exact_and_digit_free()
    {
        PrankCopy.RestorePending.ShouldBe("Some icons are not back yet. I will keep trying.");
        PrankCopy.JournalRejected.ShouldBe("I could not read my icon undo file, so I left it alone.");
        Regex.IsMatch(PrankCopy.RestorePending + PrankCopy.JournalRejected, @"\d").ShouldBeFalse();
    }
}
