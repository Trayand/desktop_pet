using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace DesktopPet.Core.Packs.Shimeji;

/// <summary>
/// Reads Shimeji-format XML from bytes as bounded data (D-07, D-08, D-09, D-10). DTDs are prohibited, nothing external is
/// resolved, and size, depth and element caps apply before a tree is built. Expression text is detected and counted,
/// never evaluated and never kept. Never throws for bad input; no file access.
/// </summary>
public static class ShimejiReader
{
    private const string BadEncoding = "unsupported or unknown encoding";
    private const string BadTags = "unsupported tag names (only English Shimeji tag names are supported)";

    private static readonly Regex Declaration = new(
        "^<\\?xml\\s[^>]*?\\?>", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex DeclaredEncoding = new(
        "\\sencoding\\s*=\\s*[\"']([^\"']*)[\"']", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static ShimejiRead<ShimejiActions> ReadActions(byte[] bytes)
    {
        var (document, expressions, error) = Load(bytes);
        if (document is null) return new(null, error);

        var actions = new List<ShimejiAction>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var duplicates = 0;
        var placeholders = 0;
        foreach (var element in Named(document.Descendants(), "Action"))
        {
            var rawName = Attr(element, "Name");
            if (string.IsNullOrEmpty(rawName)) continue;
            var name = IsExpression(rawName) ? $"(expression {++placeholders})" : rawName;
            if (!seen.Add(name))
            {
                duplicates++;
                continue;
            }
            var animations = Named(element.Elements(), "Animation").Select(ReadAnimation).ToList();
            actions.Add(new ShimejiAction(
                name,
                Text(element, "Type") ?? "",
                Attr(element, "Condition") is not null,
                Attr(element, "Class") is not null,
                animations));
        }

        if (actions.Count == 0) return new(null, Missing(document, "Action"));
        return new(new ShimejiActions(actions, expressions, duplicates), null);
    }

    public static ShimejiRead<ShimejiBehaviors> ReadBehaviors(byte[] bytes)
    {
        var (document, expressions, error) = Load(bytes);
        if (document is null) return new(null, error);

        var behaviors = new List<ShimejiBehavior>();
        var placeholders = 0;
        foreach (var element in Named(document.Descendants(), "Behavior"))
        {
            var rawName = Attr(element, "Name");
            if (string.IsNullOrEmpty(rawName)) continue;
            var conditioned = element.AncestorsAndSelf()
                .Any(e => Attr(e, "Condition") is not null || (e != element && Is(e, "Condition")));
            var next = Named(element.Elements(), "NextBehaviorList")
                .Sum(list => Named(list.Descendants(), "BehaviorReference").Count());
            behaviors.Add(new ShimejiBehavior(
                IsExpression(rawName) ? $"(expression {++placeholders})" : rawName,
                Number(Text(element, "Frequency"), int.MaxValue),
                conditioned,
                next));
        }

        if (behaviors.Count == 0) return new(null, Missing(document, "Behavior"));
        return new(new ShimejiBehaviors(behaviors, expressions), null);
    }

    // ---- loading ------------------------------------------------------------------------------------------------

    private static XmlReaderSettings Settings() => new()
    {
        DtdProcessing = DtdProcessing.Prohibit,
        XmlResolver = null,
        MaxCharactersInDocument = 1_000_000,
        MaxCharactersFromEntities = 1024,
        IgnoreComments = true,
        IgnoreProcessingInstructions = true,
    };

    private static (XDocument? Document, int Expressions, string? Error) Load(byte[] bytes)
    {
        if (bytes.Length > ShimejiConstants.MaxXmlBytes)
            return (null, 0, $"XML file is {bytes.Length} bytes, exceeds the limit of {ShimejiConstants.MaxXmlBytes}");
        try
        {
            var text = Decode(bytes);
            if (text is null) return (null, 0, BadEncoding);

            // First pass: enforce the caps before any tree exists.
            var elements = 0;
            var expressions = 0;
            using (var reader = XmlReader.Create(new StringReader(text), Settings()))
            {
                while (reader.Read())
                {
                    if (reader.NodeType != XmlNodeType.Element) continue;
                    if (reader.Depth + 1 > ShimejiConstants.MaxXmlDepth)
                        return (null, 0, $"XML is nested deeper than the limit of {ShimejiConstants.MaxXmlDepth} levels");
                    if (++elements > ShimejiConstants.MaxXmlElements)
                        return (null, 0, $"XML has more than the limit of {ShimejiConstants.MaxXmlElements} elements");
                    while (reader.MoveToNextAttribute())
                        if (IsExpression(reader.Value)) expressions++;
                }
            }

            using var second = XmlReader.Create(new StringReader(text), Settings());
            return (XDocument.Load(second), expressions, null);
        }
        catch (DecoderFallbackException)
        {
            return (null, 0, BadEncoding);
        }
        catch (XmlException ex)
        {
            // The exception message can quote source text, so only the position is passed on.
            return (null, 0, $"XML is not well formed or contains a DOCTYPE, which is not allowed (line {ex.LineNumber})");
        }
    }

    /// <summary>Strict decode by BOM, otherwise UTF-8 when the declaration allows it. Null when unsupported.</summary>
    private static string? Decode(byte[] bytes)
    {
        var span = bytes.AsSpan();
        if (span.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }))
            return new UTF8Encoding(false, true).GetString(span[3..]);
        if (span.StartsWith(new byte[] { 0xFF, 0xFE }))
            return new UnicodeEncoding(false, false, true).GetString(span[2..]);
        if (span.StartsWith(new byte[] { 0xFE, 0xFF }))
            return new UnicodeEncoding(true, false, true).GetString(span[2..]);

        // No BOM: a zero byte means UTF-16 or UTF-32, which is only accepted with a BOM.
        if (span.IndexOf((byte)0) >= 0) return null;
        var head = Encoding.Latin1.GetString(span[..Math.Min(span.Length, 256)]);
        if (head.StartsWith("<?xml", StringComparison.Ordinal))
        {
            var declaration = Declaration.Match(head);
            if (!declaration.Success) return null;
            var encoding = DeclaredEncoding.Match(declaration.Value);
            if (encoding.Success
                && !encoding.Groups[1].Value.Equals("utf-8", StringComparison.OrdinalIgnoreCase)
                && !encoding.Groups[1].Value.Equals("us-ascii", StringComparison.OrdinalIgnoreCase))
                return null;
        }
        return new UTF8Encoding(false, true).GetString(span);
    }

