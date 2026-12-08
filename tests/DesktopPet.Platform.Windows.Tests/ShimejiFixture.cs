using System.Text;
using SkiaSharp;

namespace DesktopPet.Platform.Windows.Tests;

/// <summary>
/// Synthetic Shimeji-format folders (D-15): the art is invented coloured rectangles and the XML is written here with
/// English tag names. Nothing is copied from any real pack.
/// </summary>
internal static class ShimejiFixture
{
    public static readonly string[] Images = { "shime1.png", "shime2.png", "shime3.png" };

    public static string Pose(string image, string anchor = "64,128", int duration = 6) =>
        $"<Pose Image=\"/{image}\" ImageAnchor=\"{anchor}\" Duration=\"{duration}\" />";

    public static string Action(string name, params string[] poses) =>
        $"<Action Name=\"{name}\" Type=\"Stay\"><Animation>{string.Concat(poses)}</Animation></Action>";

    public static string Xml(params string[] actions) =>
        "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Mascot><ActionList>" + string.Concat(actions) + "</ActionList></Mascot>";

    /// <summary>Stand, Walk and Dragged: the three actions the app requires.</summary>
    public static string StandardXml(string anchor = "64,128") => Xml(
        Action("Stand", Pose(Images[0], anchor)),
        Action("Walk", Pose(Images[0], anchor), Pose(Images[1], anchor)),
        Action("Dragged", Pose(Images[2], anchor)));

    public static string XmlWithoutWalk() => Xml(
        Action("Stand", Pose(Images[0])),
        Action("Dragged", Pose(Images[2])));

    public static void WriteText(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text, new UTF8Encoding(false));
    }

    /// <summary>A body standing on the bottom row with a half-transparent fringe on its left and right.</summary>
    public static void WriteArt(string path, int side, int variant)
    {
        PackFixtures.WritePng(path, side, side, (x, y) =>
        {
            if (y < side / 3 || x < side / 4 || x >= side * 3 / 4) return new SKColor(0, 0, 0, 0);
            if (x < side / 4 + 2) return new SKColor(40, 90, 160, 90);
            if (x >= side * 3 / 4 - 2) return new SKColor(40, 90, 160, 200);
            return new SKColor((byte)(60 + variant * 60), (byte)(x * 255 / side), (byte)(y * 255 / side), 255);
        });
    }

    public static void WriteImages(string dir, int side = 128)
    {
        for (var i = 0; i < Images.Length; i++)
            WriteArt(Path.Combine(dir, Images[i]), side, i);
    }

    /// <summary>The usual layout: conf/actions.xml beside img/&lt;set&gt;/*.png. Returns the source folder.</summary>
    public static string WriteStandard(string parent, string folder = "download", string set = "Test Pet", int side = 128)
    {
        var source = Path.Combine(parent, folder);
        WriteText(Path.Combine(source, "conf", "actions.xml"), StandardXml($"{side / 2},{side}"));
        WriteImages(Path.Combine(source, "img", set), side);
        return source;
    }
}
