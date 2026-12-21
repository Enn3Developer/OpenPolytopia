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
    if (techId == TroopMovement.SAILING) UpdateCityConnections(player);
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
    if (troop.Moved || troop.Attacked || GetTroopStatus(position).HasFlag(TroopStatusFlags.Frozen))
      return RejectedCapture(GameActionResult.TroopAlreadyActed);

    var tile = Grid[position];
    if (tile.Kind != TileKind.Village || tile.City == 0)
      return RejectedCapture(GameActionResult.NotACaptureTarget);

    var cityId = (uint)tile.City;
    var cityData = Cities[cityId];
    if (cityData.Owner == playerId) return RejectedCapture(GameActionResult.NotACaptureTarget);
    if (cityData.Owner != 0 && (AreAllies(playerId, cityData.Owner) || IsAttackLocked(playerId, cityData.Owner)))
      return RejectedCapture(GameActionResult.DiplomacyBlocked);

    return ResolveCapture(player, position, cityId, cityData);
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
    return GameActionResult.Ok;
  }

  public GameActionResult PerformTileAction(int playerId, Vector2I position, TileActionKind action) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return turnResult;
    if (!IsInside(position)) return GameActionResult.InvalidPosition;

    switch (action) {
      case TileActionKind.Disband: {
        if (!player.TechTree.HasResearched("free_spirit")) return GameActionResult.TechLocked;
        var troop = Troops[position];
        if (!troop.IsValid()) return GameActionResult.NoTroop;
        if (troop.Player != (uint)playerId) return GameActionResult.NotTroopOwner;
        if (troop.Moved || troop.Attacked || GetTroopStatus(position).HasFlag(TroopStatusFlags.Frozen))
          return GameActionResult.TroopAlreadyActed;

        var refund = (int)(Troops[troop.Type].Cost / 2);
        KillTroop(Grid.GridPositionToIndex(position));
        player.Stars += refund;
        return GameActionResult.Ok;
      }
      case TileActionKind.GrowForest: {
        if (!player.TechTree.HasResearched("spiritualism")) return GameActionResult.TechLocked;
        var tile = Grid[position];
        if (tile.Owner != player.Id) return GameActionResult.TileNotOwned;
        if (tile.Kind != TileKind.Field || tile.Building != 0 || tile.Modifier != 0 || tile.Ruin)
          return GameActionResult.WrongTile;
        if (player.Stars < 5) return GameActionResult.NotEnoughStars;

        player.Stars -= 5;
        Grid.ModifyTile(position, (ref Tile t) => t.Kind = TileKind.Forest);
        return GameActionResult.Ok;
      }
      case TileActionKind.BurnForest: {
        if (!player.TechTree.HasResearched(TroopMovement.CHIVALRY)) return GameActionResult.TechLocked;
        var tile = Grid[position];
        if (tile.Owner != player.Id) return GameActionResult.TileNotOwned;
        if (tile.Kind != TileKind.Forest || tile.Building != 0 || tile.Ruin)
          return GameActionResult.WrongTile;
        if (player.Stars < 5) return GameActionResult.NotEnoughStars;

        player.Stars -= 5;
        Grid.ModifyTile(position, (ref Tile t) => {
          t.Kind = TileKind.Field;
          t.Modifier = (int)FieldTileModifier.Crop;
        });
        return GameActionResult.Ok;
      }
      case TileActionKind.DestroyBuilding: {
        if (!player.TechTree.HasResearched("construction")) return GameActionResult.TechLocked;
        var tile = Grid[position];
        if (tile.Owner != player.Id) return GameActionResult.TileNotOwned;
        if (tile.Building == 0 || tile.Wonder != Wonder.None || tile.Kind == TileKind.Village)
          return GameActionResult.WrongTile;

        var tileIndex = Grid.GridPositionToIndex(position);
        _iceBankTiles.Remove(tileIndex);
        _outpostTiles.Remove(tileIndex);
        _fungiTiles.Remove(tileIndex);
        if (tile.Kind is TileKind.Water or TileKind.Ocean && GetOverlay(position) == TileOverlay.Algae)
          SetOverlay(position, TileOverlay.None);
        Grid.ModifyTile(position, (ref Tile t) => t.Building = 0);
        return GameActionResult.Ok;
      }
      case TileActionKind.BreakIce: {
        if (player.Tribe == TribeType.Polaris) return GameActionResult.InvalidParameters;
        if (GetOverlay(position) != TileOverlay.Ice) return GameActionResult.WrongTile;

        Vector2I? actorPos = null;
        var sawFriendly = false;
        var candidates = new List<Vector2I> { position };
        candidates.AddRange(Neighbors(position));
        foreach (var candidate in candidates) {
          var t = Troops[candidate];
          if (!t.IsValid() || t.Player != (uint)playerId) continue;
          sawFriendly = true;
          if (!t.Moved && !t.Attacked && !GetTroopStatus(candidate).HasFlag(TroopStatusFlags.Frozen)) {
            actorPos = candidate;
            break;
          }
        }

        if (actorPos == null)
          return sawFriendly ? GameActionResult.TroopAlreadyActed : GameActionResult.NoTroop;

        var idx = Grid.GridPositionToIndex(position);
        SetOverlay(position, TileOverlay.None);
        if (_outpostTiles.Remove(idx) | _iceBankTiles.Remove(idx))
          Grid.ModifyTile(position, (ref Tile t) => t.Building = 0);

        Troops.ModifyTroop(actorPos.Value, (ref TroopData data) => {
          data.Moved = true;
          data.Attacked = true;
        });
        return GameActionResult.Ok;
      }
      case TileActionKind.Explode: {
        var troop = Troops[position];
        if (!troop.IsValid()) return GameActionResult.NoTroop;
        if (troop.Player != (uint)playerId) return GameActionResult.NotTroopOwner;
        if (troop.Attacked || GetTroopStatus(position).HasFlag(TroopStatusFlags.Frozen))
          return GameActionResult.TroopAlreadyActed;
        var troopDef = Troops[troop.Type];
        if (!troopDef.Skills.HasSkill(Skill.Explode)) return GameActionResult.CannotAttack;

        var effectiveAttack = troopDef.Attack + (GetTroopStatus(position).HasFlag(TroopStatusFlags.Boosted) ? 0.5f : 0f);
        var hp = troop.Hp;
        var maxHp = MaxHpOf(troop);
        KillTroop(Grid.GridPositionToIndex(position));

        foreach (var neighbor in Neighbors(position)) {
          var other = Troops[neighbor];
          if (!other.IsValid() || other.Player == (uint)playerId ||
              AreAllies(playerId, (int)other.Player) || IsAttackLocked(playerId, (int)other.Player))
            continue;

          TriggerHostileWar(playerId, (int)other.Player);
          var otherDef = Troops[other.Type];
          DamageCalculator.ComputeMeleeDamage(effectiveAttack, hp, maxHp, otherDef.Defense, other.Hp, MaxHpOf(other),
            out var fullDamage, out _, DefenseBonus(neighbor, other, otherDef));
          var explodeDamage = fullDamage == 0 ? 0u : Math.Max(1u, fullDamage / 2);
          var neighborIdx = Grid.GridPositionToIndex(neighbor);
          if (explodeDamage >= other.Hp) {
            KillTroop(neighborIdx);
          }
          else {
            Troops.ModifyTroop(neighborIdx, (ref TroopData data) => data.Hp -= explodeDamage);
            _troopStatuses[neighborIdx] |= (byte)TroopStatusFlags.Poisoned;
          }
        }

        var tileKind = Grid[position].Kind;
        if (tileKind is TileKind.Water or TileKind.Ocean) {
          SetOverlay(position, TileOverlay.Algae);
          UpdateCityConnections(player);
        }
        else if (tileKind is TileKind.Field or TileKind.Forest or TileKind.Mountain) {
          SetOverlay(position, TileOverlay.Spores);
        }

        return GameActionResult.Ok;
      }
      default:
        return GameActionResult.InvalidParameters;
    }
  }

  private BuildResult BuildRoad(PlayerState player, Vector2I position, Building road) {
    var tile = Grid[position];
    if ((tile.Kind != TileKind.Field && tile.Kind != TileKind.Forest) || tile.Roads)
      return RejectedBuild(GameActionResult.WrongTile);
    if (tile.Owner != player.Id && tile.Owner != 0) return RejectedBuild(GameActionResult.TileNotOwned);
    if (road.RequiredTech != null && !HasRequiredTech(player, road.RequiredTech))
      return RejectedBuild(GameActionResult.TechLocked);
    if (player.Stars < (int)road.Cost) return RejectedBuild(GameActionResult.NotEnoughStars);

    player.Stars -= (int)road.Cost;
    Grid.ModifyTile(position, (ref Tile t) => t.Roads = true);
    UpdateCityConnections(player);
    return new BuildResult(GameActionResult.Ok, 0, 0, 0);
  }

  private BuildResult BuildStructure(PlayerState player, Vector2I position, BuildingType type, Building building) {
    var tile = Grid[position];
    var overlay = GetOverlay(position);
    var kindMatches = type switch {
      BuildingType.WaterTemple => tile.Kind is TileKind.Water or TileKind.Ocean,
      BuildingType.Outpost => tile.Kind is TileKind.Water or TileKind.Ocean && overlay == TileOverlay.Ice,
      BuildingType.Algae => tile.Kind is TileKind.Water or TileKind.Ocean &&
                            overlay is not (TileOverlay.Ice or TileOverlay.Algae),
      BuildingType.IceBank => tile.Kind == building.Kind ||
                              (tile.Kind is TileKind.Water or TileKind.Ocean && overlay == TileOverlay.Ice),
      _ => tile.Kind == building.Kind,
    };
    if (!kindMatches) return RejectedBuild(GameActionResult.WrongTile);
    if (tile.Owner != player.Id) return RejectedBuild(GameActionResult.TileNotOwned);
    if (tile.City == 0 || Cities[(uint)tile.City].Owner != player.Id)
      return RejectedBuild(GameActionResult.TileNotInCity);
    if (tile.Building != 0) return RejectedBuild(GameActionResult.TileOccupied);

    if (type == BuildingType.Fungi) {
      if (overlay != TileOverlay.Spores && tile.Modifier != (int)FieldTileModifier.Crop)
        return RejectedBuild(GameActionResult.MissingResource);
    }
    else if (building.RequiresResource != ResourceType.None &&
             (!BuildingManager.TryGetResourceTile(building.RequiresResource, out _, out var resourceModifier) ||
              tile.Modifier != resourceModifier)) {
      return RejectedBuild(GameActionResult.MissingResource);
    }

    var requiredTech = type == BuildingType.Sanctuary ? TroopMovement.SANCTUARY : building.RequiredTech;
    if (requiredTech != null && !HasRequiredTech(player, requiredTech))
      return RejectedBuild(GameActionResult.TechLocked);

    var cityId = (uint)tile.City;
    if (type == BuildingType.IceBank && HasIceBank(player.Id))
      return RejectedBuild(GameActionResult.BuildingAlreadyInCity);
    if (building.UniquePerCity && building.TileBuilding != 0 && CityHasBuilding(cityId, tile.Kind, building.TileBuilding))
      return RejectedBuild(GameActionResult.BuildingAlreadyInCity);
    if (player.Stars < (int)building.Cost) return RejectedBuild(GameActionResult.NotEnoughStars);

    player.Stars -= (int)building.Cost;
    Grid.ModifyTile(position, (ref Tile t) => {
      if (building.TileBuilding != 0) t.Building = building.TileBuilding;
      if (building.ConsumesResource) t.Modifier = 0;
    });

    var idx = Grid.GridPositionToIndex(position);
    if (type == BuildingType.IceBank) _iceBankTiles.Add(idx);
    if (type == BuildingType.Outpost) _outpostTiles.Add(idx);
    if (type == BuildingType.Fungi) {
      _fungiTiles.Add(idx);
      if (overlay == TileOverlay.Spores) SetOverlay(position, TileOverlay.None);
    }
    if (type == BuildingType.Algae) SetOverlay(position, TileOverlay.Algae);

    var population = building.Population + (building.AdjacentPopulation * (uint)CountAdjacentMatching(position, building.AdjacentTo));
    var levelsGained = AddPopulation(cityId, population, player);
    FeedAdjacentCities(position, type);
    if (type is BuildingType.Port or BuildingType.Outpost or BuildingType.Algae) UpdateCityConnections(player);
    if (type is BuildingType.Market or BuildingType.Sanctuary)
      Cities.ModifyCity(cityId, (ref CityData c) => c.Parks = Math.Min(c.Parks + 1, 31));
    if (building.IsTemple) player.Score.AddScore(ScoreType.TemplesBuilt);

    return new BuildResult(GameActionResult.Ok, cityId, population, levelsGained);
  }

  private CaptureResult ResolveCapture(PlayerState player, Vector2I position, uint cityId, CityData cityData) {
    var previousOwnerId = cityData.Owner;
    var levelBeforeCapture = (uint)cityData.Level;
    var wasVillage = cityData.Level == 0;

    Cities.ModifyCity(cityId, (ref CityData city) => {
      city.Owner = player.Id;
      city.Capital = false;
      if (wasVillage) city.Level = 1;
      city.Troops = 0;
      city.Connected = false;
      city.PendingRewardLevel = 0;
    });
    _pendingRewardQueues.Remove(cityId);
    Grid.ModifyTile(position, (ref Tile t) => {
      t.Owner = player.Id;
      if (wasVillage) t.Modifier = (int)VillageTileModifier.City;
    });

    var claimedTiles = ClaimTerritory(position, cityId, player.Id);
    RevealAround(player, position, radius: 1);
    Troops.ModifyTroop(position, (ref TroopData data) => {
      data.Moved = true;
      data.Attacked = true;
    });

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

    if (!Over) UpdateCityConnections(player);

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
          GrantSuperUnitReward(cityId, owner);
        }
        else {
          Cities.ModifyCity(cityId, (ref CityData c) => c.Parks = Math.Min(c.Parks + 1, 31));
          owner.Score.AddScore(ScoreType.ParkBuilt);
        }
        break;
    }
  }

  private void RunExplorer(PlayerState player, Vector2I start) {
    var canClimb = player.TechTree.HasResearched(TechIds.CLIMBING);
    var canSail = player.TechTree.HasResearched(TroopMovement.SAILING);
    var canNavigate = player.TechTree.HasResearched(TroopMovement.NAVIGATION);

    RevealAround(player, start, Grid[start].Kind == TileKind.Mountain ? 2 : 1);
    var current = start;
    var visited = new HashSet<Vector2I> { start };

    for (var step = 0; step < 15; step++) {
      var found = false;
      var bestNext = default(Vector2I);
      var bestUnexplored = -1;
      var bestUnvisited = false;
      var bestDistanceSquared = -1;

      foreach (var next in Neighbors(current)) {
        var nextTile = Grid[next];
        if (!CanExplorerEnter(nextTile, GetOverlay(next), canClimb, canSail, canNavigate)) continue;

        var radius = nextTile.Kind == TileKind.Mountain ? 2 : 1;
        var unexplored = CountUnexploredAround(player, next, radius);
        var isUnvisited = !visited.Contains(next);
        var distanceSquared = (next - start).LengthSquared();

        var isBetter = !found ||
                       unexplored > bestUnexplored ||
                       (unexplored == bestUnexplored && isUnvisited && !bestUnvisited) ||
                       (unexplored == bestUnexplored && isUnvisited == bestUnvisited &&
                        distanceSquared > bestDistanceSquared) ||
                       (unexplored == bestUnexplored && isUnvisited == bestUnvisited &&
                        distanceSquared == bestDistanceSquared &&
                        (next.Y < bestNext.Y || (next.Y == bestNext.Y && next.X < bestNext.X)));
        if (!isBetter) continue;

        found = true;
        bestNext = next;
        bestUnexplored = unexplored;
        bestUnvisited = isUnvisited;
        bestDistanceSquared = distanceSquared;
      }

      if (!found) break;
      current = bestNext;
      visited.Add(current);
      RevealAround(player, current, Grid[current].Kind == TileKind.Mountain ? 2 : 1);
    }
  }

  private int CountUnexploredAround(PlayerState player, Vector2I center, int radius) {
    var count = 0;
    for (var dy = -radius; dy <= radius; dy++) {
      for (var dx = -radius; dx <= radius; dx++) {
        var pos = center + new Vector2I(dx, dy);
        if (IsInside(pos) && !player.ExploredTiles.Contains(Grid.GridPositionToIndex(pos))) count++;
      }
    }
    return count;
  }

  private static bool CanExplorerEnter(Tile tile, TileOverlay overlay, bool canClimb, bool canSail, bool canNavigate) =>
    tile.Kind switch {
      TileKind.Field or TileKind.Forest or TileKind.Village => true,
      TileKind.Mountain => canClimb,
      TileKind.Water => canSail || tile.Roads || overlay is TileOverlay.Ice or TileOverlay.Algae,
      TileKind.Ocean => canNavigate || overlay is TileOverlay.Ice or TileOverlay.Algae,
      _ => false,
    };

  private void GrantSuperUnitReward(uint cityId, PlayerState owner) {
    var superUnit = owner.Tribe switch {
      TribeType.Polaris => TroopType.Gaami,
      TribeType.Aquarion => TroopType.Crab,
      TribeType.Cymanti => TroopType.Centipede,
      _ => TroopType.Giant,
    };
    if (!Troops.IsRegistered(superUnit)) superUnit = TroopType.Giant;

    var cityPos = Grid.IndexToGridPosition(Cities.GetIndex(cityId));
    if (Troops[cityPos].IsValid()) {
      var existing = Troops[cityPos];
      var existingDef = Troops[existing.Type];
      var existingOwner = this[(int)existing.Player];
      var canClimb = existingOwner?.TechTree.HasResearched(TechIds.CLIMBING) ?? false;
      var canNavigate = existingOwner?.TechTree.HasResearched(TroopMovement.NAVIGATION) ?? false;
      var isNaval = existingDef.Skills.HasSkill(Skill.Water);
      foreach (var neighbor in Neighbors(cityPos)) {
        if (Troops[neighbor].IsValid()) continue;
        var neighborTile = Grid[neighbor];
        var neighborOverlay = GetOverlay(neighbor);
        var canPush = isNaval
          ? existingDef.Skills.CanEnter(neighborTile, canClimb, canNavigate, neighborOverlay)
          : TroopMovement.IsLandTile(neighborTile, canClimb) ||
            neighborOverlay is TileOverlay.Ice or TileOverlay.Algae;
        if (!canPush) continue;
        var wasMoved = existing.Moved;
        var fromIdx = Grid.GridPositionToIndex(cityPos);
        var toIdx = Grid.GridPositionToIndex(neighbor);
        Troops.MoveTroop(cityPos, neighbor);
        MoveTroopAuxState(cityPos, neighbor);
        RelocateTroopInCentipedeChains(fromIdx, toIdx);
        Troops.ModifyTroop(neighbor, (ref TroopData data) => data.Moved = wasMoved);
        break;
      }
    }

    if (!Troops[cityPos].IsValid() && Troops.IsRegistered(superUnit)) {
      Troops.SpawnTroop(cityPos, (uint)owner.Id, cityId, superUnit);
      Troops.ModifyTroop(cityPos, (ref TroopData data) => {
        data.Moved = true;
        data.Attacked = true;
      });
      Cities.ModifyCity(cityId, (ref CityData c) => c.Troops = Math.Min(c.Troops + 1, 31));
      owner.Score.AddScore(ScoreType.TroopSpawned(1, Troops[superUnit].Cost));
      if (Troops[superUnit].Skills.HasSkill(Skill.AutoFreeze)) ApplyAutoFreeze(owner, cityPos);
      if (superUnit == TroopType.Crab && TroopMovement.IsGround(Grid[cityPos]))
        SetOverlay(cityPos, TileOverlay.Flooded);
    }
    else {
      Cities.ModifyCity(cityId, (ref CityData c) => c.Parks = Math.Min(c.Parks + 1, 31));
      owner.Stars += 5;
    }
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

  private void UpdateCityConnections(PlayerState player) {
    var capitalId = ResolveCapitalId(player.Id);
    if (capitalId == 0) return;

    var capitalPos = Grid.IndexToGridPosition(Cities.GetIndex(capitalId));
    var hasSailing = player.TechTree.HasResearched(TroopMovement.SAILING);
    var visited = new HashSet<Vector2I> { capitalPos };
    var queue = new Queue<Vector2I>([capitalPos]);
    var reachedSet = new HashSet<uint>();
    var reachedCities = new List<uint>();

    while (queue.TryDequeue(out var current)) {
      var currentIndex = Grid.GridPositionToIndex(current);
      var currentTile = Grid[currentIndex];
      var currentOverlay = GetOverlay(currentIndex);
      if (currentTile.Kind == TileKind.Village && currentTile.City != 0 && Cities[(uint)currentTile.City].Owner == player.Id) {
        var foundCityId = (uint)currentTile.City;
        if (reachedSet.Add(foundCityId)) reachedCities.Add(foundCityId);
        for (var index = 0u; index < Grid.Size * Grid.Size; index++) {
          var t = Grid[index];
          if (t.City != currentTile.City) continue;
          if ((hasSailing && TroopMovement.IsFriendlyPort(t, (uint)player.Id)) ||
              IsFriendlyOutpost(index, t, player.Id)) {
            var connectorPos = Grid.IndexToGridPosition(index);
            if (visited.Add(connectorPos)) queue.Enqueue(connectorPos);
          }
        }
      }

      var isFriendlyPort = TroopMovement.IsFriendlyPort(currentTile, (uint)player.Id);
      var isFriendlyOutpost = IsFriendlyOutpost(currentIndex, currentTile, player.Id);
      var isCurrentAlgae = player.Tribe == TribeType.Cymanti && currentOverlay == TileOverlay.Algae &&
                           (currentTile.Owner == 0 || currentTile.Owner == player.Id);
      var isCurrentIce = currentOverlay == TileOverlay.Ice && (currentTile.Owner == 0 || currentTile.Owner == player.Id);
      var isRoadNode = IsRoadNode(currentTile, player.Id) || isCurrentAlgae;
      if ((isFriendlyPort || isFriendlyOutpost) && currentTile.City != 0 &&
          Cities[(uint)currentTile.City].Owner == player.Id) {
        var cityCenter = Grid.IndexToGridPosition(Cities.GetIndex((uint)currentTile.City));
        if (visited.Add(cityCenter)) queue.Enqueue(cityCenter);
      }

      foreach (var next in Neighbors(current)) {
        if (visited.Contains(next)) continue;
        var nextIndex = Grid.GridPositionToIndex(next);
        var nextTile = Grid[nextIndex];
        var nextOverlay = GetOverlay(nextIndex);
        var nextIsAlgae = player.Tribe == TribeType.Cymanti && nextOverlay == TileOverlay.Algae &&
                          (nextTile.Owner == 0 || nextTile.Owner == player.Id);
        var nextIsIce = nextOverlay == TileOverlay.Ice && (nextTile.Owner == 0 || nextTile.Owner == player.Id);
        var nextIsRoad = IsRoadNode(nextTile, player.Id) || nextIsAlgae;
        var nextIsPort = TroopMovement.IsFriendlyPort(nextTile, (uint)player.Id);
        var nextIsOutpost = IsFriendlyOutpost(nextIndex, nextTile, player.Id);
        var nextIsWater = nextTile.Kind is TileKind.Water or TileKind.Ocean &&
                          (nextTile.Owner == 0 || nextTile.Owner == player.Id);

        var canStep = isRoadNode
          ? nextIsRoad || nextIsPort || nextIsOutpost
          : isFriendlyOutpost
            ? nextIsRoad || nextIsPort || nextIsOutpost || nextIsIce
            : isCurrentIce
              ? nextIsIce || nextIsOutpost
              : isFriendlyPort
                ? nextIsRoad || nextIsPort || nextIsOutpost || (hasSailing && nextIsWater)
                : nextIsPort || (hasSailing && nextIsWater) || (nextIsOutpost && nextIsIce);
        if (canStep && visited.Add(next)) queue.Enqueue(next);
      }
    }

    foreach (var cityId in reachedCities) {
      if (cityId == capitalId || Cities[cityId].Connected) continue;
      Cities.ModifyCity(cityId, (ref CityData c) => c.Connected = true);
      AddPopulation(cityId, 1, player);
      AddPopulation(capitalId, 1, player);
    }
  }

  private bool IsFriendlyOutpost(uint index, Tile tile, int playerId) =>
    tile.Owner == playerId &&
    (_outpostTiles.Contains(index) ||
     (tile.Kind is TileKind.Water or TileKind.Ocean && tile.Building == (int)WaterTileBuilding.Outpost));

  private static bool IsRoadNode(Tile tile, int playerId) =>
    (tile.Owner == playerId || tile.Owner == 0) && TroopMovement.IsRoad(tile);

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

  private static bool HasRequiredTech(PlayerState player, string requiredTech) => requiredTech switch {
    _ when player.TechTree.HasResearched(requiredTech) => true,
    TroopMovement.HUNTING => player.TechTree.HasResearched(TroopMovement.FOREST_MAGIC),
    TroopMovement.FORESTRY => player.TechTree.HasResearched(TroopMovement.SANCTUARY),
    TroopMovement.CHIVALRY => player.TechTree.HasResearched(TroopMovement.DRAGON_TAMING),
    "organization" => player.TechTree.HasResearched("mycelium"),
    "fishing" => player.TechTree.HasResearched("frostwork"),
    _ => false,
  };

  private static BuildResult RejectedBuild(GameActionResult result) => new(result, 0, 0, 0);
  private static CaptureResult RejectedCapture(GameActionResult result) => new(result, 0, 0, 0, 0);
}

public enum TileActionKind : uint {
  Disband = 0,
  GrowForest = 1,
  BurnForest = 2,
  DestroyBuilding = 3,
  BreakIce = 4,
  Explode = 5,
}

public readonly record struct BuildResult(GameActionResult Result, uint CityId, uint Population, uint LevelsGained);

public readonly record struct CaptureResult(GameActionResult Result, uint CityId, int PreviousOwner,
  int EliminatedPlayer, uint ClaimedTiles);
