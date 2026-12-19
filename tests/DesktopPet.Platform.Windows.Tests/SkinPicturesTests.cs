using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>ADR 0021: the pet pickers' small pictures.</summary>
public class SkinPicturesTests
{
    public static TheoryData<string> Folders() => new(["builtin-pack-v3", .. BuiltInSkins.All.Select(b => b.Folder)]);

    [Theory]
    [MemberData(nameof(Folders))]
    public void Every_shipped_pet_has_a_picture_of_one_idle_frame_read_once(string folder)
    {
        var dir = Path.Combine(PackFixtures.RepoRoot(), "assets", folder);
        var picture = SkinPictures.First(dir).ShouldNotBeNull();
        (picture.Width, picture.Height).ShouldBe((64, 64));
        (picture.OpaqueBounds.Right - picture.OpaqueBounds.Left).ShouldBeGreaterThan(20);
        ReferenceEquals(SkinPictures.First(dir), picture).ShouldBeTrue();
    }

    [Fact]
    public void A_missing_pack_has_no_picture() =>
        SkinPictures.First(Path.Combine(Path.GetTempPath(), "no-such-pack-" + Guid.NewGuid().ToString("N"))).ShouldBeNull();
}
