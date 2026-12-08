using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Phase 11 D-21, D-33: the controller union reader and the single-occurrence pins of first-match method guards.</summary>
public class PetSourcesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "petsources-" + Guid.NewGuid().ToString("N"));

    public PetSourcesTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { }
    }

    private void Write(string name, string text) => File.WriteAllText(Path.Combine(_dir, name), text);

    [Fact]
    public void Controller_unions_PetController_and_PetInstance_files_with_PetController_first()
    {
        Write("PetInstance.Input.cs", "// input-part");
        Write("PetController.cs", "// controller-part");
        Write("PetInstance.cs", "// instance-part");
        Write("Other.cs", "// other-part");

        var text = PetSources.Controller(_dir);

        text.ShouldContain("controller-part");
        text.ShouldContain("instance-part");
        text.ShouldContain("input-part");
        text.ShouldNotContain("other-part");
        text.IndexOf("controller-part", StringComparison.Ordinal).ShouldBeLessThan(text.IndexOf("input-part", StringComparison.Ordinal));
        text.IndexOf("input-part", StringComparison.Ordinal).ShouldBeLessThan(text.IndexOf("instance-part", StringComparison.Ordinal)); // ordinal: "PetInstance.Input.cs" before "PetInstance.cs"
        PetSources.ControllerLines(_dir).ShouldBe(new[] { "// controller-part", "// input-part", "// instance-part" });
    }

    [Fact]
    public void Controller_on_the_real_tree_contains_PetController_text()
    {
        PetSources.Controller().ShouldContain("class PetController");
        PetSources.ControllerLines().ShouldNotBeEmpty();
    }

    [Theory]
    [InlineData("PetController.cs", true)]
    [InlineData("PetController.Roster.cs", true)]
    [InlineData("PetInstance.cs", true)]
    [InlineData("PetInstance.Input.cs", true)]
    [InlineData("App.axaml.cs", false)]
    [InlineData("PetWindow.cs", false)]
    public void IsControllerFile_matches_the_union_names(string name, bool expected) =>
        PetSources.IsControllerFile(name).ShouldBe(expected);

    [Fact]
    public void FileHolding_returns_the_file_name_holding_a_token_or_null()
    {
        Write("PetController.cs", "alpha");
        Write("PetInstance.cs", "beta-token");

        PetSources.FileHolding(_dir, "beta-token").ShouldBe("PetInstance.cs");
        PetSources.FileHolding(_dir, "alpha").ShouldBe("PetController.cs");
        PetSources.FileHolding(_dir, "absent").ShouldBeNull();
    }

    // D-33: Phase14/15 MethodBody takes the FIRST occurrence of a signature; each must occur exactly once on the union.
    [Theory]
    [InlineData("private void PollInput(TimeSpan now)")]
    [InlineData("private void OnAwayExited(TimeSpan now)")]
    [InlineData("private void FeedFeel(")]
    [InlineData("private void RefreshSurfaces()")]
    [InlineData("private IReadOnlyList<PxRect> PrankOccluders()")]
    [InlineData("private void ScheduleNext()")]
    public void Pinned_method_signatures_occur_exactly_once_on_the_union(string signature)
    {
        var text = PetSources.Controller();
        var count = 0;
        for (var at = text.IndexOf(signature, StringComparison.Ordinal); at >= 0;
             at = text.IndexOf(signature, at + signature.Length, StringComparison.Ordinal))
            count++;
        count.ShouldBe(1, signature);
    }
}
