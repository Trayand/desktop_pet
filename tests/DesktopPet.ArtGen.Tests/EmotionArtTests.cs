using ArtGen.Core;
using Shouldly;
using Xunit;

namespace DesktopPet.ArtGen.Tests;

/// <summary>09-09 Task 1 (D-00b): eight visibly distinct, deterministic emotion idle sets.</summary>
public class EmotionArtTests
{
    private static readonly string[] Emotions = ["happy", "sad", "sleepy", "excited", "grumpy", "scared", "curious", "lonely"];

    private static string[][] BaseIdle() => [GridArt.Idle0, GridArt.Idle1, GridArt.Idle0, GridArt.Blink];

    public static TheoryData<string> EmotionData() => new(Emotions);

    [Theory]
    [MemberData(nameof(EmotionData))]
    public void Each_emotion_has_four_frames(string e) => EmotionArt.IdleFrames(e).Count.ShouldBe(4);

    [Fact]
    public void Unknown_emotion_throws_ArgumentException()
    {
        Should.Throw<ArgumentException>(() => EmotionArt.IdleFrames("neutral"));
        Should.Throw<ArgumentException>(() => EmotionArt.IdleFrames("Happy"));
        Should.Throw<ArgumentException>(() => EmotionArt.IdleFrames(""));
    }

    [Fact]
    public void Emotion_list_matches_the_eight_lowercase_names()
    {
        EmotionArt.Emotions.ShouldBe(Emotions);
    }

    [Theory]
    [MemberData(nameof(EmotionData))]
    public void Frames_are_32_rows_of_32_palette_or_dot_characters(string e)
    {
        foreach (var f in EmotionArt.IdleFrames(e))
        {
            f.Length.ShouldBe(32);
            foreach (var row in f)
            {
                row.Length.ShouldBe(32);
                foreach (var c in row) (c == '.' || GridArt.Palette.ContainsKey(c)).ShouldBeTrue($"{e}: '{c}'");
            }
        }
    }

    [Theory]
    [MemberData(nameof(EmotionData))]
    public void Every_frame_differs_from_the_base_idle_frame_by_at_least_6_cells(string e)
    {
        var frames = EmotionArt.IdleFrames(e);
        var bases = BaseIdle();
        for (var i = 0; i < 4; i++) Diff(frames[i], bases[i]).ShouldBeGreaterThanOrEqualTo(6, $"{e} frame {i}");
    }

    [Fact]
    public void All_28_emotion_pairs_produce_different_frame_sets()
    {
        var keys = Emotions.ToDictionary(e => e, e => string.Join("|", EmotionArt.IdleFrames(e).Select(f => string.Join("/", f))));
        var pairs = 0;
        for (var a = 0; a < Emotions.Length; a++)
            for (var b = a + 1; b < Emotions.Length; b++)
            {
                keys[Emotions[a]].ShouldNotBe(keys[Emotions[b]], $"{Emotions[a]} vs {Emotions[b]}");
                pairs++;
            }
        pairs.ShouldBe(28);
    }

    [Theory]
    [MemberData(nameof(EmotionData))]
    public void Frames_keep_the_4_column_margins_empty(string e)
    {
        foreach (var f in EmotionArt.IdleFrames(e))
            foreach (var row in f)
            {
                row[..4].ShouldBe("....", e);
                row[28..].ShouldBe("....", e);
            }
    }

    [Theory]
    [MemberData(nameof(EmotionData))]
    public void Calling_twice_gives_identical_grids(string e)
    {
        var a = EmotionArt.IdleFrames(e);
        var b = EmotionArt.IdleFrames(e);
        for (var i = 0; i < 4; i++) a[i].ShouldBe(b[i]);
    }

    [Fact]
    public void Research_mapping_sad_droops_ears_and_scared_has_flat_ears_and_wide_eyes()
    {
        var sad = EmotionArt.IdleFrames("sad")[0];
        sad[1].ShouldBe(new string('.', 32)); // ear tips moved down a row
        sad[2].ShouldBe(GridArt.Idle0[1]);
        var scared = EmotionArt.IdleFrames("scared")[0];
        scared[1].ShouldBe(new string('.', 32));
        scared[2].ShouldBe(new string('.', 32));
        scared[11].Substring(8, 4).ShouldBe("KKKW"); // Held-style wide eye
    }

    [Fact]
    public void Excited_and_sleepy_bob_on_alternate_frames_via_Lift()
    {
        foreach (var e in new[] { "excited", "sleepy" })
        {
            var f = EmotionArt.IdleFrames(e);
            f[0][31].ShouldNotBe(new string('.', 32), e); // grounded
            f[1][31].ShouldBe(new string('.', 32), e);    // lifted
        }
    }

    [Fact]
    public void Scared_shivers_and_curious_tilts_on_alternate_frames()
    {
        var s = EmotionArt.IdleFrames("scared");
        s[0][25].ShouldNotBe(s[1][25]); // body rows slide one column
        var c = EmotionArt.IdleFrames("curious");
        c[0][2].ShouldNotBe(c[1][2]);   // ear rows slide one column
    }

    private static int Diff(string[] a, string[] b)
    {
        var n = 0;
        for (var y = 0; y < 32; y++) for (var x = 0; x < 32; x++) if (a[y][x] != b[y][x]) n++;
        return n;
    }
}
