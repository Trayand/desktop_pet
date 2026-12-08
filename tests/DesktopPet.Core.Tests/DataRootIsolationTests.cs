using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Tests;

public class DataRootIsolationTests
{
    private static string Norm(string p) => Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    [Fact]
    public void DataRoot_is_never_the_real_appdata_folder()
    {
        var real = Norm(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopPet"));
        string.Equals(Norm(AppPaths.DataRoot), real, StringComparison.OrdinalIgnoreCase).ShouldBeFalse();

        var original = TestEnvironment.OriginalDataDir;
        var originalIsCustom = !string.IsNullOrWhiteSpace(original)
            && !string.Equals(Norm(original), real, StringComparison.OrdinalIgnoreCase);
        if (originalIsCustom) Norm(AppPaths.DataRoot).ShouldBe(Norm(original!), StringCompareShould.IgnoreCase);
        else AppPaths.DataRoot.ShouldContain("DesktopPetTests-");
    }
}
