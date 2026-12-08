using System.Reflection;
using DesktopPet.Core.Playful;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

public sealed class ReactionSuppressionTests
{
    [Fact]
    public void Nothing_set_does_not_suppress() => ReactionSuppression.SuppressBubble(false, false, false).ShouldBeFalse();

    [Fact]
    public void Quiet_time_alone_suppresses() => ReactionSuppression.SuppressBubble(true, false, false).ShouldBeTrue();

    [Fact]
    public void Busy_alone_suppresses() => ReactionSuppression.SuppressBubble(false, true, false).ShouldBeTrue();

    [Fact]
    public void Presentation_alone_suppresses() => ReactionSuppression.SuppressBubble(false, false, true).ShouldBeTrue();

    [Fact]
    public void All_set_suppresses() => ReactionSuppression.SuppressBubble(true, true, true).ShouldBeTrue();

    [Fact]
    public void Only_bubbles_are_decided_no_member_touches_emotes()
    {
        var methods = typeof(ReactionSuppression).GetMethods(
            BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
        methods.Select(m => m.Name).ShouldBe(new[] { "SuppressBubble" });
        foreach (var m in methods)
        {
            m.ReturnType.ShouldBe(typeof(bool));
            m.GetParameters().ShouldAllBe(p => p.ParameterType == typeof(bool));
        }
    }
}
