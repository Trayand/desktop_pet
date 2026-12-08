using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class PrankCopyTests
{
    [Fact]
    public void Labels_are_exact()
    {
        PrankCopy.Label(PrankKind.Icons).ShouldBe("Move desktop icons (opt-in)");
        PrankCopy.Label(PrankKind.Cursor).ShouldBe("Grab the cursor briefly (opt-in)");
        PrankCopy.Label(PrankKind.Windows).ShouldBe("Nudge windows (opt-in)");
    }

    [Fact]
    public void Buttons_are_exact()
    {
        PrankCopy.TurnOn.ShouldBe("Turn on");
        PrankCopy.NotNow.ShouldBe("Not now");
    }

    [Fact]
    public void Restore_nothing() => PrankCopy.RestoreMessage(new RestoreCounts(0, 0)).ShouldBe("No icon moves to undo.");

    [Fact]
    public void Restore_all() => PrankCopy.RestoreMessage(new RestoreCounts(5, 5)).ShouldBe("Restored 5 icons.");

    [Fact]
    public void Restore_one_is_not_pluralised() => PrankCopy.RestoreMessage(new RestoreCounts(1, 1)).ShouldBe("Restored 1 icons.");

    [Fact]
    public void Restore_partial() =>
        PrankCopy.RestoreMessage(new RestoreCounts(3, 5)).ShouldBe("Restored 3 of 5. I left some alone because you moved them.");

    [Theory]
    [InlineData(PrankKind.Icons)]
    [InlineData(PrankKind.Cursor)]
    [InlineData(PrankKind.Windows)]
    public void Consent_has_three_bullets_with_combo(PrankKind kind)
    {
        var b = PrankCopy.ConsentBullets(kind, "Ctrl+Alt+P");
        b.Count.ShouldBe(3);
        b[1].ShouldContain("reversible");
        b[2].ShouldContain("Settings");
        b[2].ShouldContain("Ctrl+Alt+P");
        PrankCopy.ConsentTitle(kind).ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Consent_without_combo_points_to_settings()
    {
        PrankCopy.ConsentBullets(PrankKind.Icons, null)[2].ShouldContain("the panic hotkey set in Settings");
        PrankCopy.ConsentBullets(PrankKind.Icons, " ")[2].ShouldContain("the panic hotkey set in Settings");
    }
}
