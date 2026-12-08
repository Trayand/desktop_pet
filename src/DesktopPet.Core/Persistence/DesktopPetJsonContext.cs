using System.Text.Json;
using System.Text.Json.Serialization;

namespace DesktopPet.Core.Persistence;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = true)]
[JsonSerializable(typeof(PetStateFile))]
[JsonSerializable(typeof(AppSettingsFile))]
[JsonSerializable(typeof(PetsFile))]
[JsonSerializable(typeof(PetRecord))]
[JsonSerializable(typeof(List<PetRecord>))]
[JsonSerializable(typeof(DesktopPet.Core.Packs.PackManifest))]
[JsonSerializable(typeof(DesktopPet.Core.Packs.VariantDef))]
[JsonSerializable(typeof(List<DesktopPet.Core.Packs.VariantDef>))]
[JsonSerializable(typeof(Dictionary<string, List<DesktopPet.Core.Packs.VariantDef>>))]
[JsonSerializable(typeof(DesktopPet.Core.Prank.PrankJournalDto))]
internal sealed partial class DesktopPetJsonContext : JsonSerializerContext
{
}
