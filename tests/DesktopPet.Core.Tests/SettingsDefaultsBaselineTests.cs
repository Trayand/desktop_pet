using System.Runtime.CompilerServices;
using System.Text.Json;
using DesktopPet.Core.Persistence;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>
/// Phase 10 D-28: additive-only check of AppSettingsFile.Defaults against golden/settings-defaults.json, captured once from
/// the UNMODIFIED Phase 9 code (set DESKTOPPET_SETTINGS_GOLDEN_DUMP to a scratch path to write the fresh JSON there; the
/// test never writes the golden). Plan 10-04 adds assertions for the four new Phase 10 booleans in this same file; the
/// golden itself stays as the Phase 9 subset. A removed or changed Phase 9 property fails.
/// </summary>
public class SettingsDefaultsBaselineTests
{
    private static string GoldenPath([CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "golden", "settings-defaults.json");

    private static string FreshJson() => JsonSerializer.Serialize(
        AppSettingsFile.Defaults, DesktopPetJsonContext.Default.AppSettingsFile);

    private static void AssertSubset(JsonElement golden, JsonElement fresh, string path)
    {
        if (golden.ValueKind == JsonValueKind.Object)
        {
            fresh.ValueKind.ShouldBe(JsonValueKind.Object, path);
            foreach (var p in golden.EnumerateObject())
            {
                fresh.TryGetProperty(p.Name, out var f).ShouldBeTrue($"missing property {path}/{p.Name}");
                AssertSubset(p.Value, f, path + "/" + p.Name);
            }
        }
        else
        {
            fresh.GetRawText().ShouldBe(golden.GetRawText(), path);
        }
    }

    [Fact]
    public void Defaults_are_an_additive_superset_of_the_committed_golden()
    {
        var fresh = FreshJson();
        var dump = Environment.GetEnvironmentVariable("DESKTOPPET_SETTINGS_GOLDEN_DUMP");
        if (!string.IsNullOrEmpty(dump))
        {
            using var d = JsonDocument.Parse(fresh);
            File.WriteAllText(dump, JsonSerializer.Serialize(d.RootElement, new JsonSerializerOptions { WriteIndented = true }));
        }
        using var golden = JsonDocument.Parse(File.ReadAllText(GoldenPath()));
        using var now = JsonDocument.Parse(fresh);
        AssertSubset(golden.RootElement, now.RootElement, "");
    }

    [Fact]
    public void Fresh_defaults_carry_the_four_phase10_booleans()
    {
        using var now = JsonDocument.Parse(FreshJson());
        var root = now.RootElement;
        root.GetProperty("schemaVersion").GetInt32().ShouldBe(2);
        root.GetProperty("playfulDodge").GetBoolean().ShouldBeTrue();
        root.GetProperty("reactTimeOfDay").GetBoolean().ShouldBeTrue();
        root.GetProperty("reactBattery").GetBoolean().ShouldBeTrue();
        root.GetProperty("reactWindows").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public void Golden_pins_the_phase9_markers()
    {
        using var golden = JsonDocument.Parse(File.ReadAllText(GoldenPath()));
        var root = golden.RootElement;
        root.GetProperty("schemaVersion").GetInt32().ShouldBe(2);
        root.GetProperty("expressiveAnimations").GetBoolean().ShouldBeTrue();
        root.TryGetProperty("playful", out _).ShouldBeFalse();
        root.EnumerateObject().Any(p => p.Name.StartsWith("react", StringComparison.OrdinalIgnoreCase)).ShouldBeFalse();
    }
}
