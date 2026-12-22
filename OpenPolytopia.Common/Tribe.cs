namespace OpenPolytopia.Common;

using System.Runtime.Serialization;
using System.Text.Json.Serialization;

public class TribeManager {
  public Dictionary<TribeType, Tribe> Tribes { get; } = new(16);
  public Tribe? this[TribeType type] => Tribes.GetValueOrDefault(type);

  public void RegisterTribe(TribeType type, Tribe tribe) {
    ArgumentNullException.ThrowIfNull(tribe);
    if (!Enum.IsDefined(tribe.StartingBranch))
      throw new ArgumentException($"tribe {type} starts on {tribe.StartingBranch}, which isn't a valid branch",
        nameof(tribe));
    if (!Tribes.TryAdd(type, tribe))
      throw new ArgumentException($"tribe {type} is registered more than once", nameof(type));
  }

  public void RegisterTribes(TribesSerializedData tribes) {
    ArgumentNullException.ThrowIfNull(tribes);
    ArgumentNullException.ThrowIfNull(tribes.Tribes);
    foreach (var tribe in tribes.Tribes) {
      ArgumentNullException.ThrowIfNull(tribe);
      RegisterTribe(tribe.TribeType, tribe.Tribe);
    }
  }
}

public class Tribe {
  public required BranchType StartingBranch { get; init; }
  public List<TechOverride>? TechOverrides { get; init; }
  public required SpawnRate SpawnRate { get; init; }
  public required TerrainRate TerrainRate { get; init; }
  public required int StartingStars { get; init; }
  public TroopType StartingUnit { get; init; } = TroopType.Warrior;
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

public enum Wonder {
  None = 0,
  ParkOfFortune = 1,
  AltarOfPeace = 2,
  TowerOfWisdom = 3,
  GrandBazaar = 4,
  GateOfPower = 5,
  EmperorsTomb = 6,
  EyeOfGod = 7,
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
