namespace OpenPolytopia.Common;

using System.IO;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Text.Unicode;

/// <summary>The files with the data of the game, as they are inside of this library, and how to read and write them.</summary>
public static class EmbeddedResources {
  private const string TROOPS = "troops.json", TRIBES = "tribes.json", TECH_TREE = "tech_tree.json", BUILDINGS = "buildings.json";

  private static readonly JsonSerializerOptions _json = new() {
    Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    TypeInfoResolver = JsonTypeInfoResolver.Combine(TribeGenerationContext.Default, TroopGenerationContext.Default,
      TechTreeGenerationContext.Default, BuildingGenerationContext.Default),
    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    // A typo looks just like something that somebody has left out, unless one asks for every word.
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectNullableAnnotations = true,
  };

  public static string TroopsData => Read(TROOPS);
  public static string TribesData => Read(TRIBES);
  public static string TechTreeData => Read(TECH_TREE);
  public static string BuildingsData => Read(BUILDINGS);

  public static TroopsSerializedData LoadTroops() => ParseTroops(TroopsData);
  public static TribesSerializedData LoadTribes() => ParseTribes(TribesData);
  public static TechTreeSerializedData LoadTechTree() => ParseTechTree(TechTreeData);
  public static BuildingsSerializedData LoadBuildings() => ParseBuildings(BuildingsData);

  public static TroopsSerializedData ParseTroops(string json) => Parse<TroopsSerializedData>(TROOPS, json);
  public static TribesSerializedData ParseTribes(string json) => Parse<TribesSerializedData>(TRIBES, json);
  public static TechTreeSerializedData ParseTechTree(string json) => Parse<TechTreeSerializedData>(TECH_TREE, json);
  public static BuildingsSerializedData ParseBuildings(string json) => Parse<BuildingsSerializedData>(BUILDINGS, json);

  public static string Serialize(TroopsSerializedData troops) => JsonSerializer.Serialize(troops, _json);
  public static string Serialize(TribesSerializedData tribes) => JsonSerializer.Serialize(tribes, _json);
  public static string Serialize(TechTreeSerializedData techTree) => JsonSerializer.Serialize(techTree, _json);

  private static T Parse<T>(string file, string json) where T : class {
    try {
      return JsonSerializer.Deserialize<T>(json, _json) ?? throw new JsonException("there is nothing in it");
    }
    catch (JsonException e) {
      throw new InvalidDataException($"{file}: {e.Message}", e);
    }
  }

  private static string Read(string file) {
    using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"OpenPolytopia.Common.resources.{file}")
      ?? throw new FileNotFoundException($"{file} isn't among the resources");
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  }
}
