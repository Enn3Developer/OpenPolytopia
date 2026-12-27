namespace OpenPolytopia.Common.Maps;

using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Puts something to collect around the cities, and makes sure that everybody has a use for what they already know.</summary>
internal sealed class ResourcePlacer(MapDraft draft, TribeCatalog tribes) {
  private const float FIELDS = 1f - Landscaper.FORESTS - Landscaper.MOUNTAINS;
  // Resources are a share of all the land next to a city, but every one is drawn only where it can be: 19% of the land has animals, which
  // is half of the forests.
  private const float FRUIT_RATE = 0.18f / FIELDS;
  private const float CROP_RATE = 0.18f / FIELDS;
  private const float ANIMAL_RATE = 0.19f / Landscaper.FORESTS;
  private const float ORE_RATE = 0.11f / Landscaper.MOUNTAINS;
  private const float FISH_RATE = 0.5f;
  /// <summary>How much of that is left where the borders of a city only get to later on.</summary>
  private const float BEYOND_THE_BORDERS = 1f / 3f;
  private const float MOST_FIELDS = 0.9f;
  private const int LEAST_AT_HOME = 2;

  /// <summary>
  /// What people who begin with a branch can make use of from the first turn on, the best first. Everybody can find fruit.
  /// </summary>
  private static readonly Dictionary<BranchType, (TileKind Kind, int[] Resources)[]> _harvests = new() {
    [BranchType.Organization] = [(TileKind.Field, [(int)FieldTileModifier.Fruit])],
    [BranchType.Hunting] = [(TileKind.Forest, [(int)ForestTileModifier.Animal]), (TileKind.Field, [(int)FieldTileModifier.Fruit])],
    [BranchType.Fishing] = [(TileKind.Water, [(int)WaterTileModifier.Fish]), (TileKind.Field, [(int)FieldTileModifier.Fruit])],
    [BranchType.Climbing] = [(TileKind.Mountain, [(int)MountainTileModifier.Ore]), (TileKind.Field, [(int)FieldTileModifier.Fruit])],
    [BranchType.Riding] = [(TileKind.Field, [(int)FieldTileModifier.Fruit, (int)FieldTileModifier.Crop])],
  };

  public void Place() {
    for (var tile = 0u; tile < draft.Tiles; tile++) {
      if (draft.ZoneOf(tile) is not (Zone.Territory or Zone.Border) || draft.IsLighthouse(tile)) continue;
      Sow(tile, draft.ZoneOf(tile) == Zone.Territory ? 1f : BEYOND_THE_BORDERS);
    }
    for (var i = 0; i < draft.Capitals.Count; i++) Provide(draft.Capitals[i], draft.Players[i].Tribe);
  }

  private void Sow(uint tile, float share) {
    var land = draft.Grid[tile];
    var rates = tribes[land.Biome]?.SpawnRate;
    bool Happens(float rate) => draft.Dice.NextSingle() < rate * share;
    switch (land.Kind) {
      case TileKind.Field:
        var (fruit, crop) = (FRUIT_RATE * (rates?.FruitRate ?? 1f) * share, CROP_RATE * (rates?.CropRate ?? 1f) * share);
        // Two tribes love both: neither may take the place of the other.
        var crowd = Math.Max(1f, (fruit + crop) / MOST_FIELDS);
        (fruit, crop) = (fruit / crowd, crop / crowd);
        var roll = draft.Dice.NextSingle();
        if (roll < fruit + crop) Put(tile, (int)(roll < fruit ? FieldTileModifier.Fruit : FieldTileModifier.Crop));
        break;
      case TileKind.Forest when Happens(ANIMAL_RATE * (rates?.AnimalRate ?? 1f)): Put(tile, (int)ForestTileModifier.Animal); break;
      case TileKind.Mountain when Happens(ORE_RATE * (rates?.MineralRate ?? 1f)): Put(tile, (int)MountainTileModifier.Ore); break;
      case TileKind.Water when Happens(FISH_RATE * (rates?.FishRate ?? 1f)): Put(tile, (int)WaterTileModifier.Fish); break;
      default: break;
    }
  }

  private void Put(uint tile, int resource) => draft.Grid.ModifyTile(tile, (ref Tile t) => t.Modifier = resource);

