using System.Globalization;
using System.Text;
using DesktopPet.Core.Expression;
using DesktopPet.Core.Packs;

namespace DesktopPet.PackTool;

/// <summary>
/// The preview page (D-06): one self-contained offline HTML file with inline CSS and data URIs only. No script.
/// Author text only ever appears as escaped element text; CSS class and keyframe names come from indexes.
/// </summary>
public static class PreviewHtml
{
    /// <summary>The first two lines of every page. A file that does not start with them is never overwritten.</summary>
    public const string Header = "<!DOCTYPE html>\n<!-- DesktopPet.PackTool preview -->\n";

    private const string Policy = "default-src 'none'; img-src data:; style-src 'unsafe-inline'";

    private const string BaseStyle =
        "body{font-family:sans-serif;background:#f4f4f4;color:#222;margin:16px}\n" +
        "table{border-collapse:collapse;background:#fff}\n" +
        "th,td{border:1px solid #ccc;padding:6px;text-align:left;vertical-align:top;font-size:12px}\n" +
        ".scroll{overflow-x:auto}\n" +
        ".note{display:block}\n" +
        ".warn{color:#a40000}\n" +
        ".sprite{zoom:2;image-rendering:pixelated;background-repeat:no-repeat;background-color:#d8d8d8}\n" +
        ".first{background-position:0 0}\n";

    private sealed record Strip(int Index, AnimationDef Def, int Frames, byte[] Png);

    public static string Render(LoadedPack pack, PreviewData model, IReadOnlyList<string> softAlphaFiles, int ignoredCount)
    {
        var strips = new Dictionary<string, Strip>(StringComparer.Ordinal);
        foreach (var (name, def) in pack.Manifest.Animations.OrderBy(p => p.Key, StringComparer.Ordinal))
            strips[name] = new Strip(strips.Count, def, pack.FrameCounts[name], ReadStrip(Path.Combine(pack.RootDir, def.File)));

        var css = new StringBuilder(BaseStyle);
        var width = pack.Manifest.FrameWidth;
        foreach (var s in strips.Values)
        {
            Line(css, $".s{s.Index}{{background-image:url(data:image/png;base64,{Convert.ToBase64String(s.Png)});width:{width}px;height:{pack.Manifest.FrameHeight}px}}");
            Line(css, $".w{s.Index}{{width:{width * s.Frames}px}}");
            Line(css, $".l{s.Index}{{background-position:-{width * (s.Frames - 1)}px 0}}");
            Line(css, $"@keyframes k{s.Index}{{from{{background-position:0 0}}to{{background-position:-{width * s.Frames}px 0}}}}");
        }

        // One playback class per strip and speed, created as the page asks for it.
        var players = new Dictionary<(int, double), string>();
        string Player(Strip s, double multiplier)
        {
            if (players.TryGetValue((s.Index, multiplier), out var known)) return known;
            var name = "p" + Number(players.Count);
            var seconds = s.Frames / (s.Def.Fps * multiplier);
            Line(css, $".{name}{{animation:k{s.Index} {Number(seconds)}s steps({s.Frames}) infinite}}");
            return players[(s.Index, multiplier)] = name;
        }

        var body = new StringBuilder();
        AppendHeader(body, pack, softAlphaFiles, ignoredCount);
        AppendAnimations(body, strips, Player);
        AppendActions(body, model, strips, Player);
        AppendVariants(body, model);

        var page = new StringBuilder(Header);
        Line(page, "<html lang=\"en\">");
        Line(page, "<head>");
        Line(page, "<meta charset=\"utf-8\">");
        Line(page, $"<meta http-equiv=\"Content-Security-Policy\" content=\"{Policy}\">");
        Line(page, $"<title>Pack preview: {Escape(pack.Name)}</title>");
        Line(page, "<style>");
        page.Append(css);
        Line(page, "</style>");
        Line(page, "</head>");
        Line(page, "<body>");
        page.Append(body);
        Line(page, "</body>");
        Line(page, "</html>");
        return page.ToString();
    }

    private static void AppendHeader(StringBuilder body, LoadedPack pack, IReadOnlyList<string> softAlphaFiles, int ignoredCount)
    {
        var m = pack.Manifest;
        Line(body, $"<h1>{Escape(pack.Name)}</h1>");
        Line(body, $"<p>schemaVersion {m.SchemaVersion}, frames {m.FrameWidth} x {m.FrameHeight}, art faces {(m.FacesLeft ? "left" : "right")}. Shown at 2x.</p>");
        foreach (var file in softAlphaFiles)
            Line(body, $"<p class=\"warn\">WARNING {Escape(file)}: soft alpha (the pet window needs alpha 0 or 255)</p>");
        Line(body, $"<p>Ignored variant entries: {Number(ignoredCount)}</p>");
    }

