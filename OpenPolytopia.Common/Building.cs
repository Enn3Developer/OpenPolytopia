namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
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

public class BuildingManager {
  private readonly Dictionary<BuildingType, Building> _buildings = new(32);

  public Building? this[BuildingType type] => _buildings.GetValueOrDefault(type);

  public void RegisterBuilding(BuildingType type, Building building) {
    ArgumentNullException.ThrowIfNull(building);
    if (!Enum.IsDefined(type))
      throw new ArgumentException($"{type} isn't a valid building type", nameof(type));
    if (!_buildings.TryAdd(type, building))
      throw new ArgumentException($"building {type} is registered more than once", nameof(type));
  }

  public void RegisterBuildings(BuildingsSerializedData data) {
    ArgumentNullException.ThrowIfNull(data);
    ArgumentNullException.ThrowIfNull(data.Buildings);
    foreach (var b in data.Buildings) {
      ArgumentNullException.ThrowIfNull(b);
      RegisterBuilding(b.Type, b.Building);
    }
  }

  public static bool TryGetResourceTile(ResourceType resource, out TileKind kind, out int modifier) {
    var mapped = resource switch {
      ResourceType.Fruit => (TileKind.Field, (int)FieldTileModifier.Fruit),
      ResourceType.Crop => (TileKind.Field, (int)FieldTileModifier.Crop),
      ResourceType.Animal => (TileKind.Forest, (int)ForestTileModifier.Animal),
      ResourceType.Fish => (TileKind.Water, (int)WaterTileModifier.Fish),
      ResourceType.Mineral => (TileKind.Mountain, (int)MountainTileModifier.Ore),
      _ => ((TileKind, int)?)null,
    };
    if (mapped is (var k, var m)) {
      kind = k;
      modifier = m;
      return true;
    }
    kind = default;
    modifier = 0;
    return false;
  }
}
