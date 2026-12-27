namespace OpenPolytopia.Data;

using System;
using System.Linq;
using Common;
using Godot;
using Godot.Collections;

/// <summary>One entry of <c>tribes.json</c>, editable from the inspector.</summary>
[Tool, GlobalClass]
public partial class TribeResource : Resource {
  private const string RATE_RANGE = "0,10,0.01,or_greater";

  [Export] public TribeType TribeType { get; set; }
  /// <summary>Whether it knows something before the first turn.</summary>
  [Export] public bool HasTechnology { get; set; } = true;
  [Export] public BranchType StartingBranch { get; set; }
  /// <summary>Empty to begin with the first technology of the branch.</summary>
  [Export] public string StartingTech { get; set; } = "";
  [Export] public TroopType StartingUnit { get; set; } = TroopType.Warrior;
  [Export] public Array<TechOverrideResource> TechOverrides { get; set; } = [];
  [Export(PropertyHint.Range, "0,100,1,or_greater")] public int StartingStars { get; set; }
  [Export(PropertyHint.Range, "1,5,1")] public int StartingLevel { get; set; } = 1;

  [ExportGroup("Spawn Rate")]
  [Export(PropertyHint.Range, RATE_RANGE)] public float FruitRate { get; set; } = 1.0f;
  [Export(PropertyHint.Range, RATE_RANGE)] public float CropRate { get; set; } = 1.0f;
  [Export(PropertyHint.Range, RATE_RANGE)] public float AnimalRate { get; set; } = 1.0f;
  [Export(PropertyHint.Range, RATE_RANGE)] public float MineralRate { get; set; } = 1.0f;
  [Export(PropertyHint.Range, RATE_RANGE)] public float FishRate { get; set; } = 1.0f;

  [ExportGroup("Terrain Rate")]
  [Export(PropertyHint.Range, RATE_RANGE)] public float ForestRate { get; set; } = 1.0f;
  [Export(PropertyHint.Range, RATE_RANGE)] public float MountainRate { get; set; } = 1.0f;
  [Export(PropertyHint.Range, RATE_RANGE)] public float WaterRate { get; set; } = 1.0f;

  public static TribeResource FromData(TribeType type, Tribe tribe) {
    ArgumentNullException.ThrowIfNull(tribe);
    ArgumentNullException.ThrowIfNull(tribe.SpawnRate);
    ArgumentNullException.ThrowIfNull(tribe.TerrainRate);
    return new() {
      TribeType = type, HasTechnology = tribe.StartingBranch != null, StartingBranch = tribe.StartingBranch ?? default, StartingTech = tribe.StartingTech ?? "",
      StartingUnit = tribe.StartingUnit, StartingStars = tribe.StartingStars, StartingLevel = tribe.StartingLevel ?? 1,
      TechOverrides = [.. (tribe.TechOverrides ?? []).Select(TechOverrideResource.FromData)],
      FruitRate = tribe.SpawnRate.FruitRate, CropRate = tribe.SpawnRate.CropRate,
      AnimalRate = tribe.SpawnRate.AnimalRate, MineralRate = tribe.SpawnRate.MineralRate, FishRate = tribe.SpawnRate.FishRate,
      ForestRate = tribe.TerrainRate.ForestRate, MountainRate = tribe.TerrainRate.MountainRate, WaterRate = tribe.TerrainRate.WaterRate
    };
  }

  public TribeSerializedData ToData() => new() {
    TribeType = TribeType,
    Tribe = new Tribe {
      StartingBranch = HasTechnology ? StartingBranch : null, StartingTech = StartingTech.Length == 0 ? null : StartingTech,
      StartingUnit = StartingUnit, StartingStars = StartingStars, StartingLevel = StartingLevel > 1 ? StartingLevel : null,
      TechOverrides = TechOverrides.Count == 0 ? null : TechOverrides.Select((o, i) =>
        (o ?? throw new InvalidOperationException($"tech override {i} of {TribeType} is empty")).ToData()).ToList(),
      SpawnRate = new() { FruitRate = FruitRate, CropRate = CropRate, AnimalRate = AnimalRate, MineralRate = MineralRate, FishRate = FishRate },
      TerrainRate = new() { ForestRate = ForestRate, MountainRate = MountainRate, WaterRate = WaterRate }
    }
  };
}
