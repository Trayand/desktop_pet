using DesktopPet.Core.Prank;
using Xunit;

namespace DesktopPet.Core.Tests;

public class SpikeWriteGuardTests
{
    private const string Ok = SpikeWriteGuard.ConsentValue;

    [Fact] public void AllowsGoodInputs() => Assert.Equal(new SpikeGuardResult(true, SpikeGuardReason.Ok), SpikeWriteGuard.Check("bob_petspike", Ok, 5));
    [Fact] public void AllowsUpperCaseSuffix() => Assert.True(SpikeWriteGuard.Check("BOB_PETSPIKE", Ok, 5).Allowed);
    [Fact] public void AllowsExactlyMaxItems() => Assert.True(SpikeWriteGuard.Check("a_petspike", Ok, 50).Allowed);
    [Fact] public void AllowsZeroItems() => Assert.True(SpikeWriteGuard.Check("a_petspike", Ok, 0).Allowed);
    [Fact] public void Denies51Items() => Assert.Equal(SpikeGuardReason.TooManyItems, SpikeWriteGuard.Check("a_petspike", Ok, 51).Reason);
    [Fact] public void DeniesNegativeItems() => Assert.False(SpikeWriteGuard.Check("a_petspike", Ok, -1).Allowed);
    [Theory]
    [InlineData("alice")]
    [InlineData("Administrator")]
    [InlineData("DESKTOP-ABC\\alice")]
    [InlineData("petspike")]
    [InlineData(" bob_petspike ")]
    [InlineData("")]
    [InlineData(null)]
    public void DeniesOtherUsers(string? user)
    {
        var r = SpikeWriteGuard.Check(user, Ok, 5);
        Assert.False(r.Allowed);
        Assert.Equal(SpikeGuardReason.UserName, r.Reason);
    }
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("i-understand-this-moves-icons")]
    [InlineData("I-UNDERSTAND-THIS-MOVES-ICONS ")]
    [InlineData("yes")]
    public void DeniesBadConsent(string? consent)
    {
        var r = SpikeWriteGuard.Check("a_petspike", consent, 5);
        Assert.False(r.Allowed);
        Assert.Equal(SpikeGuardReason.Consent, r.Reason);
    }
    [Fact] public void UserNamePriorityOverConsent() => Assert.Equal(SpikeGuardReason.UserName, SpikeWriteGuard.Check("alice", null, 99).Reason);
    [Fact] public void ConsentPriorityOverItems() => Assert.Equal(SpikeGuardReason.Consent, SpikeWriteGuard.Check("a_petspike", null, 99).Reason);
}
