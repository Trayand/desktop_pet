using DesktopPet.Core.Multi;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class PetsPanelModelTests
{
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void Section_is_visible_only_when_more_than_one_pet_is_allowed(int max, bool visible) =>
        PetsPanelModel.SectionVisible(max).ShouldBe(visible);

    [Fact]
    public void Add_is_allowed_below_the_cap_with_a_hint_at_the_cap()
    {
        PetsPanelModel.CanAdd(2, 3).ShouldBeTrue();
        PetsPanelModel.AddHint(2, 3).ShouldBe("");
        PetsPanelModel.CanAdd(3, 3).ShouldBeFalse();
        PetsPanelModel.AddHint(3, 3).ShouldBe("Up to 3 pets");
    }

    [Fact]
    public void Pet_zero_cannot_be_removed_and_says_why()
    {
        PetsPanelModel.RemoveEnabled(0).ShouldBeFalse();
        PetsPanelModel.RemoveHint(0).ShouldBe("The first pet stays");
        PetsPanelModel.RemoveEnabled(1).ShouldBeTrue();
        PetsPanelModel.RemoveHint(1).ShouldBe("");
    }

    [Fact]
    public void Confirmation_flows_press_cancel_confirm_and_switching_rows_cancels_the_first()
    {
        var c = new RemoveConfirmation();
        c.StateOf(1).ShouldBe(PetRowState.Idle);
        c.Press(1);
        c.StateOf(1).ShouldBe(PetRowState.Confirm);
        c.Cancel();
        c.StateOf(1).ShouldBe(PetRowState.Idle);
        c.Confirm(1).ShouldBeNull();

        c.Press(1);
        c.Press(2);
        c.StateOf(1).ShouldBe(PetRowState.Idle);
        c.StateOf(2).ShouldBe(PetRowState.Confirm);
        c.Confirm(1).ShouldBeNull();
        c.Confirm(2).ShouldBe(2);
        c.StateOf(2).ShouldBe(PetRowState.Idle);

        c.Press(0);
        c.StateOf(0).ShouldBe(PetRowState.Idle);
    }

    [Fact]
    public void First_pet_rename_needs_a_second_pet()
    {
        PetsPanelModel.RenameEnabled(0, 1).ShouldBeFalse();
        PetsPanelModel.RenameHint(0, 1).ShouldBe("Add a second pet to rename the first");
        PetsPanelModel.RenameEnabled(0, 2).ShouldBeTrue();
        PetsPanelModel.RenameHint(0, 2).ShouldBe("");
        PetsPanelModel.RenameEnabled(1, 2).ShouldBeTrue();
    }

    [Fact]
    public void Names_are_sanitised_and_empty_gives_the_default()
    {
        PetsPanelModel.NormalizeName("", 1).ShouldBe("Pet 2");
        PetsPanelModel.NormalizeName(null, 0).ShouldBe("Pet 1");
        PetsPanelModel.NormalizeName("  Bo\tb\n ", 1).ShouldBe("Bob");
        PetsPanelModel.NormalizeName(new string('x', 40), 1).Length.ShouldBe(24);
    }

    [Fact]
    public void Extras_cannot_pick_the_built_in_pet_unless_it_is_their_current_skin()
    {
        PetsPanelModel.SkinOptionEnabled(0, null, "fox").ShouldBeTrue();
        PetsPanelModel.SkinOptionEnabled(1, null, "fox").ShouldBeFalse();
        PetsPanelModel.SkinOptionEnabled(1, null, "").ShouldBeTrue();
        PetsPanelModel.SkinOptionEnabled(1, "cat", "fox").ShouldBeTrue();
        PetsPanelModel.ShowExtraSkinHint(1).ShouldBeTrue();
        PetsPanelModel.ShowExtraSkinHint(0).ShouldBeFalse();
    }
}