    // ---- tolerant matching ----------------------------------------------------------------------------------------

    private static bool Is(XElement element, string localName)
        => element.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<XElement> Named(IEnumerable<XElement> elements, string localName)
        => elements.Where(e => Is(e, localName));

    /// <summary>Raw attribute value by local name, any case; an unqualified attribute wins over a prefixed one.</summary>
    private static string? Attr(XElement element, string localName)
        => element.Attributes()
            .Where(a => !a.IsNamespaceDeclaration && a.Name.LocalName.Equals(localName, StringComparison.OrdinalIgnoreCase))
            .OrderBy(a => a.Name.NamespaceName.Length == 0 ? 0 : 1)
            .FirstOrDefault()?.Value;

    private static bool IsExpression(string value)
        => value.Contains("${", StringComparison.Ordinal) || value.Contains("#{", StringComparison.Ordinal);

    /// <summary>Attribute value that may enter the model: null when missing, empty or an expression.</summary>
    private static string? Text(XElement element, string localName)
    {
        var value = Attr(element, localName);
        return string.IsNullOrEmpty(value) || IsExpression(value) ? null : value;
    }

    private static ShimejiAnimation ReadAnimation(XElement animation)
        => new(Attr(animation, "Condition") is not null, Named(animation.Elements(), "Pose").Select(ReadPose).ToList());

    private static ShimejiPose ReadPose(XElement pose)
    {
        int? x = null, y = null;
        var parts = Text(pose, "ImageAnchor")?.Split(',');
        if (parts is { Length: 2 } && Coordinate(parts[0]) is { } px && Coordinate(parts[1]) is { } py)
            (x, y) = (px, py);
        var duration = Number(Text(pose, "Duration"), ShimejiConstants.MaxDurationTicks);
        return new ShimejiPose(Text(pose, "Image"), x, y, duration == 0 ? null : duration);
    }

    private static int? Coordinate(string text)
        => int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v : null;

    /// <summary>A non-negative whole number clamped to <paramref name="max"/>; null when anything else.</summary>
    private static int? Number(string? text, int max)
    {
        var digits = text?.Trim();
        if (string.IsNullOrEmpty(digits) || !digits.All(char.IsAsciiDigit)) return null;
        return long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var v) && v < max ? (int)v : max;
    }

    private static string Missing(XDocument document, string element)
    {
        var elements = document.Descendants().ToList();
        if (!elements.Any(e => Is(e, element)) && elements.Any(e => !e.Name.LocalName.All(char.IsAscii)))
            return BadTags;
        return $"no {element} elements found";
    }
}
