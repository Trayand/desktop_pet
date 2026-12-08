using DesktopPet.Core;
using Xunit;

namespace DesktopPet.Core.Tests;

public class PetVisibilityTests
{
    [Fact]
    public void New_instance_is_visible_and_sleep_blocks_window()
    {
        var v = new PetVisibility();
        Assert.False(v.IsHidden);
        Assert.Equal(HideReason.None, v.Reasons);
        Assert.True(v.CanShowWindow(false));
        Assert.False(v.CanShowWindow(true));
    }

    [Fact]
    public void Panic_is_idempotent_latch()
    {
        var v = new PetVisibility();
        Assert.Equal(VisibilityTransition.Hide, v.Set(HideReason.Panic, true));
        Assert.True(v.IsPanicLatched);
        Assert.Equal(VisibilityTransition.None, v.Set(HideReason.Panic, true));
    }

    [Fact]
    public void Fullscreen_then_panic_then_fullscreen_exit_stays_hidden()
    {
        var v = new PetVisibility();
        v.Set(HideReason.Fullscreen, true);
        Assert.Equal(VisibilityTransition.None, v.Set(HideReason.Panic, true));
        Assert.Equal(VisibilityTransition.None, v.Set(HideReason.Fullscreen, false));
        Assert.True(v.IsHidden);
    }

    [Fact]
    public void Panic_then_fullscreen_cycle_then_clear_shows()
    {
        var v = new PetVisibility();
        v.Set(HideReason.Panic, true);
        Assert.Equal(VisibilityTransition.None, v.Set(HideReason.Fullscreen, true));
        Assert.Equal(VisibilityTransition.None, v.Set(HideReason.Fullscreen, false));
        Assert.True(v.IsHidden);
        Assert.Equal(VisibilityTransition.Show, v.ClearConcealment());
        Assert.False(v.IsHidden);
    }

    [Fact]
    public void ClearConcealment_with_fullscreen_still_hidden_returns_None()
    {
        var v = new PetVisibility();
        v.Set(HideReason.Panic, true);
        v.Set(HideReason.Fullscreen, true);
        Assert.Equal(VisibilityTransition.None, v.ClearConcealment());
        Assert.Equal(HideReason.Fullscreen, v.Reasons);
        Assert.False(v.IsPanicLatched);
    }

    [Fact]
    public void ClearConcealment_when_nothing_set_is_None()
    {
        Assert.Equal(VisibilityTransition.None, new PetVisibility().ClearConcealment());
    }

    [Fact]
    public void UserHide_and_Panic_clear_with_one_Show()
    {
        var v = new PetVisibility();
        Assert.Equal(VisibilityTransition.Hide, v.Set(HideReason.UserHide, true));
        Assert.Equal(VisibilityTransition.None, v.Set(HideReason.Panic, true));
        Assert.Equal(VisibilityTransition.Show, v.ClearConcealment());
        Assert.Equal(HideReason.None, v.Reasons);
    }

    [Theory]
    [InlineData(HideReason.None)]
    [InlineData(HideReason.Panic | HideReason.UserHide)]
    public void Set_rejects_non_single_reason(HideReason bad)
    {
        Assert.Throws<ArgumentException>(() => new PetVisibility().Set(bad, true));
    }

    [Fact]
    public void IsConcealed_only_for_panic_or_userhide()
    {
        var v = new PetVisibility();
        v.Set(HideReason.Fullscreen, true);
        Assert.False(v.IsConcealed);
        v.Set(HideReason.UserHide, true);
        Assert.True(v.IsConcealed);
    }

    [Fact]
    public void Truth_table_all_combinations()
    {
        for (int mask = 0; mask < 8; mask++)
        {
            var v = new PetVisibility();
            foreach (var r in new[] { HideReason.Panic, HideReason.UserHide, HideReason.Fullscreen })
                if ((mask & (int)r) != 0) v.Set(r, true);
            Assert.Equal((HideReason)mask, v.Reasons);
            Assert.Equal(mask != 0, v.IsHidden);
            Assert.Equal(mask == 0, v.CanShowWindow(false));
            Assert.False(v.CanShowWindow(true));
        }
    }
}
