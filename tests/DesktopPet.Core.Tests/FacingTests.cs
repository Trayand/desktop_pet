using Xunit;
using DesktopPet.Core;
using DesktopPet.Core.Packs;
using Shouldly;

namespace DesktopPet.Core.Tests;

public class FacingTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    public void Mirror_depends_on_direction_and_pack_facing(bool movingLeft, bool facesLeft, bool expected) =>
        Facing.NeedsMirror(movingLeft, facesLeft).ShouldBe(expected);

    [Fact]
    public void Moving_left_follows_x_delta_and_keeps_previous_when_equal()
    {
        Facing.IsMovingLeft(new PxPoint(10, 0), new PxPoint(5, 0), false).ShouldBeTrue();
        Facing.IsMovingLeft(new PxPoint(5, 0), new PxPoint(10, 0), true).ShouldBeFalse();
        Facing.IsMovingLeft(new PxPoint(5, 0), new PxPoint(5, 9), true).ShouldBeTrue();
        Facing.IsMovingLeft(new PxPoint(5, 0), new PxPoint(5, 9), false).ShouldBeFalse();
    }
}
