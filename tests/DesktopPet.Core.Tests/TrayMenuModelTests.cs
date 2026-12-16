using DesktopPet.Core.Settings;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class TrayMenuModelTests
{
    private static string[] Labels(TrayMenuState s) => TrayMenuModel.Build(s).Select(i => i.IsSeparator ? "-" : i.Label).ToArray();

    [Fact]
    public void Default_state_order()
    {
        // 0.3.0: the toys group sits between Feed and Settings; every earlier item keeps its label and relative order.
        Labels(default).ShouldBe(new[]
        {
            "&Pause", "&Hide pet", "&Feed the pet", "-",
            "Throw a &ball", "&Laser pointer", "Give a &treat", "Put toys &away", "-",
            "Play sou&nds", "&Settings...", "Restore my &icons", "-", "&Quit",
        });
    }

    [Fact]
    public void Toy_items_have_stable_ids_and_dispatch_commands()
    {
        var items = TrayMenuModel.Build(default);
        items.Single(i => i.Label == "Throw a &ball").Command.ShouldBe(TrayCommand.ThrowBall);
        items.Single(i => i.Label == "&Laser pointer").Command.ShouldBe(TrayCommand.LaserPointer);
        items.Single(i => i.Label == "Give a &treat").Command.ShouldBe(TrayCommand.GiveTreat);
        items.Single(i => i.Label == "Put toys &away").Command.ShouldBe(TrayCommand.PutToysAway);
        ((int)TrayCommand.ThrowBall).ShouldBe(8);
        ((int)TrayCommand.PutToysAway).ShouldBe(11);
    }

    [Fact]
    public void Laser_item_is_checked_while_on()
    {
        var on = TrayMenuModel.Build(new TrayMenuState(false, false, false, false, false, LaserOn: true));
        on.Single(i => i.Command == TrayCommand.LaserPointer).Checked.ShouldBeTrue();
        TrayMenuModel.Build(default).Single(i => i.Command == TrayCommand.LaserPointer).Checked.ShouldBeFalse();
    }

    [Fact]
    public void Treat_item_is_greyed_and_relabelled_when_full()
    {
        var full = TrayMenuModel.Build(new TrayMenuState(false, false, false, false, false, TreatsFull: true))
            .Single(i => i.Command == TrayCommand.GiveTreat);
        full.Enabled.ShouldBeFalse();
        full.Label.ShouldBe("Give a &treat (full for now)");
        TrayMenuModel.Mnemonic(full.Label).ShouldBe('T');
        var open = TrayMenuModel.Build(default).Single(i => i.Command == TrayCommand.GiveTreat);
        open.Enabled.ShouldBeTrue();
        open.Label.ShouldBe("Give a &treat");
    }

    [Fact]
    public void Mnemonics_stay_unique_with_the_toy_states()
    {
        for (var m = 0; m < 64; m++)
        {
            var st = new TrayMenuState((m & 1) != 0, (m & 2) != 0, (m & 4) != 0, (m & 8) != 0, true, (m & 16) != 0, (m & 32) != 0);
            var letters = TrayMenuModel.Build(st).Where(x => !x.IsSeparator).Select(i => TrayMenuModel.Mnemonic(i.Label)!.Value).ToList();
            letters.Distinct().Count().ShouldBe(letters.Count);
        }
    }

    [Fact]
    public void Paused_shows_resume()
    {
        var items = TrayMenuModel.Build(new TrayMenuState(true, false, false, false, false));
        items[0].Label.ShouldBe("&Resume");
        TrayMenuModel.Mnemonic(items[0].Label).ShouldBe('R');
    }

    [Fact]
    public void Concealed_shows_show_pet()
    {
        var items = TrayMenuModel.Build(new TrayMenuState(false, true, false, false, false));
        items[1].Label.ShouldBe("Sho&w pet");
        TrayMenuModel.Mnemonic(items[1].Label).ShouldBe('W');
    }

    [Theory]
    [InlineData(true, true, true, false)]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(false, false, true, false)]
    [InlineData(true, true, false, true)]
    [InlineData(false, false, false, true)]
    public void Feed_enabled_only_when_bowl_empty(bool paused, bool concealed, bool bowl, bool expected)
    {
        var feed = TrayMenuModel.Build(new TrayMenuState(paused, concealed, bowl, false, false))
            .Single(i => i.Command == TrayCommand.Feed);
        feed.Enabled.ShouldBe(expected);
    }

    [Fact]
    public void Restore_icons_always_enabled_and_others_enabled()
    {
        for (var m = 0; m < 16; m++)
        {
            var st = new TrayMenuState((m & 1) != 0, (m & 2) != 0, (m & 4) != 0, (m & 8) != 0, true);
            var items = TrayMenuModel.Build(st);
            items.Single(i => i.Command == TrayCommand.RestoreIcons).Enabled.ShouldBeTrue();
            foreach (var i in items.Where(x => !x.IsSeparator && x.Command != TrayCommand.Feed))
                i.Enabled.ShouldBeTrue();
        }
    }

    [Fact]
    public void Debug_inserted_before_quit_with_checked()
    {
        var items = TrayMenuModel.Build(new TrayMenuState(false, false, false, true, true));
        items[^2].Command.ShouldBe(TrayCommand.DebugOverlay);
        items[^2].Label.ShouldBe("&Debug overlay");
        items[^2].Checked.ShouldBeTrue();
        items[^1].Command.ShouldBe(TrayCommand.Quit);
        TrayMenuModel.Build(default).Any(i => i.Command == TrayCommand.DebugOverlay).ShouldBeFalse();
    }

    [Fact]
    public void Mnemonics_unique_in_all_16_states()
    {
        for (var m = 0; m < 16; m++)
        {
            var st = new TrayMenuState((m & 1) != 0, (m & 2) != 0, (m & 4) != 0, (m & 8) != 0, true);
            var letters = new List<char>();
            foreach (var i in TrayMenuModel.Build(st).Where(x => !x.IsSeparator))
            {
                i.Label.Count(c => c == '&').ShouldBe(1);
                var mn = TrayMenuModel.Mnemonic(i.Label);
                mn.ShouldNotBeNull();
                char.IsLetter(mn!.Value).ShouldBeTrue();
                letters.Add(mn.Value);
            }
            letters.Distinct().Count().ShouldBe(letters.Count);
        }
    }

    [Fact]
    public void Ids_labels_and_separators()
    {
        var items = TrayMenuModel.Build(new TrayMenuState(false, false, false, false, true));
        foreach (var i in items)
        {
            if (i.IsSeparator) i.Command.ShouldBeNull();
            else
            {
                i.Command.ShouldNotBeNull();
                i.Label.ShouldNotBeNullOrEmpty();
            }
        }
        ((int)TrayCommand.Quit).ShouldBe(7);
        ((int)TrayCommand.PauseResume).ShouldBe(1);
    }

    [Fact]
    public void Mnemonic_parsing()
    {
        TrayMenuModel.Mnemonic("&Settings...").ShouldBe('S');
        TrayMenuModel.Mnemonic("No mnemonic").ShouldBeNull();
    }

    [Fact]
    public void Play_sounds_is_checked_when_on_and_restart_to_update_shows_only_when_ready()
    {
        var off = TrayMenuModel.Build(default);
        off.Single(i => i.Command == TrayCommand.ToggleSound).Checked.ShouldBeFalse();
        off.ShouldNotContain(i => i.Command == TrayCommand.RestartToUpdate);
        var on = TrayMenuModel.Build(new TrayMenuState(false, false, false, false, false, SoundOn: true, UpdateReady: true));
        on.Single(i => i.Command == TrayCommand.ToggleSound).Checked.ShouldBeTrue();
        on.ShouldContain(i => i.Command == TrayCommand.RestartToUpdate);
    }
}
