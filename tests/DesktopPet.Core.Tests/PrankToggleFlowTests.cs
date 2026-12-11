using DesktopPet.Core.Persistence;
using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class PrankToggleFlowTests
{
    private static readonly Func<PrankKind, bool> Yes = _ => true;
    private static readonly Func<PrankKind, bool> No = _ => false;
    private static AppSettingsFile D => AppSettingsFile.Defaults;

    [Fact]
    public void Real_constants_enable_the_toggle_but_first_enable_still_needs_consent()
    {
        // Owner decision 2026-12-11: the verified constants are true, so the toggle is usable; turning a kind on
        // the first time still asks for consent and changes nothing until "Turn on".
        foreach (var k in Enum.GetValues<PrankKind>())
        {
            PrankToggleFlow.IsToggleEnabled(k).ShouldBeTrue();
            var s = PrankToggleFlow.Begin(D, k, true);
            s.NeedsConsent.ShouldBeTrue();
            s.Settings.ShouldBe(D);
        }
    }

    [Fact]
    public void Unverified_refuses_even_when_implemented()
    {
        var s = PrankToggleFlow.Begin(D, PrankKind.Cursor, true, No, Yes);
        s.NeedsConsent.ShouldBeFalse();
        s.Settings.ShouldBe(D);
    }

    [Fact]
    public void Verified_not_acknowledged_needs_consent_and_changes_nothing()
    {
        var s = PrankToggleFlow.Begin(D, PrankKind.Icons, true, Yes, Yes);
        s.NeedsConsent.ShouldBeTrue();
        s.Settings.ShouldBe(D);
    }

    [Fact]
    public void Verified_and_acknowledged_turns_on_without_consent()
    {
        var acked = D with { Pranks = new PrankSettings(IconsAck: true) };
        var s = PrankToggleFlow.Begin(acked, PrankKind.Icons, true, Yes, Yes);
        s.NeedsConsent.ShouldBeFalse();
        s.Settings.Pranks!.Icons.ShouldBeTrue();
        s.Settings.Pranks.IconsAck.ShouldBeTrue();
    }

    [Fact]
    public void Turning_off_is_always_allowed_and_keeps_ack()
    {
        var on = D with { Pranks = new PrankSettings(true, false, false, true, false, false) };
        var s = PrankToggleFlow.Begin(on, PrankKind.Icons, false);
        s.NeedsConsent.ShouldBeFalse();
        s.Settings.Pranks.ShouldBe(new PrankSettings(false, false, false, true, false, false));
    }

    [Fact]
    public void Consent_turn_on_sets_ack_and_flag_only_for_that_kind()
    {
        var r = PrankToggleFlow.CompleteConsent(D, PrankKind.Windows, true, Yes, Yes);
        r.Pranks.ShouldBe(new PrankSettings(false, false, true, false, false, true));
    }

    [Fact]
    public void Consent_not_now_changes_nothing() =>
        PrankToggleFlow.CompleteConsent(D, PrankKind.Windows, false, Yes, Yes).ShouldBe(D);

    [Fact]
    public void Consent_cannot_acknowledge_an_unverified_kind() =>
        PrankToggleFlow.CompleteConsent(D, PrankKind.Windows, true, No, Yes).ShouldBe(D);

    [Fact]
    public void Consent_with_real_constants_sets_ack_and_flag_only_for_that_kind()
    {
        // Owner decision 2026-12-11: with the shipped (true) constants, only an explicit "Turn on" stores the ack.
        var r = PrankToggleFlow.CompleteConsent(D, PrankKind.Windows, true);
        r.Pranks.ShouldBe(new PrankSettings(false, false, true, false, false, true));
    }

    [Fact]
    public void Acknowledged_but_unverified_flag_is_normalised_off_after_consent_result()
    {
        var r = PrankToggleFlow.CompleteConsent(D, PrankKind.Icons, true, Yes, Yes);
        SettingsMigration.Normalize(r, No, Yes).Pranks!.Icons.ShouldBeFalse();
        SettingsMigration.Normalize(r, Yes, Yes).Pranks!.Icons.ShouldBeTrue();
        SettingsMigration.Normalize(r).Pranks!.Icons.ShouldBeTrue(); // real constants are true (owner decision 2026-12-11)
        SettingsMigration.Normalize(r with { Pranks = r.Pranks! with { IconsAck = false } }).Pranks!.Icons.ShouldBeFalse();
    }
}
