namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>Research, building/harvesting, and city capture actions.</summary>
public partial class Game {
  public GameActionResult ResearchTech(int playerId, string techId) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return turnResult;

    var node = player.TechTree.Find(techId);
    if (node == null) return GameActionResult.TechNotFound;
    if (node.Researched) return GameActionResult.TechAlreadyResearched;
    if (!player.TechTree.CanResearch(techId)) return GameActionResult.TechLocked;

    var cost = player.TechTree.ComputeCost(techId, OwnedCities(playerId))!.Value;
    if (player.Stars < (int)cost) return GameActionResult.NotEnoughStars;

    player.Stars -= (int)cost;
    player.TechTree.Research(techId);
    player.Score.AddScore(ScoreType.DiscoveredNewTech);
    return GameActionResult.Ok;
  }

  public BuildResult Build(int playerId, Vector2I position, BuildingType type) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return RejectedBuild(turnResult);
    if (!IsInside(position)) return RejectedBuild(GameActionResult.InvalidPosition);
    if (Buildings[type] is not { } building) return RejectedBuild(GameActionResult.InvalidBuilding);

    return type == BuildingType.Road
      ? BuildRoad(player, position, building)
      : BuildStructure(player, position, type, building);
  }

  public CaptureResult Capture(int playerId, Vector2I position) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return RejectedCapture(turnResult);
    if (!IsInside(position)) return RejectedCapture(GameActionResult.InvalidPosition);

    var troop = Troops[position];
    if (!troop.IsValid()) return RejectedCapture(GameActionResult.NoTroop);
    if (troop.Player != (uint)playerId) return RejectedCapture(GameActionResult.NotTroopOwner);
    if (troop.Moved || troop.Attacked) return RejectedCapture(GameActionResult.TroopAlreadyActed);

    var tile = Grid[position];
    if (tile.Kind != TileKind.Village || tile.City == 0)
      return RejectedCapture(GameActionResult.NotACaptureTarget);

    var cityId = (uint)tile.City;
    var cityData = Cities[cityId];
    if (cityData.Owner == playerId) return RejectedCapture(GameActionResult.NotACaptureTarget);

    return ResolveCapture(player, position, cityId, cityData);
  }

  private BuildResult BuildRoad(PlayerState player, Vector2I position, Building road) {
    var tile = Grid[position];
    if ((tile.Kind != TileKind.Field && tile.Kind != TileKind.Forest) || tile.Roads)
      return RejectedBuild(GameActionResult.WrongTile);
    if (tile.Owner != player.Id && tile.Owner != 0) return RejectedBuild(GameActionResult.TileNotOwned);
    if (road.RequiredTech != null && !player.TechTree.HasResearched(road.RequiredTech))
      return RejectedBuild(GameActionResult.TechLocked);
    if (player.Stars < (int)road.Cost) return RejectedBuild(GameActionResult.NotEnoughStars);

    player.Stars -= (int)road.Cost;
    Grid.ModifyTile(position, (ref Tile t) => t.Roads = true);
    return new BuildResult(GameActionResult.Ok, 0, 0, 0);
  }

  private BuildResult BuildStructure(PlayerState player, Vector2I position, BuildingType type, Building building) {
    var tile = Grid[position];
    var kindMatches = tile.Kind == building.Kind || (building.Kind == TileKind.Water && tile.Kind == TileKind.Ocean);
    if (!kindMatches) return RejectedBuild(GameActionResult.WrongTile);
    if (tile.Owner != player.Id) return RejectedBuild(GameActionResult.TileNotOwned);
    if (tile.City == 0 || Cities[(uint)tile.City].Owner != player.Id)
      return RejectedBuild(GameActionResult.TileNotInCity);
    if (tile.Building != 0) return RejectedBuild(GameActionResult.TileOccupied);

    if (building.RequiresResource != ResourceType.None &&
        (!BuildingManager.TryGetResourceTile(building.RequiresResource, out _, out var resourceModifier) ||
         tile.Modifier != resourceModifier))
      return RejectedBuild(GameActionResult.MissingResource);

    if (building.RequiredTech != null && !HasRequiredTech(player, building.RequiredTech))
      return RejectedBuild(GameActionResult.TechLocked);

    var cityId = (uint)tile.City;
    if (building.UniquePerCity && CityHasBuilding(cityId, tile.Kind, building.TileBuilding))
      return RejectedBuild(GameActionResult.BuildingAlreadyInCity);
    if (player.Stars < (int)building.Cost) return RejectedBuild(GameActionResult.NotEnoughStars);

    player.Stars -= (int)building.Cost;
    Grid.ModifyTile(position, (ref Tile t) => {
      if (building.TileBuilding != 0) t.Building = building.TileBuilding;
      if (building.ConsumesResource) t.Modifier = 0;
    });

    var population = building.Population + (building.AdjacentPopulation * (uint)CountAdjacentMatching(position, building.AdjacentTo));
    var levelsGained = AddPopulation(cityId, population, player);
    FeedAdjacentCities(position, type);
    if (building.IsTemple) player.Score.AddScore(ScoreType.TemplesBuilt);

    return new BuildResult(GameActionResult.Ok, cityId, population, levelsGained);
  }

  private CaptureResult ResolveCapture(PlayerState player, Vector2I position, uint cityId, CityData cityData) {
    var previousOwnerId = cityData.Owner;
    var levelBeforeCapture = (uint)cityData.Level;
    var wasVillage = cityData.Level == 0;

    Cities.ModifyCity(cityId, (ref CityData city) => {
      city.Owner = player.Id;
      if (wasVillage) city.Level = 1;
      city.Troops = 0;
    });
    Grid.ModifyTile(position, (ref Tile t) => {
      t.Owner = player.Id;
      if (wasVillage) t.Modifier = (int)VillageTileModifier.City;
    });

    var claimedTiles = ClaimTerritory(position, cityId, player.Id);
    Troops.ModifyTroop(position, (ref TroopData data) => {
      data.Moved = true;
      data.Attacked = true;
    });

    player.Score.AddScore(ScoreType.VillageConquered);
    for (var claimed = 0u; claimed < claimedTiles; claimed++) player.Score.AddScore(ScoreType.ClaimedTile);

    var eliminatedPlayer = 0;
    if (previousOwnerId != 0 && this[previousOwnerId] is { } previousOwner) {
      previousOwner.Score.AddScore(ScoreType.LoseCity(levelBeforeCapture));
      if (OwnedCities(previousOwnerId) == 0) {
        Eliminate(previousOwner);
        eliminatedPlayer = previousOwnerId;
      }
    }

    return new CaptureResult(GameActionResult.Ok, cityId, previousOwnerId, eliminatedPlayer, claimedTiles);
  }

  private uint ClaimTerritory(Vector2I position, uint cityId, int playerId) {
    var claimedTiles = 0u;
    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        var neighbor = position + new Vector2I(dx, dy);
        if (!IsInside(neighbor)) continue;

        var tile = Grid[neighbor];
        if (tile.City == (int)cityId) {
          Grid.ModifyTile(neighbor, (ref Tile t) => t.Owner = playerId);
        }
        else if (tile.Owner == 0 && tile.City == 0 && tile.Kind != TileKind.Village) {
          Grid.ModifyTile(neighbor, (ref Tile t) => {
            t.Owner = playerId;
            t.City = (int)cityId;
          });
          claimedTiles++;
        }
      }
    }
    return claimedTiles;
  }

  private uint AddPopulation(uint cityId, uint amount, PlayerState owner) {
    if (amount == 0) return 0;
    var levelsGained = 0u;
    Cities.ModifyCity(cityId, (ref CityData city) => {
      city.Population += (int)amount;
      while (city.LevelUp()) levelsGained++;
    });
    if (levelsGained > 0) owner.Score.AddScore(ScoreType.CityLevelUp(levelsGained));
    return levelsGained;
  }

  private int CountAdjacentMatching(Vector2I position, BuildingType? adjacentTo) {
    if (adjacentTo == null || Buildings[adjacentTo.Value] is not { } adjacentBuilding) return 0;
    var count = 0;
    foreach (var neighbor in Neighbors(position)) {
      var t = Grid[neighbor];
      if (t.Kind == adjacentBuilding.Kind && t.Building == adjacentBuilding.TileBuilding) count++;
    }
    return count;
  }

  private void FeedAdjacentCities(Vector2I position, BuildingType builtType) {
    foreach (var neighbor in Neighbors(position)) {
      var t = Grid[neighbor];
      if (t.Building == 0 || t.City == 0) continue;

      var neighborType = FindBuildingType(t.Kind, t.Building);
      if (neighborType == null || Buildings[neighborType.Value] is not { } neighborBuilding ||
          neighborBuilding.AdjacentTo != builtType)
        continue;

      var neighborCityId = (uint)t.City;
      if (this[Cities[neighborCityId].Owner] is { } neighborOwner)
        AddPopulation(neighborCityId, neighborBuilding.AdjacentPopulation, neighborOwner);
    }
  }

  private bool CityHasBuilding(uint cityId, TileKind kind, int tileBuilding) {
    for (var index = 0u; index < Grid.Size * Grid.Size; index++) {
      var t = Grid[index];
      if (t.City == (int)cityId && t.Kind == kind && t.Building == tileBuilding) return true;
    }
    return false;
  }

  private BuildingType? FindBuildingType(TileKind kind, int tileBuilding) {
    if (tileBuilding == 0) return null;
    foreach (var candidate in Enum.GetValues<BuildingType>()) {
      if (Buildings[candidate] is { } b && b.Kind == kind && b.TileBuilding == tileBuilding) return candidate;
    }
    return null;
  }

  private IEnumerable<Vector2I> Neighbors(Vector2I position) {
    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        if (dx == 0 && dy == 0) continue;
        var neighbor = position + new Vector2I(dx, dy);
        if (IsInside(neighbor)) yield return neighbor;
      }
    }
  }

  private static bool HasRequiredTech(PlayerState player, string requiredTech) =>
    player.TechTree.HasResearched(requiredTech) ||
    (requiredTech == TroopMovement.HUNTING && player.TechTree.HasResearched(TroopMovement.FOREST_MAGIC));

  private static BuildResult RejectedBuild(GameActionResult result) => new(result, 0, 0, 0);
  private static CaptureResult RejectedCapture(GameActionResult result) => new(result, 0, 0, 0, 0);
}

public readonly record struct BuildResult(GameActionResult Result, uint CityId, uint Population, uint LevelsGained);

public readonly record struct CaptureResult(GameActionResult Result, uint CityId, int PreviousOwner,
  int EliminatedPlayer, uint ClaimedTiles);