  /// <summary>Gives a capital at least two things that its people can use right away.</summary>
  private void Provide(uint capital, TribeType type) {
    var tribe = tribes[type];
    // Nobody could collect what is below a lighthouse.
    var land = draft.Around(capital, 1).Where(tile => !draft.IsLighthouse(tile)).ToList();
    if (type.LivesInWater()) {
      // The sea follows those who were born in it, even into the desert.
      for (var fish = land.Count(IsFish); fish < LEAST_AT_HOME && AddFish(land); fish++) { }
    }
    else if (tribe?.StartingTech == TechIds.FARMING) {
      // Whoever starts as a farmer needs something to farm; for Cymanti these are the spores.
      for (var crops = land.Count(IsCrop); crops < LEAST_AT_HOME && AddCrop(land); crops++) { }
    }
    else {
      // Whoever knows nothing yet learns what there is more of.
      BranchType[] choices = [BranchType.Organization, BranchType.Hunting, BranchType.Fishing];
      var branch = tribe?.StartingBranch ?? choices.MaxBy(choice => land.Count(tile => IsHarvest(tile, choice)));
      for (var harvest = land.Count(tile => IsHarvest(tile, branch)); harvest < LEAST_AT_HOME && AddHarvest(land, branch); harvest++) { }
    }
  }

  private bool IsFish(uint tile) => draft.Grid[tile] is { Kind: TileKind.Water, Modifier: (int)WaterTileModifier.Fish };
  private bool IsCrop(uint tile) => draft.Grid[tile] is { Kind: TileKind.Field, Modifier: (int)FieldTileModifier.Crop };
  private bool IsHarvest(uint tile, BranchType branch) =>
    _harvests[branch].Any(harvest => harvest.Kind == draft.Grid[tile].Kind && harvest.Resources.Contains(draft.Grid[tile].Modifier));

  /// <summary>Puts fish in empty water, or digs a pond for them.</summary>
  private bool AddFish(List<uint> land) {
    if (AddTo(land, TileKind.Water, [(int)WaterTileModifier.Fish])) return true;
    var dry = land.Where(tile => draft.IsLand(tile) && draft.Grid[tile] is { Kind: not TileKind.Village, Ruin: false }).ToList();
    // Better where there is nothing else to lose.
    var empty = dry.Where(tile => draft.Grid[tile].Modifier == 0).ToList();
    return Make(empty.Count > 0 ? empty : dry, TileKind.Water, (int)WaterTileModifier.Fish);
  }

  /// <summary>Puts a crop on an empty field, or makes one out of whatever else is there.</summary>
  private bool AddCrop(List<uint> land) => AddTo(land, TileKind.Field, [(int)FieldTileModifier.Crop]) ||
    Make([.. land.Where(tile => draft.IsLand(tile) && draft.Grid[tile] is { Kind: not TileKind.Village, Ruin: false } && !IsCrop(tile))],
      TileKind.Field, (int)FieldTileModifier.Crop);

  /// <summary>Adds what a branch is good for where there is room for it, or clears some land for fruit.</summary>
  private bool AddHarvest(List<uint> land, BranchType branch) =>
    _harvests[branch].Any(harvest => AddTo(land, harvest.Kind, harvest.Resources)) ||
    Make([.. land.Where(tile => draft.Grid[tile] is { Kind: TileKind.Forest or TileKind.Mountain, Modifier: 0, Ruin: false })],
      TileKind.Field, (int)FieldTileModifier.Fruit);

  private bool AddTo(List<uint> land, TileKind kind, int[] resources) {
    var empty = land.Where(tile => draft.Grid[tile] is { Modifier: 0, Ruin: false } free && free.Kind == kind).ToList();
    if (empty.Count == 0) return false;
    var spot = draft.Pick(empty);
    Put(spot, resources.Length == 1 ? resources[0] : draft.Pick(resources));
    return true;
  }

  private bool Make(List<uint> spots, TileKind kind, int resource) {
    if (spots.Count == 0) return false;
    draft.Grid.ModifyTile(draft.Pick(spots), (ref Tile t) => (t.Kind, t.Modifier) = (kind, resource));
    return true;
  }
}
