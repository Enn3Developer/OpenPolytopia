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

  private static void LearnTech(PlayerState player, NodeTech node) {
    var wasRestless = !player.TechTree.Unlocks(TechIds.MEDITATION);
    player.TechTree.Research(node.Id);
    // The quiet turns before somebody knew about meditation don't count.
    if (wasRestless && player.TechTree.Unlocks(TechIds.MEDITATION)) player.PeacefulTurns = 0;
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
    var place = this.CheckOwnCity(playerId, position);
    if (place != GameActionResult.Ok) return place;

    var cityId = (uint)Grid[position].City;
    var city = Cities[cityId];
    if (city.PendingRewardLevel < CityGifts.FIRST_LEVEL || choice > 1) return GameActionResult.InvalidParameters;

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
    var isNectar = type == BuildingType.Fruit && Construction.HasNectar(this, position);
    Grid.ModifyTile(position, (ref Tile t) => {
      if (type is BuildingType.Road or BuildingType.Bridge) t.Roads = true;
      if (bridge is { } direction) t.SetCustomData(new BridgeData { Direction = direction });
      if (isNectar) SetNectar(ref t, false);
      else if (building.ConsumesResource) t.Modifier = 0;
      if (building.Wonder != Wonder.None) t.Wonder = building.Wonder;
      if (type == BuildingType.Atoll && Construction.HasKelp(t)) t.Modifier = 0;
      // The spores stay in the ground, whatever happens to the fungi.
      if (type == BuildingType.Fungi) (t.Kind, t.Modifier) = (TileKind.Field, (int)FieldTileModifier.Crop);
      if (building.TileBuilding != 0) Construction.Place(ref t, type, building);
    });
    if (building.TileBuilding != 0) _builtTurns[index] = Turn;
    if (GetOverlay(position) == TileOverlay.Spores) SetOverlay(position, TileOverlay.None);
    if (type == BuildingType.Algae) GrowAlgae(position);

    var levelsGained = population > 0 ? AddPopulation(cityId, population) : 0;
    FeedNeighbors(position, type, (city, amount) => AddPopulation(city, amount));
    if (building.Wonder != Wonder.None) player.MonumentsBuilt |= Monuments.Bit(building.Wonder);
    return new BuildResult(GameActionResult.Ok, type is BuildingType.Road or BuildingType.Bridge ? 0 : cityId,
      population, levelsGained);
  }

  /// <summary>Tears a building down, and with it the people and the glory it brought.</summary>
  private void DestroyBuilding(Vector2I position) {
    if (Construction.TypeAt(this, position) is not { } type) return;
    var cityId = (uint)Grid[position].City;
    LosePopulation(cityId, Construction.PopulationOf(this, position, type));
    FeedNeighbors(position, type, LosePopulation);
    Grid.ModifyTile(position, (ref Tile t) => Construction.Clear(ref t));
    _builtTurns[Grid.GridPositionToIndex(position)] = 0;
  }

  private CaptureResult ResolveCapture(PlayerState player, Vector2I position, uint cityId, CityData cityData) {
    var previousOwnerId = cityData.Owner;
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

    var claimedTiles = ClaimTerritory(position, cityId, player);
    var workshops = WorkshopsAround(cityId);
    TakeOverLand(cityId, player, TribeOf(previousOwnerId));
    foreach (var (workshop, before) in workshops) Rehire(workshop, before);
    RevealAround(player, position, radius: 1);
    MoveIntoCity(position, cityId);
    SpendTurn(position);

    if (previousOwnerId != 0) TriggerHostileWar(player.Id, previousOwnerId);

    var eliminatedPlayer = 0;
    // Whoever is out already, and only has left some cities behind, doesn't go out again.
    if (this[previousOwnerId] is { Alive: true } previousOwner && (OwnedCities(previousOwnerId) == 0 || (cityData.Capital && Settings.House.Has(HouseRules.Checkmate)))) {
      Eliminate(previousOwner);
      eliminatedPlayer = previousOwnerId;
    }

    return new CaptureResult(GameActionResult.Ok, cityId, previousOwnerId, eliminatedPlayer, claimedTiles);
  }

  /// <summary>The mills and forges on the land of a city and right behind its borders, with the people that they feed now.</summary>
  private List<(Vector2I Workshop, uint People)> WorkshopsAround(uint cityId) {
    var workshops = new List<(Vector2I, uint)>();
    for (var index = 0u; index < Grid.Size * Grid.Size; index++) {
      var position = Grid.IndexToGridPosition(index);
      if (Construction.TypeAt(this, position) is not { } type || Buildings[type] is not { AdjacentTo: not null }) continue;
      if (Grid[index].City == (int)cityId || this.NeighborsOf(position).Any(next => Grid[next].City == (int)cityId))
        workshops.Add((position, Construction.PopulationOf(this, position, type)));
    }
    return workshops;
  }

  /// <summary>Counts again who works for a mill or a forge now that some land has changed hands, and tells its city.</summary>
  private void Rehire(Vector2I workshop, uint before) {
    if (Construction.TypeAt(this, workshop) is not { } type) return;
    var now = Construction.PopulationOf(this, workshop, type);
    var cityId = (uint)Grid[workshop].City;
    if (cityId == 0 || Cities[cityId].Owner == 0) return;
    if (now > before) AddPopulation(cityId, now - before);
    else LosePopulation(cityId, before - now);
  }

  /// <summary>
  /// All the land of a city goes with it, however far its borders have got by now, and nobody owns what they can't see. It freezes under
  /// Polaris, and without them there is nobody left to keep it frozen; the ice on the water stays until somebody breaks it.
  /// </summary>
  private void TakeOverLand(uint cityId, PlayerState player, TribeType before) {
    for (var index = 0u; index < Grid.Size * Grid.Size; index++) {
      if (Grid[index].City != (int)cityId) continue;
      Grid.ModifyTile(index, (ref Tile t) => t.Owner = player.Id);
      RevealAround(player, Grid.IndexToGridPosition(index), radius: 0);
      if (player.Tribe.BringsFrost()) Freeze(Grid.IndexToGridPosition(index), player.Tribe);
      else if (before.BringsFrost() && Grid[index] is { Kind: not TileKind.Village } tile && tile.Biome.BringsFrost())
        Grid.ModifyTile(index, (ref Tile t) => t.Biome = player.Tribe);
      if (player.Tribe.GrowsFungi()) TakeOverFarm(index);
    }
  }

  /// <summary>What was a farm goes on as fungi. They are as tall as the people that the farm has already brought: those don't come twice.</summary>
  private void TakeOverFarm(uint index) {
    if (Grid[index] is not { Kind: TileKind.Field, Building: (int)FieldTileBuilding.Farm } tile || tile.GetCustomData<SiteData>() is not { Level: 0 } site) return;
    site.Level = Buildings[BuildingType.Farm]?.Population ?? 1;
    Grid.ModifyTile(index, (ref Tile t) => t.SetCustomData(site));
  }

  /// <summary>Draws the borders of a city around everything that nobody has claimed yet. Wherever Polaris settle, it freezes.</summary>
  private uint ClaimTerritory(Vector2I position, uint cityId, PlayerState player, int radius = 1) {
    var claimedTiles = 0u;
    for (var dy = -radius; dy <= radius; dy++) {
      for (var dx = -radius; dx <= radius; dx++) {
        var neighbor = position + new Vector2I(dx, dy);
        if (!IsInside(neighbor) || Grid[neighbor] is not { Owner: 0, City: 0, Kind: not TileKind.Village }) continue;
        Grid.ModifyTile(neighbor, (ref Tile t) => (t.Owner, t.City) = (player.Id, (int)cityId));
        if (player.Tribe.BringsFrost()) Freeze(neighbor, player.Tribe);
        claimedTiles++;
      }
    }
    return claimedTiles;
  }

  private uint AddPopulation(uint cityId, uint amount) {
    if (amount == 0) return 0;
    var levelBefore = 0;
    var levelAfter = 0;
    var levelsGained = 0u;
    Cities.ModifyCity(cityId, (ref CityData city) => {
      levelBefore = city.Level;
      var totalPopulation = city.Population + (int)amount;
      var level = city.Level;
      while (level < CityData.MOST && totalPopulation >= level + 1) {
        totalPopulation -= level + 1;
        level++;
        levelsGained++;
      }
      city.Level = level;
      city.Population = totalPopulation;
      levelAfter = level;
    });
    if (levelsGained == 0) return 0;

    for (var reachedLevel = levelBefore + 1; reachedLevel <= levelAfter; reachedLevel++) {
      EnqueueCityReward(cityId, Math.Min(reachedLevel, CityGifts.LAST_LEVEL));
    }
    return levelsGained;
  }

  /// <summary>People leave when what fed them is gone. The city keeps its level, and owes the ones that it doesn't have.</summary>
  private void LosePopulation(uint cityId, uint amount) {
    if (amount == 0 || cityId == 0) return;
    Cities.ModifyCity(cityId, (ref CityData city) => city.Population -= (int)amount);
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
      while (Cities[cityId].PendingRewardLevel >= CityGifts.FIRST_LEVEL && guard++ < 64) {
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
        else owner.Stars += CityGifts.COINS;
        break;
      case 4:
        if (choice == 0) {
          ClaimTerritory(cityPos, cityId, owner, CityGifts.BORDERS);
          RevealAround(owner, cityPos, CityGifts.BORDERS);
        }
        else {
          AddPopulation(cityId, CityGifts.PEOPLE);
        }
        break;
      default:
        if (choice == 0) {
          WelcomeSuperUnit(cityId, owner);
        }
        else {
          Cities.ModifyCity(cityId, (ref CityData c) => c.Parks++);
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
    var reached = TradeNetwork.CitiesOf(this, player.Id);
    foreach (var cityId in cities) SetTrade(player, cityId, reached.Contains(cityId));
  }

  /// <summary>Trade brings people to both ends, and without it they leave.</summary>
  private void SetTrade(PlayerState player, uint cityId, bool isOpen) {
    if (Cities[cityId].Connected == isOpen) return;
    Cities.ModifyCity(cityId, (ref CityData c) => c.Connected = isOpen);
    foreach (var end in (uint[])[cityId, ResolveCapitalId(player.Id)]) {
      if (end == 0) continue;
      if (isOpen) AddPopulation(end, 1);
      else LosePopulation(end, 1);
    }
  }

  /// <summary>Goes through the mills and forges around that work what a building produces.</summary>
  private void FeedNeighbors(Vector2I position, BuildingType type, Action<uint, uint> feed) {
    var product = Construction.ProductOf(type);
    foreach (var neighbor in this.NeighborsOf(position)) {
      if (Construction.TypeAt(this, neighbor) is not { } worker || Buildings[worker] is not { } mill ||
          mill.AdjacentTo != product || mill.AdjacentPopulation == 0 || !Construction.WorkTogether(this, position, neighbor))
        continue;
      var cityId = (uint)Grid[neighbor].City;
      if (cityId != 0 && Cities[cityId].Owner != 0) feed(cityId, mill.AdjacentPopulation);
    }
  }

  private static BuildResult RejectedBuild(GameActionResult result) => new(result, 0, 0, 0);
  private static CaptureResult RejectedCapture(GameActionResult result) => new(result, 0, 0, 0, 0);
}

public readonly record struct BuildResult(GameActionResult Result, uint CityId, uint Population, uint LevelsGained);

public readonly record struct CaptureResult(GameActionResult Result, uint CityId, int PreviousOwner,
  int EliminatedPlayer, uint ClaimedTiles);