    private static void AppendAnimations(StringBuilder body, Dictionary<string, Strip> strips, Func<Strip, double, string> player)
    {
        Line(body, "<h2>Animations</h2>");
        Line(body, "<p>Each animation at its manifest fps (repeated here even when it plays once), then the whole strip.</p>");
        foreach (var (name, s) in strips)
        {
            Line(body, $"<h3>{Escape(name)}</h3>");
            Line(body, $"<p>{Escape(s.Def.File)}: {Number(s.Def.Fps)} fps, {Number(s.Frames)} frames, {(s.Def.Loop ? "loops" : "plays once")}</p>");
            Line(body, $"<div class=\"sprite s{s.Index} {player(s, 1.0)}\"></div>");
            Line(body, $"<div class=\"scroll\"><div class=\"sprite s{s.Index} w{s.Index}\"></div></div>");
        }
    }

    private static void AppendActions(StringBuilder body, PreviewData model, Dictionary<string, Strip> strips, Func<Strip, double, string> player)
    {
        Line(body, "<h2>Actions by emotion</h2>");
        Line(body, "<p>What the pet plays. Where several candidates are listed, the pet picks by weight and one pick is drawn.</p>");
        Line(body, "<div class=\"scroll\"><table>");
        body.Append("<tr><th>action</th>");
        foreach (var emotion in Enum.GetValues<Emotion>())
            body.Append($"<th>{emotion.ToString().ToLowerInvariant()}</th>");
        Line(body, "</tr>");

        foreach (var row in model.Cells.GroupBy(c => c.Action))
        {
            body.Append($"<tr><th>{Escape(row.Key)}</th>");
            foreach (var cell in row)
            {
                body.Append($"<td id=\"c-{Escape(cell.Action)}-{cell.Emotion.ToString().ToLowerInvariant()}\">");
                if (cell.Choice is { } choice)
                {
                    var s = strips[choice.Animation];
                    var look = choice.Hold switch
                    {
                        HoldKind.FirstFrame => "first",
                        HoldKind.LastFrame => "l" + Number(s.Index),
                        _ => player(s, choice.FpsMultiplier),
                    };
                    body.Append($"<div class=\"sprite s{s.Index} {look}\"></div>");
                    body.Append($"<span class=\"note\">{Escape(choice.Animation)}</span>");
                }
                body.Append($"<span class=\"note\">{Escape(cell.Label)}</span>");
                if (cell.Candidates.Count > 0)
                {
                    var list = string.Join(", ", cell.Candidates.Select(v => $"{v.Animation} (weight {Number(v.Weight)})"));
                    body.Append($"<span class=\"note\">candidates: {Escape(list)}</span>");
                }
                body.Append("</td>");
            }
            Line(body, "</tr>");
        }
        Line(body, "</table></div>");
    }

    private static void AppendVariants(StringBuilder body, PreviewData model)
    {
        Line(body, "<h2>Variant candidates</h2>");
        if (model.Variants.Count == 0)
        {
            Line(body, "<p>This pack declares no variants.</p>");
            return;
        }
        Line(body, "<table>");
        Line(body, "<tr><th>action</th><th>emotion</th><th>animation</th><th>weight</th></tr>");
        foreach (var v in model.Variants)
            Line(body, $"<tr><td>{Escape(v.Action)}</td><td>{Escape(v.Emotion)}</td><td>{Escape(v.Animation)}</td><td>{Number(v.Weight)}</td></tr>");
        Line(body, "</table>");
    }

    // The strip passed the validator and the decoder; the bound holds even if the file grew since then.
    private static byte[] ReadStrip(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var buffer = new byte[PackLimits.MaxFileBytes + 1];
        var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        if (read > PackLimits.MaxFileBytes) throw new InvalidDataException("strip is larger than the pack limit");
        return buffer[..read];
    }

    private static void Line(StringBuilder builder, string text) => builder.Append(text).Append('\n');

    private static string Number(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);

    /// <summary>Control and Unicode format characters become '?', then the five HTML characters are replaced.</summary>
    private static string Escape(string text)
    {
        var clean = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format)
                clean.Append('?');
            else
                clean.Append(rune.ToString());
        }
        return clean.ToString()
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&#39;");
    }
}
