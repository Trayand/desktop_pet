using System.Text;
using System.Text.Json;
using DesktopPet.Core.Packs.Shimeji;
using Shouldly;
using Xunit;

namespace DesktopPet.Core.Tests;

/// <summary>Tolerant, data-only reading of synthetic Shimeji-format XML (D-07, D-08, D-10).</summary>
public class ShimejiReaderTests
{
    private const string Plain = """
        <Mascot>
          <ActionList>
            <Action Name="Stand" Type="Stay">
              <Animation>
                <Pose Image="/shime1.png" ImageAnchor="64,128" Velocity="0,0" Duration="250" />
                <Pose Image="/shime2.png" />
              </Animation>
            </Action>
          </ActionList>
        </Mascot>
        """;

    private static ShimejiActions Actions(string xml)
    {
        var read = ShimejiReader.ReadActions(Encoding.UTF8.GetBytes(xml));
        read.Error.ShouldBeNull();
        return read.Value.ShouldNotBeNull();
    }

    private static ShimejiBehaviors Behaviors(string xml)
    {
        var read = ShimejiReader.ReadBehaviors(Encoding.UTF8.GetBytes(xml));
        read.Error.ShouldBeNull();
        return read.Value.ShouldNotBeNull();
    }

    private static string Json<T>(T value) => JsonSerializer.Serialize(value);

    [Fact]
    public void Reads_actions_animations_and_poses()
    {
        var model = Actions(Plain);
        var action = model.Actions.ShouldHaveSingleItem();
        action.Name.ShouldBe("Stand");
        action.Type.ShouldBe("Stay");
        action.HasCondition.ShouldBeFalse();
        action.HasJavaClass.ShouldBeFalse();
        var animation = action.Animations.ShouldHaveSingleItem();
        animation.HasCondition.ShouldBeFalse();
        animation.Poses.ShouldBe(new[]
        {
            new ShimejiPose("/shime1.png", 64, 128, 250),
            new ShimejiPose("/shime2.png", null, null, null),
        });
        model.ExpressionCount.ShouldBe(0);
        model.DuplicateNames.ShouldBe(0);
    }

    [Fact]
    public void Namespace_tag_case_and_unknown_content_do_not_change_the_model()
    {
        var namespaced = Plain.Replace("<Mascot>", "<Mascot xmlns=\"urn:synthetic:one\">");
        var prefixed = """
            <m:Mascot xmlns:m="urn:synthetic:two">
              <m:ActionList><m:Action m:Name="Stand" m:Type="Stay"><m:Animation>
                <m:Pose Image="/shime1.png" ImageAnchor="64,128" Duration="250" /><m:Pose Image="/shime2.png" />
              </m:Animation></m:Action></m:ActionList>
            </m:Mascot>
            """;
        var upper = """
            <MASCOT><ACTIONLIST><ACTION NAME="Stand" TYPE="Stay"><ANIMATION>
              <POSE IMAGE="/shime1.png" IMAGEANCHOR="64,128" DURATION="250" /><POSE IMAGE="/shime2.png" />
            </ANIMATION></ACTION></ACTIONLIST></MASCOT>
            """;
        var lower = upper.ToLowerInvariant().Replace("\"stand\"", "\"Stand\"").Replace("\"stay\"", "\"Stay\"");
        var unknown = """
            <?xml version="1.0"?><!-- note --><Mascot Extra="1"><Information><Thing/></Information>
              <ActionList><Action Name="Stand" Type="Stay" Loop="true" BorderType="Floor"><Note/><Animation Mood="x">
                <Pose Image="/shime1.png" ImageAnchor="64,128" Duration="250" Sound="a"><Child/></Pose><Pose Image="/shime2.png" />
              </Animation></Action></ActionList></Mascot>
            """;
        var expected = Json(Actions(Plain));
        foreach (var variant in new[] { namespaced, prefixed, upper, lower, unknown })
            Json(Actions(variant)).ShouldBe(expected);
    }

    [Fact]
    public void Namespace_declaration_prefixes_are_not_read_as_attributes()
        => Actions("<Mascot><Action xmlns:Name=\"urn:x\" Name=\"Walk\"/></Mascot>").Actions.ShouldHaveSingleItem().Name.ShouldBe("Walk");

    [Theory]
    [InlineData("64,128", 64, 128)]
    [InlineData(" 0 , 7 ", 0, 7)]
    [InlineData("-1,128", null, null)]
    [InlineData("64,-1", null, null)]
    [InlineData("64", null, null)]
    [InlineData("64,128,1", null, null)]
    [InlineData("a,b", null, null)]
    [InlineData("6.5,8", null, null)]
    [InlineData("99999999999,1", null, null)]
    [InlineData("", null, null)]
    public void Anchor_parsing(string text, int? x, int? y)
    {
        var pose = Actions($"<M><Action Name=\"A\"><Animation><Pose ImageAnchor=\"{text}\"/></Animation></Action></M>")
            .Actions[0].Animations[0].Poses[0];
        pose.AnchorX.ShouldBe(x);
        pose.AnchorY.ShouldBe(y);
        pose.Image.ShouldBeNull();
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("10000", 10000)]
    [InlineData("10001", 10000)]
    [InlineData("99999999999999999999999", 10000)]
    [InlineData("0", null)]
    [InlineData("-5", null)]
    [InlineData("2.5", null)]
    [InlineData("soon", null)]
    [InlineData("", null)]
    public void Duration_parsing(string text, int? expected)
        => Actions($"<M><Action Name=\"A\"><Animation><Pose Duration=\"{text}\"/></Animation></Action></M>")
            .Actions[0].Animations[0].Poses[0].DurationTicks.ShouldBe(expected);

