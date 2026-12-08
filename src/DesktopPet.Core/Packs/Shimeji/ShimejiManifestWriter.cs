using System.Text;
using System.Text.Json;

namespace DesktopPet.Core.Packs.Shimeji;

/// <summary>
/// Writes a pack manifest as pack.json text. All values go through <see cref="Utf8JsonWriter"/> escaping, and optional
/// members that are absent are left out rather than written as empty.
/// </summary>
public static class ShimejiManifestWriter
{
    public static string ToJson(PackManifest manifest)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            json.WriteNumber("schemaVersion", manifest.SchemaVersion);
            if (manifest.Name is not null) json.WriteString("name", manifest.Name);
            json.WriteNumber("frameWidth", manifest.FrameWidth);
            json.WriteNumber("frameHeight", manifest.FrameHeight);
            json.WriteBoolean("facesLeft", manifest.FacesLeft);

            json.WriteStartObject("animations");
            foreach (var (name, animation) in manifest.Animations)
            {
                json.WriteStartObject(name);
                json.WriteString("file", animation.File);
                json.WriteNumber("fps", animation.Fps);
                json.WriteBoolean("loop", animation.Loop);
                json.WriteEndObject();
            }
            json.WriteEndObject();

            if (manifest.Variants is not null)
            {
                json.WriteStartObject("variants");
                foreach (var (action, variants) in manifest.Variants)
                {
                    json.WriteStartArray(action);
                    foreach (var variant in variants)
                    {
                        json.WriteStartObject();
                        json.WriteString("animation", variant.Animation);
                        json.WriteString("emotion", variant.Emotion);
                        json.WriteNumber("weight", variant.Weight);
                        json.WriteEndObject();
                    }
                    json.WriteEndArray();
                }
                json.WriteEndObject();
            }

            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
