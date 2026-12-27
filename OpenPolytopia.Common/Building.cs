namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.Json.Serialization;

[JsonConverter(typeof(CamelCaseEnumConverter<BuildingType>))]
public enum BuildingType {
  [EnumMember(Value = "fruit")] Fruit,
  [EnumMember(Value = "hunting")] Hunting,
  [EnumMember(Value = "fishing")] Fishing,
  [EnumMember(Value = "farm")] Farm,
  [EnumMember(Value = "mine")] Mine,
  [EnumMember(Value = "lumberHut")] LumberHut,
  [EnumMember(Value = "port")] Port,
  [EnumMember(Value = "windmill")] Windmill,
  [EnumMember(Value = "sawmill")] Sawmill,
  [EnumMember(Value = "forge")] Forge,
  [EnumMember(Value = "temple")] Temple,
  [EnumMember(Value = "forestTemple")] ForestTemple,
  [EnumMember(Value = "mountainTemple")] MountainTemple,
  [EnumMember(Value = "waterTemple")] WaterTemple,
  [EnumMember(Value = "road")] Road,
  [EnumMember(Value = "market")] Market,
  [EnumMember(Value = "sanctuary")] Sanctuary,
  [EnumMember(Value = "iceBank")] IceBank,
  [EnumMember(Value = "outpost")] Outpost,
  [EnumMember(Value = "fungi")] Fungi,
  [EnumMember(Value = "algae")] Algae,
  [EnumMember(Value = "bridge")] Bridge,
  [EnumMember(Value = "altarOfPeace")] AltarOfPeace,
  [EnumMember(Value = "emperorsTomb")] EmperorsTomb,
  [EnumMember(Value = "eyeOfGod")] EyeOfGod,
  [EnumMember(Value = "gateOfPower")] GateOfPower,
  [EnumMember(Value = "grandBazaar")] GrandBazaar,
  [EnumMember(Value = "parkOfFortune")] ParkOfFortune,
  [EnumMember(Value = "towerOfWisdom")] TowerOfWisdom,
  [EnumMember(Value = "mycelium")] Mycelium,
  [EnumMember(Value = "clathrus")] Clathrus,
  [EnumMember(Value = "aquaFarm")] AquaFarm,
  [EnumMember(Value = "atoll")] Atoll,
  [EnumMember(Value = "iceTemple")] IceTemple,
  [EnumMember(Value = "cultOfCiru")] CultOfCiru,
  /// <summary>Nobody builds it: it has always been there, in the corners of the map.</summary>
  [EnumMember(Value = "lighthouse")] Lighthouse,
}

/// <summary>The technology that a tribe needs for something that the others learn somewhere else.</summary>
public class TribeTech {
  public required TribeType Tribe { get; init; }
  public required string Tech { get; init; }
}

public class Building {
  public required TileKind Kind { get; init; }
  public required int TileBuilding { get; init; }
  public required uint Cost { get; init; }
  /// <summary>What most tribes need for it, see <see cref="TechFor"/>.</summary>
  public string? RequiredTech { get; init; }
  public List<TribeTech>? TechOf { get; init; }
  public required uint Population { get; init; }
  public ResourceType RequiresResource { get; init; }
  public bool ConsumesResource { get; init; }
  public bool UniquePerCity { get; init; }
  public BuildingType? AdjacentTo { get; init; }
  public uint AdjacentPopulation { get; init; }
  public bool IsTemple { get; init; }
  /// <summary>The only tribe that builds it, or null when everybody does.</summary>
  public TribeType? Tribe { get; init; }
  /// <summary>Tribes that never build it.</summary>
  public TribeType[]? NotFor { get; init; }
  /// <summary>The monument it is, earned with a task and built once.</summary>
  public Wonder Wonder { get; init; }

  public bool IsFor(TribeType tribe) =>
    (Tribe == null || Tribe == tribe) && (NotFor == null || Array.IndexOf(NotFor, tribe) < 0);

  /// <summary>The technology that a tribe needs to build it.</summary>
  public string? TechFor(TribeType tribe) => TechOf?.Find(other => other.Tribe == tribe)?.Tech ?? RequiredTech;
}

public class BuildingSerializedData {
  public required BuildingType Type { get; init; }
  public required Building Building { get; init; }
}

public class BuildingsSerializedData {
  public required List<BuildingSerializedData> Buildings { get; init; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(Building))]
[JsonSerializable(typeof(BuildingSerializedData))]
[JsonSerializable(typeof(BuildingsSerializedData))]
public partial class BuildingGenerationContext : JsonSerializerContext;

/// <summary>Every kind of building there is, and everything else that people do to their land with the same button.</summary>
public sealed class BuildingCatalog {
  private readonly Dictionary<BuildingType, Building> _buildings;

  /// <summary>Null for what nobody can build.</summary>
  public Building? this[BuildingType type] => _buildings.GetValueOrDefault(type);

  public BuildingCatalog(BuildingsSerializedData data) {
    ArgumentNullException.ThrowIfNull(data);
    _buildings = GameData.ByName(data.Buildings.Select(entry => (entry.Type, entry.Building)));
  }
}
