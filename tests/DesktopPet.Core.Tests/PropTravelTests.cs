using DesktopPet.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public class PropTravelTests
{
    private static readonly PxRect One = new(0, 0, 1920, 1032);
    private static readonly PxRect Two = new(1920, 0, 3840, 1032);
    private static readonly PxRect Taller = new(1920, 0, 4480, 1392);
    private static PropTarget House(double cx, double feet = 1032) => new(cx, feet, null);

    private static (double Cx, double FeetY)? Entry(MovementMode mode, double petCx, PropTarget house, params PxRect[] areas) =>
        PropTravel.EntryPoint(TestLayouts.Wg(areas), mode, petCx, 1000, house, 40, 64);

    [Fact]
    public void Same_monitor_needs_no_help() =>
        Entry(MovementMode.FreeRoam, 300, House(900), One, Two).ShouldBeNull();

    [Fact]
    public void Whole_desktop_pet_on_monitor_two_enters_monitor_one_at_the_near_edge() =>
        Entry(MovementMode.FreeRoam, 2500, House(300, 500), One, Two).ShouldBe((1900, 500));

    [Fact]
    public void Whole_desktop_pet_on_monitor_one_enters_monitor_two_at_the_near_edge() =>
        Entry(MovementMode.FreeRoam, 300, House(3000), One, Two).ShouldBe((1940, 1032));

    [Fact]
    public void Taskbar_pet_walks_over_when_the_floors_line_up() =>
        Entry(MovementMode.Platform, 2500, House(300), One, Two).ShouldBeNull();

    [Fact]
    public void Taskbar_pet_enters_on_the_floor_when_the_floors_differ() =>
        Entry(MovementMode.Platform, 300, House(3000, 1392), One, Taller).ShouldBe((1940, 1392));
}
