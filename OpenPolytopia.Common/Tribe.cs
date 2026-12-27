namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.Json.Serialization;

/// <summary>Every tribe there is.</summary>
public sealed class TribeCatalog {
  private readonly Dictionary<TribeType, Tribe> _tribes;

  /// <summary>In the order of the file, which is also the one in which people get to choose them.</summary>
  public IReadOnlyList<TribeType> Types { get; }

  public Tribe? this[TribeType type] => _tribes.GetValueOrDefault(type);

  public TribeCatalog(TribesSerializedData data) {
    ArgumentNullException.ThrowIfNull(data);
    _tribes = GameData.ByName(data.Tribes.Select(entry => (entry.TribeType, entry.Tribe)));
    Types = [.. data.Tribes.Select(entry => entry.TribeType)];
  }
}

/// <summary>What people bring along to the first turn, and what the land around their capital looks like.</summary>
public class Tribe {
  /// <summary>Where its first technology is. Who has none begins with nothing to build, and with a bigger capital.</summary>
  public BranchType? StartingBranch { get; init; }
  /// <summary>
  /// Id of the technology the tribe begins with, when it isn't the first of the branch. What comes before it has to be
  /// researched all the same.
  /// </summary>
  public string? StartingTech { get; init; }
  public List<TechOverride>? TechOverrides { get; init; }
  public required SpawnRate SpawnRate { get; init; }
  public required TerrainRate TerrainRate { get; init; }
  public required int StartingStars { get; init; }
  /// <summary>How big the capital is at the beginning, if it isn't brand new. The gifts of the levels before that are gone.</summary>
  public int? StartingLevel { get; init; }
  /// <summary>Whoever says nothing begins with a warrior.</summary>
  public TroopType StartingUnit { get; init; }
}

public class SpawnRate {
  public required float FruitRate { get; init; }
  public required float CropRate { get; init; }
  public required float AnimalRate { get; init; }
  public required float FishRate { get; init; }
  public required float MineralRate { get; init; }
}

public class TerrainRate {
  public required float ForestRate { get; init; }
  public required float MountainRate { get; init; }
  public required float WaterRate { get; init; }
}

[JsonConverter(typeof(CamelCaseEnumConverter<TribeType>))]
public enum TribeType {
  [EnumMember(Value = "imperius")] Imperius = 0,
  [EnumMember(Value = "bardur")] Bardur = 1,
  [EnumMember(Value = "oumaji")] Oumaji = 2,
  [EnumMember(Value = "kickoo")] Kickoo = 3,
  [EnumMember(Value = "vengir")] Vengir = 4,
  [EnumMember(Value = "elyrion")] Elyrion = 5,
  [EnumMember(Value = "xinXi")] XinXi = 6,
  [EnumMember(Value = "zebasi")] Zebasi = 7,
  [EnumMember(Value = "hoodrick")] Hoodrick = 8,
  [EnumMember(Value = "aiMo")] AiMo = 9,
  [EnumMember(Value = "quetzali")] Quetzali = 10,
  [EnumMember(Value = "yadakk")] Yadakk = 11,
  [EnumMember(Value = "polaris")] Polaris = 12,
  [EnumMember(Value = "aquarion")] Aquarion = 13,
  [EnumMember(Value = "cymanti")] Cymanti = 14,
  [EnumMember(Value = "luxidoor")] Luxidoor = 15,
}

[JsonConverter(typeof(CamelCaseEnumConverter<ResourceType>))]
public enum ResourceType {
  [EnumMember(Value = "none")] None,
  [EnumMember(Value = "fruit")] Fruit,
  [EnumMember(Value = "crop")] Crop,
  [EnumMember(Value = "animal")] Animal,
  [EnumMember(Value = "fish")] Fish,
  [EnumMember(Value = "mineral")] Mineral,
}

[JsonConverter(typeof(CamelCaseEnumConverter<Wonder>))]
public enum Wonder {
  [EnumMember(Value = "none")] None = 0,
  [EnumMember(Value = "parkOfFortune")] ParkOfFortune = 1,
  [EnumMember(Value = "altarOfPeace")] AltarOfPeace = 2,
  [EnumMember(Value = "towerOfWisdom")] TowerOfWisdom = 3,
  [EnumMember(Value = "grandBazaar")] GrandBazaar = 4,
  [EnumMember(Value = "gateOfPower")] GateOfPower = 5,
  [EnumMember(Value = "emperorsTomb")] EmperorsTomb = 6,
  [EnumMember(Value = "eyeOfGod")] EyeOfGod = 7,
  [EnumMember(Value = "cultOfCiru")] CultOfCiru = 8,
}

public class TribeSerializedData {
  public required TribeType TribeType { get; init; }
  public required Tribe Tribe { get; init; }
}

public class TribesSerializedData {
  public required List<TribeSerializedData> Tribes { get; init; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(Tribe))]
[JsonSerializable(typeof(TribeSerializedData))]
[JsonSerializable(typeof(TribesSerializedData))]
public partial class TribeGenerationContext : JsonSerializerContext;