    [Fact]
    public void Only_named_actions_and_their_direct_children_are_read()
    {
        var model = Actions("""
            <M>
              <Action Name="Outer" Type="Sequence">
                <ActionReference Name="Referenced"/>
                <Action><Animation><Pose Image="unnamed.png"/></Animation></Action>
                <Action Name="Inner"><Animation><Pose Image="inner.png"/></Animation></Action>
                <Wrapper><Animation><Pose Image="nested.png"/></Animation></Wrapper>
              </Action>
            </M>
            """);
        model.Actions.Select(a => a.Name).ShouldBe(new[] { "Outer", "Inner" });
        model.Actions[0].Animations.ShouldBeEmpty();
        model.Actions[1].Animations[0].Poses[0].Image.ShouldBe("inner.png");
    }

    [Fact]
    public void Conditions_and_java_classes_become_booleans()
    {
        var model = Actions("""
            <M><Action Name="A" Type="Embedded" Class="com.example.SecretClass" Condition="true">
              <Animation Condition="false"><Pose Image="a.png"/></Animation><Animation/>
            </Action></M>
            """);
        var action = model.Actions[0];
        action.HasCondition.ShouldBeTrue();
        action.HasJavaClass.ShouldBeTrue();
        action.Animations.Select(a => a.HasCondition).ShouldBe(new[] { true, false });
        Json(model).ShouldNotContain("SecretClass");
        model.ExpressionCount.ShouldBe(0);
    }

    [Fact]
    public void Expressions_are_counted_and_their_text_is_not_kept()
    {
        var model = Actions("""
            <M>
              <Action Name="A" Condition="#{secretone}">
                <Animation Condition="${secrettwo}">
                  <Pose Image="${secretthree}.png" ImageAnchor="${secretfour},1" Duration="#{secretfive}"/>
                </Animation>
              </Action>
              <Action Name="${secretsix}" Type="#{secretseven}"/>
              <Action Name="#{secreteight}"/>
              <ActionReference Duration="${secretnine}"/>
            </M>
            """);
        model.ExpressionCount.ShouldBe(9);
        model.Actions.Count.ShouldBe(3);
        model.DuplicateNames.ShouldBe(0);
        model.Actions[0].HasCondition.ShouldBeTrue();
        model.Actions[0].Animations[0].Poses[0].ShouldBe(new ShimejiPose(null, null, null, null));
        model.Actions[1].Type.ShouldBe("");
        var json = Json(model);
        json.ShouldNotContain("secret");
        json.ShouldNotContain("${");
        json.ShouldNotContain("#{");
    }

    [Fact]
    public void Duplicate_action_names_keep_the_first_and_are_counted()
    {
        var model = Actions("<M><Action Name=\"Walk\" Type=\"Move\"/><Action Name=\"walk\" Type=\"Stay\"/><Action Name=\"WALK\"/></M>");
        model.Actions.ShouldHaveSingleItem().Type.ShouldBe("Move");
        model.DuplicateNames.ShouldBe(2);
    }

    [Fact]
    public void Non_ascii_tag_names_are_reported_as_unsupported()
    {
        // invented non-ASCII element names; not a real tag vocabulary
        var read = ShimejiReader.ReadActions(Encoding.UTF8.GetBytes("<Mascot><Äktiön Name=\"x\"><Pöse/></Äktiön></Mascot>"));
        read.Value.ShouldBeNull();
        read.Error.ShouldBe("unsupported tag names (only English Shimeji tag names are supported)");
        ShimejiReader.ReadBehaviors(Encoding.UTF8.GetBytes("<Mascot><Béhàv/></Mascot>")).Error
            .ShouldBe("unsupported tag names (only English Shimeji tag names are supported)");
    }

    [Fact]
    public void Xml_without_actions_or_behaviors_is_refused()
    {
        var bytes = Encoding.UTF8.GetBytes("<Mascot><ActionList><ActionReference Name=\"x\"/><Action/></ActionList></Mascot>");
        ShimejiReader.ReadActions(bytes).Error.ShouldBe("no Action elements found");
        ShimejiReader.ReadBehaviors(bytes).Error.ShouldBe("no Behavior elements found");
    }

    [Fact]
    public void Behaviors_are_read_with_condition_and_next_counts()
    {
        var model = Behaviors("""
            <Mascot xmlns="urn:synthetic">
              <BehaviorList>
                <Behavior Name="Free" Frequency="200">
                  <NextBehaviorList Add="false">
                    <BehaviorReference Name="Other" Frequency="1"/>
                    <Condition Condition="#{secretone}"><BehaviorReference Name="Third"/></Condition>
                  </NextBehaviorList>
                </Behavior>
                <Condition Condition="#{secrettwo}">
                  <Behavior Name="Wrapped" Frequency="-3"/>
                </Condition>
                <Condition><Behavior Name="BareWrapper" Frequency="x"/></Condition>
                <Group Condition="true"><Inner><Behavior Name="Grouped"/></Inner></Group>
                <Behavior Name="Own" Condition="false" Frequency="0"/>
              </BehaviorList>
            </Mascot>
            """);
        model.Behaviors.ShouldBe(new[]
        {
            new ShimejiBehavior("Free", 200, false, 2),
            new ShimejiBehavior("Wrapped", null, true, 0),
            new ShimejiBehavior("BareWrapper", null, true, 0),
            new ShimejiBehavior("Grouped", null, true, 0),
            new ShimejiBehavior("Own", 0, true, 0),
        });
        model.ExpressionCount.ShouldBe(2);
        Json(model).ShouldNotContain("secret");
    }
}
