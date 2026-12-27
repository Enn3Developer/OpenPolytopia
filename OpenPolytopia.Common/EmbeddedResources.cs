namespace OpenPolytopia.Common;

using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Text.Unicode;

public static class EmbeddedResources {
  private static readonly JsonSerializerOptions _jsonOptions = new() {
    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(UnicodeRanges.All),
    TypeInfoResolver = JsonTypeInfoResolver.Combine(TribeGenerationContext.Default, TroopGenerationContext.Default,
      TechTreeGenerationContext.Default, BuildingGenerationContext.Default),
    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
  };

  public static string TroopsData => GetResource("OpenPolytopia.Common.resources.troops.json");
  public static string TribesData => GetResource("OpenPolytopia.Common.resources.tribes.json");
  public static string TechTreeData => GetResource("OpenPolytopia.Common.resources.tech_tree.json");
  public static string BuildingsData => GetResource("OpenPolytopia.Common.resources.buildings.json");

  public static TroopsSerializedData? LoadTroops() => ParseTroops(TroopsData);
  public static TribesSerializedData? LoadTribes() => ParseTribes(TribesData);
  public static TechTreeSerializedData? LoadTechTree() => ParseTechTree(TechTreeData);
  public static BuildingsSerializedData? LoadBuildings() => ParseBuildings(BuildingsData);

  public static TroopsSerializedData? ParseTroops(string json) => JsonSerializer.Deserialize<TroopsSerializedData>(json, _jsonOptions);
  public static TribesSerializedData? ParseTribes(string json) => JsonSerializer.Deserialize<TribesSerializedData>(json, _jsonOptions);
  public static TechTreeSerializedData? ParseTechTree(string json) => JsonSerializer.Deserialize<TechTreeSerializedData>(json, _jsonOptions);
  public static BuildingsSerializedData? ParseBuildings(string json) => JsonSerializer.Deserialize<BuildingsSerializedData>(json, _jsonOptions);

  public static string Serialize(TroopsSerializedData troops) => JsonSerializer.Serialize(troops, _jsonOptions);
  public static string Serialize(TribesSerializedData tribes) => JsonSerializer.Serialize(tribes, _jsonOptions);
  public static string Serialize(TechTreeSerializedData techTree) => JsonSerializer.Serialize(techTree, _jsonOptions);
  public static string Serialize(BuildingsSerializedData buildings) => JsonSerializer.Serialize(buildings, _jsonOptions);

  public static string GetResource(string name) {
    using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
      ?? throw new FileNotFoundException($"{name} isn't among the resources");
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  }
}
