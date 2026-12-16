using DesktopPet.Core.Persistence;
using Shouldly;
using System.Text.Json;
using Xunit;

namespace DesktopPet.Core.Tests;

public class Feedback031Tests
{
    [Theory]
    [InlineData("{\"schemaVersion\":2}", true)]
    [InlineData("{\"schemaVersion\":2,\"showHouse\":false,\"showBowl\":false}", false)]
    [InlineData("{\"schemaVersion\":2,\"showHouse\":\"no\",\"showBowl\":null}", true)]
    public void House_and_bowl_are_shown_unless_the_file_says_false(string json, bool shown)
    {
        var s = JsonSerializer.Deserialize(json, DesktopPetJsonContext.Default.AppSettingsFile)!;
        s.ShowHouse.ShouldBe(shown);
        s.ShowBowl.ShouldBe(shown);
    }
}
