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
    LearnTech(player, node);
    Settle();
    return GameActionResult.Ok;
  }

  private void LearnTech(PlayerState player, NodeTech node) {
    player.TechTree.Research(node.Id);
    player.Score.AddScore(ScoreType.NewTech(node.Tier));
  }

  public BuildResult Build(int playerId, Vector2I position, BuildingType type) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return RejectedBuild(turnResult);
    var check = Construction.Check(this, playerId, position, type);
    if (check != GameActionResult.Ok) return RejectedBuild(check);

    var building = Buildings[type]!;
    player.Stars -= (int)building.Cost;
    var result = Raise(player, position, type, building);
    Settle();
    return result;
  }

  public CaptureResult Capture(int playerId, Vector2I position) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return RejectedCapture(turnResult);
    var check = this.CheckCapture(playerId, position);
    if (check != GameActionResult.Ok) return RejectedCapture(check);

    var cityId = (uint)Grid[position].City;
    var result = ResolveCapture(player, position, cityId, Cities[cityId]);
    Settle();
    return result;
  }

  public GameActionResult ChooseCityReward(int playerId, Vector2I position, uint choice) =>
    ChooseCityReward(playerId, position, choice, out _);

  public GameActionResult ChooseCityReward(int playerId, Vector2I position, uint choice, out int chosenLevel) {
    chosenLevel = 0;
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return turnResult;
    if (!IsInside(position)) return GameActionResult.InvalidPosition;

    var tile = Grid[position];
    if (tile.Kind != TileKind.Village || tile.City == 0) return GameActionResult.NotACity;

    var cityId = (uint)tile.City;
    var city = Cities[cityId];
    if (city.Owner != playerId) return GameActionResult.CityNotOwned;
    if (city.PendingRewardLevel < 2 || choice > 1) return GameActionResult.InvalidParameters;

    chosenLevel = PopPendingReward(cityId);
    ApplyCityReward(cityId, position, chosenLevel, choice, player);
    Settle();
    return GameActionResult.Ok;
  }

  /// <summary>Puts up what a player has just paid for.</summary>
  private BuildResult Raise(PlayerState player, Vector2I position, BuildingType type, Building building) {
    var index = Grid.GridPositionToIndex(position);
    var cityId = (uint)Grid[position].City;
    var population = Construction.PopulationOf(this, position, type);
    var bridge = type == BuildingType.Bridge ? Construction.BridgeDirectionAt(this, player.Id, position) : null;
    Grid.ModifyTile(position, (ref Tile t) => {
      if (type is BuildingType.Road or BuildingType.Bridge) t.Roads = true;
      if (bridge is { } direction) t.SetCustomData(new BridgeData { Direction = direction });
      if (building.TileBuilding != 0) t.Building = building.TileBuilding;
      if (building.ConsumesResource) t.Modifier = 0;
      if (building.Wonder != Wonder.None) t.Wonder = building.Wonder;
      if (type == BuildingType.Mycelium) Construction.Plant(ref t);
      if (type == BuildingType.Atoll && Construction.HasKelp(t)) t.Modifier = 0;
      // The spores stay in the ground, whatever happens to the fungi.
      if (type == BuildingType.Fungi) (t.Kind, t.Modifier) = (TileKind.Field, (int)FieldTileModifier.Crop);
    });
    if (building.TileBuilding != 0) _builtTurns[index] = Turn;
    if (GetOverlay(position) == TileOverlay.Spores) SetOverlay(position, TileOverlay.None);
    if (type == BuildingType.Algae) SetOverlay(position, TileOverlay.Algae);

    var levelsGained = population > 0 ? AddPopulation(cityId, population, player) : 0;
    FeedNeighbors(position, type, (city, owner, amount) => AddPopulation(city, amount, owner));
    if (building.IsTemple) player.Score.AddScore(ScoreType.TemplesBuilt);
    if (building.Wonder != Wonder.None) {
      player.MonumentsBuilt |= Monuments.Bit(building.Wonder);
      player.Score.AddScore(ScoreType.MonumentsBuilt);
    }
    return new BuildResult(GameActionResult.Ok, type is BuildingType.Road or BuildingType.Bridge ? 0 : cityId,
      population, levelsGained);
  }

  /// <summary>Tears a building down, and with it the people and the glory it brought.</summary>
  private void DestroyBuilding(PlayerState player, Vector2I position) {
    if (Construction.TypeAt(this, position) is not { } type || Buildings[type] is not { } building) return;
    var cityId = (uint)Grid[position].City;
    if (building.IsTemple) player.Score.AddScore(ScoreType.TempleLost(Construction.TempleLevel(this, position)));
    LosePopulation(cityId, Construction.PopulationOf(this, position, type));
    FeedNeighbors(position, type, (city, _, amount) => LosePopulation(city, amount));
    if (GetOverlay(position) == TileOverlay.Algae) SetOverlay(position, TileOverlay.None);
    Grid.ModifyTile(position, (ref Tile t) => {
      if (Construction.IsMycelium(t)) t.Modifier = 0;
      t.Building = 0;
    });
    _builtTurns[Grid.GridPositionToIndex(position)] = 0;
  }

  private CaptureResult ResolveCapture(PlayerState player, Vector2I position, uint cityId, CityData cityData) {
    var previousOwnerId = cityData.Owner;
    var levelBeforeCapture = (uint)cityData.Level;
    var wasVillage = cityData.Level == 0;
    if (this[previousOwnerId] is { } loser) SetTrade(loser, cityId, isOpen: false);

    foreach (var (index, troop) in Troops.Troops()) {
      if (troop.City == cityId) Troops.ModifyTroop(index, (ref TroopData data) => data.City = 0);
    }
    Cities.ModifyCity(cityId, (ref CityData city) => {
      city.Owner = player.Id;
      city.Capital = _capitalIdByPlayer.GetValueOrDefault(player.Id) == cityId;
      if (wasVillage) city.Level = 1;
      city.Troops = 0;
      city.Connected = false;
      city.PendingRewardLevel = 0;
    });
    _pendingRewardQueues.Remove(cityId);
    Grid.ModifyTile(position, (ref Tile t) => {
      t.Owner = player.Id;
      if (!wasVillage) return;
      t.Modifier = (int)VillageTileModifier.City;
      // Whoever founds a city builds it their own way, and gives it a name in their language.
      t.Biome = player.Tribe;
    });

    var claimedTiles = ClaimTerritory(position, cityId, player.Id);
    RevealAround(player, position, radius: 1);
    MoveIntoCity(position, cityId);
    SpendTurn(position);

    player.Score.AddScore(ScoreType.VillageConquered);
    for (var claimed = 0u; claimed < claimedTiles; claimed++) player.Score.AddScore(ScoreType.ClaimedTile);

    if (previousOwnerId != 0) TriggerHostileWar(player.Id, previousOwnerId);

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

  private uint ClaimTerritory(Vector2I position, uint cityId, int playerId, int radius = 1) {
    var claimedTiles = 0u;
    for (var dy = -radius; dy <= radius; dy++) {
      for (var dx = -radius; dx <= radius; dx++) {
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
    var levelBefore = 0;
    var levelAfter = 0;
    var levelsGained = 0u;
    Cities.ModifyCity(cityId, (ref CityData city) => {
      levelBefore = city.Level;
      var totalPopulation = city.Population + (int)amount;
      var level = city.Level;
      while (level < 31 && totalPopulation >= level + 1) {
        totalPopulation -= level + 1;
        level++;
        levelsGained++;
      }
      city.Level = level;
      city.Population = Math.Min(totalPopulation, 31);
      levelAfter = level;
    });
    if (levelsGained == 0) return 0;

    owner.Score.AddScore(ScoreType.CityLevelUp(levelsGained));
    for (var reachedLevel = levelBefore + 1; reachedLevel <= levelAfter; reachedLevel++) {
      EnqueueCityReward(cityId, Math.Min(reachedLevel, 5));
    }
    return levelsGained;
  }

  /// <summary>People leave when what fed them is gone; a city never shrinks below its level.</summary>
  private void LosePopulation(uint cityId, uint amount) {
    if (amount == 0 || cityId == 0) return;
    Cities.ModifyCity(cityId, (ref CityData city) => city.Population = Math.Max(0, city.Population - (int)amount));
  }

  private void EnqueueCityReward(uint cityId, int rewardTier) {
    if (Cities[cityId].PendingRewardLevel == 0) {
      Cities.ModifyCity(cityId, (ref CityData c) => c.PendingRewardLevel = rewardTier);
      return;
    }
    if (!_pendingRewardQueues.TryGetValue(cityId, out var queue)) {
      queue = new Queue<int>();
      _pendingRewardQueues[cityId] = queue;
    }
    queue.Enqueue(rewardTier);
  }

  private int PopPendingReward(uint cityId) {
    var current = Cities[cityId].PendingRewardLevel;
    var next = 0;
    if (_pendingRewardQueues.TryGetValue(cityId, out var queue) && queue.Count > 0) {
      next = queue.Dequeue();
      if (queue.Count == 0) _pendingRewardQueues.Remove(cityId);
    }
    Cities.ModifyCity(cityId, (ref CityData c) => c.PendingRewardLevel = next);
    return current;
  }

  private void AutoResolvePendingRewards(PlayerState player) {
    foreach (var cityId in CityIdsOf(player.Id)) {
      var cityPos = Grid.IndexToGridPosition(Cities.GetIndex(cityId));
      var guard = 0;
      while (Cities[cityId].PendingRewardLevel >= 2 && guard++ < 64) {
        var level = PopPendingReward(cityId);
        ApplyCityReward(cityId, cityPos, level, choice: 0u, player);
      }
    }
  }

  private void ApplyCityReward(uint cityId, Vector2I cityPos, int level, uint choice, PlayerState owner) {
    switch (level) {
      case 2:
        if (choice == 0) Cities.ModifyCity(cityId, (ref CityData c) => c.Forge = true);
        else RunExplorer(owner, cityPos);
        break;
      case 3:
        if (choice == 0) Cities.ModifyCity(cityId, (ref CityData c) => c.Wall = true);
        else owner.Stars += 5;
        break;
      case 4:
        if (choice == 0) {
          var claimed = ClaimTerritory(cityPos, cityId, owner.Id, radius: 2);
          RevealAround(owner, cityPos, radius: 2);
          for (var i = 0u; i < claimed; i++) owner.Score.AddScore(ScoreType.ClaimedTile);
        }
        else {
          AddPopulation(cityId, 3, owner);
        }
        break;
      default:
        if (choice == 0) {
          WelcomeSuperUnit(cityId, owner);
        }
        else {
          Cities.ModifyCity(cityId, (ref CityData c) => c.Parks = Math.Min(c.Parks + 1, 31));
          owner.Score.AddScore(ScoreType.ParkBuilt);
        }
        break;
    }
  }

  /// <summary>A super unit joins the city, and whoever is there makes room for it.</summary>
  private void WelcomeSuperUnit(uint cityId, PlayerState owner) {
    var position = Grid.IndexToGridPosition(Cities.GetIndex(cityId));
    PushAside(position, owner);
    SpawnSpent(owner, position, Troops.VariantFor(owner.Tribe, TroopType.Giant), cityId);
    ShapeSurroundings(owner, position);
    ApplyTentacles(owner, position);
  }

  private uint ResolveCapitalId(int playerId) {
    if (_capitalIdByPlayer.TryGetValue(playerId, out var recordedId) && recordedId != 0) {
      if (Cities[recordedId].Owner == playerId && Cities[recordedId].Capital) return recordedId;
      return 0;
    }
    foreach (var id in CityIdsOf(playerId)) {
      if (Cities[id].Capital) return id;
    }
    return 0;
  }

  /// <summary>Opens the trade with every city that has found a way to the capital, and stops it where the way is gone.</summary>
  private void UpdateTrade(PlayerState player) {
    var cities = CityIdsOf(player.Id).Where(id => !Cities[id].Capital).ToList();
    if (cities.Count == 0) return;
    var reached = TradeNetwork.Of(this, player.Id).Cities;
    foreach (var cityId in cities) SetTrade(player, cityId, reached.Contains(cityId));
  }

  /// <summary>Trade brings people to both ends, and without it they leave.</summary>
  private void SetTrade(PlayerState player, uint cityId, bool isOpen) {
    if (Cities[cityId].Connected == isOpen) return;
    Cities.ModifyCity(cityId, (ref CityData c) => c.Connected = isOpen);
    foreach (var end in (uint[])[cityId, ResolveCapitalId(player.Id)]) {
      if (end == 0) continue;
      if (isOpen) AddPopulation(end, 1, player);
      else LosePopulation(end, 1);
    }
  }

  /// <summary>Goes through the mills and forges around that work what a building produces.</summary>
  private void FeedNeighbors(Vector2I position, BuildingType type, Action<uint, PlayerState, uint> feed) {
    // Fungi and kelp go to the mill like any other crop.
    var product = type is BuildingType.Fungi or BuildingType.AquaFarm ? BuildingType.Farm : type;
    foreach (var neighbor in this.NeighborsOf(position)) {
      if (Construction.TypeAt(this, neighbor) is not { } worker || Buildings[worker] is not { } mill ||
          mill.AdjacentTo != product || mill.AdjacentPopulation == 0)
        continue;
      var cityId = (uint)Grid[neighbor].City;
      if (cityId != 0 && this[Cities[cityId].Owner] is { } owner) feed(cityId, owner, mill.AdjacentPopulation);
    }
  }

  private static BuildResult RejectedBuild(GameActionResult result) => new(result, 0, 0, 0);
  private static CaptureResult RejectedCapture(GameActionResult result) => new(result, 0, 0, 0, 0);
}

public readonly record struct BuildResult(GameActionResult Result, uint CityId, uint Population, uint LevelsGained);

public readonly record struct CaptureResult(GameActionResult Result, uint CityId, int PreviousOwner,
  int EliminatedPlayer, uint ClaimedTiles);
