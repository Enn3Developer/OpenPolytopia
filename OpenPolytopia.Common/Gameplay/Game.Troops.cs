namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>Movement, combat, and training actions.</summary>
public partial class Game {
  private static readonly Vector2I[] _clockwiseFromNorth = [
    new(0, -1), new(1, -1), new(1, 0), new(1, 1),
    new(0, 1), new(-1, 1), new(-1, 0), new(-1, -1),
  ];

  public GameActionResult MoveTroop(int playerId, Vector2I from, Vector2I to) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return turnResult;
    if (!IsInside(from) || !IsInside(to)) return GameActionResult.InvalidPosition;

    var troop = Troops[from];
    if (!troop.IsValid()) return GameActionResult.NoTroop;
    if (troop.Player != (uint)playerId) return GameActionResult.NotTroopOwner;
    if (troop.Moved || GetTroopStatus(from).HasFlag(TroopStatusFlags.Frozen))
      return GameActionResult.TroopAlreadyMoved;

    var troopDef = Troops[troop.Type];
    if (troop.Attacked && !troopDef.Skills.HasSkill(Skill.Escape))
      return GameActionResult.TroopAlreadyAttacked;

    var canClimb = player.TechTree.HasResearched(TechIds.CLIMBING);
    var canNavigate = player.TechTree.HasResearched(TroopMovement.NAVIGATION);
    if (!new TroopMovement(Troops, Grid).ReachableTiles(from, canClimb, canNavigate, canEmbark: true, canDisembark: true,
          areAllies: (a, b) => AreAllies((int)a, (int)b), tileOverlays: _tileOverlays, troopStatuses: _troopStatuses,
          tribeOfPlayer: id => this[(int)id]?.Tribe ?? TribeType.Imperius).Contains(to))
      return GameActionResult.Unreachable;

    var originalType = troop.Type;
    var oldHp = troop.Hp;
    var oldMaxHp = MaxHpOf(troop);
    Troops.MoveTroop(from, to);
    MoveTroopAuxState(from, to);
    if (originalType == TroopType.Centipede) MoveCentipedeChain(from, to, player);
    else if (originalType == TroopType.Segment) DetachSegment(Grid.GridPositionToIndex(from));

    var targetTile = Grid[to];
    var isNaval = troopDef.Skills.HasSkill(Skill.Water);
    var isFlying = troopDef.Skills.HasSkill(Skill.Fly);
    var isAmphibious = troopDef.Skills.HasSkill(Skill.Amphibious);
    if (!isNaval && !isFlying && !isAmphibious && GetOverlay(to) != TileOverlay.Ice &&
        TroopMovement.IsFriendlyPort(targetTile, (uint)playerId, areAllies: (a, b) => AreAllies((int)a, (int)b))) {
      _carriedTypes[Grid.GridPositionToIndex(to)] = (byte)((byte)originalType + 1);
      var shipType = originalType == TroopType.Cloak
        ? TroopType.Dinghy
        : troopDef.MaxHp >= 40
          ? TroopType.Juggernaut
          : player.TechTree.HasResearched(TroopMovement.RAMMING)
            ? TroopType.Rammer
            : TroopType.Scout;
      TransformTroop(to, shipType, oldHp);
    }
    else if (isNaval && troopDef.Skills.HasSkill(Skill.Carry) && TroopMovement.IsLandTile(targetTile, canClimb)) {
      var toIdx = Grid.GridPositionToIndex(to);
      var carried = _carriedTypes[toIdx];
      var landType = carried != 0 && Troops.IsRegistered((TroopType)(carried - 1))
        ? (TroopType)(carried - 1)
        : oldMaxHp >= 40
          ? TroopType.Giant
          : player.TechTree.HasResearched(TroopMovement.SMITHERY)
            ? TroopType.Swordsman
            : TroopType.Warrior;
      _carriedTypes[toIdx] = 0;
      TransformTroop(to, landType, oldHp);
    }

    var movedTroop = Troops[to];
    if (Troops[movedTroop.Type].Skills.HasSkill(Skill.AutoFreeze)) ApplyAutoFreeze(player, to);
    if (movedTroop.Type == TroopType.Crab && TroopMovement.IsGround(Grid[to]))
      SetOverlay(to, TileOverlay.Flooded);
    TryApplyFungiPoison(player, to);

    RevealAround(player, to, VisionRadiusAt(to, movedTroop.Type));
    if (Grid[to].Ruin) ExploreRuin(player, to);

    return GameActionResult.Ok;
  }

  public AttackResult Attack(int playerId, Vector2I from, Vector2I target) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return RejectedAttack(turnResult);
    if (!IsInside(from) || !IsInside(target)) return RejectedAttack(GameActionResult.InvalidPosition);

    var attacker = Troops[from];
    if (!attacker.IsValid()) return RejectedAttack(GameActionResult.NoTroop);
    if (attacker.Player != (uint)playerId) return RejectedAttack(GameActionResult.NotTroopOwner);
    if (attacker.Attacked || GetTroopStatus(from).HasFlag(TroopStatusFlags.Frozen))
      return RejectedAttack(GameActionResult.TroopAlreadyAttacked);

    var attackerDef = Troops[attacker.Type];
    if (attacker.Moved && !attackerDef.Skills.HasSkill(Skill.Dash))
      return RejectedAttack(GameActionResult.TroopAlreadyMoved);
    if (attackerDef.Attack == 0 && !attackerDef.Skills.HasSkill(Skill.Convert) &&
        !attackerDef.Skills.HasSkill(Skill.Infiltrate) && !attackerDef.Skills.HasSkill(Skill.Freeze))
      return RejectedAttack(GameActionResult.CannotAttack);

    var canClimb = player.TechTree.HasResearched(TechIds.CLIMBING);
    var canNavigate = player.TechTree.HasResearched(TroopMovement.NAVIGATION);
    if (attackerDef.Skills.HasSkill(Skill.Infiltrate))
      return ResolveInfiltrate(player, from, target, attackerDef, canClimb, canNavigate);

    var defender = Troops[target];
    if (!defender.IsValid()) return RejectedAttack(GameActionResult.NoTarget);
    if (defender.Player == attacker.Player) return RejectedAttack(GameActionResult.NotEnemy);
    if (AreAllies(playerId, (int)defender.Player) || IsAttackLocked(playerId, (int)defender.Player))
      return RejectedAttack(GameActionResult.DiplomacyBlocked);

    var distance = ChebyshevDistance(from, target);
    if (distance > attackerDef.Range) return RejectedAttack(GameActionResult.OutOfRange);

    TriggerHostileWar(playerId, (int)defender.Player);
    return ResolveAttack(player, from, target, attacker, attackerDef, defender, distance, canClimb, canNavigate);
  }

  public GameActionResult TrainTroop(int playerId, Vector2I city, TroopType type) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return turnResult;
    if (!IsInside(city)) return GameActionResult.InvalidPosition;

    var tile = Grid[city];
    if (tile.Kind != TileKind.Village || tile.City == 0) return GameActionResult.NotACity;

    var cityId = (uint)tile.City;
    var cityData = Cities[cityId];
    if (cityData.Owner != playerId) return GameActionResult.CityNotOwned;
    if (Troops[city].IsValid()) return GameActionResult.TileOccupied;
    if (!Troops.IsRegistered(type)) return GameActionResult.InvalidTroopType;

    var troopDef = Troops[type];
    if (troopDef.Cost == 0) return GameActionResult.TroopNotTrainable;
    if (type == TroopType.IceArcher && player.Tribe != TribeType.Polaris)
      return GameActionResult.InvalidTroopType;
    if (troopDef.RequiredTech != null && !HasRequiredTech(player, troopDef.RequiredTech))
      return GameActionResult.TechLocked;
    if (cityData.Troops >= cityData.Level + 1) return GameActionResult.CityFull;
    if (player.Stars < (int)troopDef.Cost) return GameActionResult.NotEnoughStars;

    player.Stars -= (int)troopDef.Cost;
    Troops.SpawnTroop(city, (uint)playerId, cityId, type);
    Troops.ModifyTroop(city, (ref TroopData data) => {
      data.Moved = true;
      data.Attacked = true;
    });
    Cities.ModifyCity(cityId, (ref CityData c) => c.Troops = Math.Min(c.Troops + 1, 31));
    player.Score.AddScore(ScoreType.TroopSpawned(1, troopDef.Cost));
    RevealAround(player, city, VisionRadiusAt(city, type));
    return GameActionResult.Ok;
  }

  public HashSet<Vector2I> ReachableTiles(int playerId, Vector2I from) {
    if (!IsInside(from)) return [];
    var troop = Troops[from];
    if (!troop.IsValid() || troop.Player != (uint)playerId || this[playerId] is not { } player) return [];
    var canClimb = player.TechTree.HasResearched(TechIds.CLIMBING);
    var canNavigate = player.TechTree.HasResearched(TroopMovement.NAVIGATION);
    return new TroopMovement(Troops, Grid).ReachableTiles(from, canClimb, canNavigate, canEmbark: true,
      canDisembark: true, areAllies: (a, b) => AreAllies((int)a, (int)b), tileOverlays: _tileOverlays,
      troopStatuses: _troopStatuses, tribeOfPlayer: id => this[(int)id]?.Tribe ?? TribeType.Imperius);
  }

  public uint MaxHpOf(TroopData troop) => Troops[troop.Type].MaxHp + (troop.Veteran ? 5u : 0u);

  private AttackResult ResolveAttack(PlayerState player, Vector2I from, Vector2I target, TroopData attacker,
    Troop attackerDef, TroopData defender, int distance, bool canClimb, bool canNavigate) {
    if (attackerDef.Skills.HasSkill(Skill.Convert)) {
      var convertedCost = Troops[defender.Type].Cost;
      if (defender.City != 0)
        Cities.ModifyCity(defender.City, (ref CityData city) => city.Troops = Math.Max(city.Troops - 1, 0));
      if (this[(int)defender.Player] is { } previousOwner)
        previousOwner.Score.AddScore(ScoreType.LoseTroop(convertedCost));
      player.Score.AddScore(ScoreType.TroopSpawned(1, convertedCost));
      RemoveFromCentipedeChains(Grid.GridPositionToIndex(target));
      Troops.ModifyTroop(target, (ref TroopData data) => {
        data.Player = attacker.Player;
        data.City = 0;
        data.Moved = true;
        data.Attacked = true;
      });
      Troops.ModifyTroop(from, (ref TroopData data) => data.Attacked = true);
      return new AttackResult(GameActionResult.Ok, attacker.Hp, defender.Hp, false, false, from);
    }

    if (attackerDef.Skills.HasSkill(Skill.Freeze)) {
      _troopStatuses[Grid.GridPositionToIndex(target)] |= (byte)TroopStatusFlags.Frozen;
      Troops.ModifyTroop(from, (ref TroopData data) => data.Attacked = true);
      return new AttackResult(GameActionResult.Ok, attacker.Hp, defender.Hp, false, false, from);
    }

    var defenderDef = Troops[defender.Type];
    var defenderBonus = DefenseBonus(target, defender, defenderDef);
    var effectiveAttack = attackerDef.Attack + (GetTroopStatus(from).HasFlag(TroopStatusFlags.Boosted) ? 0.5f : 0f);

    DamageCalculator.ComputeMeleeDamage(effectiveAttack, attacker.Hp, MaxHpOf(attacker), defenderDef.Defense,
      defender.Hp, MaxHpOf(defender), out var attackDamage, out var defenseDamage, defenderBonus);

    var defenderHp = attackDamage >= defender.Hp ? 0u : defender.Hp - attackDamage;
    var defenderKilled = defenderHp == 0;
    var attackerHp = attacker.Hp;
    var attackerKilled = false;

    if (defenderKilled) {
      KillTroop(Grid.GridPositionToIndex(target));
    }
    else {
      Troops.ModifyTroop(target, (ref TroopData data) => data.Hp = defenderHp);
      if (attackerDef.Skills.HasSkill(Skill.Poison))
        _troopStatuses[Grid.GridPositionToIndex(target)] |= (byte)TroopStatusFlags.Poisoned;
      if (!attackerDef.Skills.HasSkill(Skill.Surprise) && !GetTroopStatus(target).HasFlag(TroopStatusFlags.Frozen) &&
          distance <= defenderDef.Range && defenderDef.Attack > 0) {
        attackerHp = defenseDamage >= attacker.Hp ? 0u : attacker.Hp - defenseDamage;
        attackerKilled = attackerHp == 0;
        if (attackerKilled) KillTroop(Grid.GridPositionToIndex(from));
        else Troops.ModifyTroop(from, (ref TroopData data) => data.Hp = attackerHp);
      }
    }

    var splashKilled = false;
    if (attackerDef.Skills.HasSkill(Skill.Splash)) {
      var splashDamage = Math.Max(1u, attackDamage / 2);
      foreach (var neighbor in Neighbors(target)) {
        var other = Troops[neighbor];
        if (!other.IsValid() || other.Player == attacker.Player || AreAllies(player.Id, (int)other.Player)) continue;
        if (splashDamage >= other.Hp) {
          KillTroop(Grid.GridPositionToIndex(neighbor));
          splashKilled = true;
        }
        else {
          Troops.ModifyTroop(neighbor, (ref TroopData data) => data.Hp -= splashDamage);
        }
      }
    }

    var attackerPosition = from;
    if (!attackerKilled) {
      if (defenderKilled && distance == 1 && !attackerDef.Skills.HasSkill(Skill.Stiff) &&
          attackerDef.Skills.CanEnter(Grid[target], canClimb, canNavigate, GetOverlay(target))) {
        var fromIdx = Grid.GridPositionToIndex(from);
        var targetIdx = Grid.GridPositionToIndex(target);
        Troops.MoveTroop(from, target);
        MoveTroopAuxState(from, target);
        var wasMoved = attacker.Moved;
        Troops.ModifyTroop(target, (ref TroopData data) => data.Moved = wasMoved);

        if (attackerDef.Skills.HasSkill(Skill.Eat) && Troops.IsRegistered(TroopType.Segment) && !Troops[from].IsValid()) {
          Troops.SpawnTroop(from, attacker.Player, 0, TroopType.Segment);
          Troops.ModifyTroop(from, (ref TroopData data) => {
            data.Moved = true;
            data.Attacked = true;
          });
          if (!_centipedeChains.Remove(fromIdx, out var chain)) chain = [];
          chain.Insert(0, fromIdx);
          _centipedeChains[targetIdx] = chain;
        }
        else if (attacker.Type == TroopType.Centipede) {
          MoveCentipedeChain(from, target, player);
        }
        else if (attacker.Type == TroopType.Segment) {
          DetachSegment(fromIdx);
        }

        attackerPosition = target;
        var advancedTroop = Troops[target];
        if (Troops[advancedTroop.Type].Skills.HasSkill(Skill.AutoFreeze)) ApplyAutoFreeze(player, target);
        if (advancedTroop.Type == TroopType.Crab && TroopMovement.IsGround(Grid[target]))
          SetOverlay(target, TileOverlay.Flooded);
        TryApplyFungiPoison(player, target);
        RevealAround(player, target, VisionRadiusAt(target, advancedTroop.Type));
        if (Grid[target].Ruin) ExploreRuin(player, target);
      }
      if ((defenderKilled || splashKilled) && !Troops[attackerPosition].Veteran) {
        Troops.SetVeteran(attackerPosition);
        attackerHp = Troops[attackerPosition].Hp;
      }
      if (!(defenderKilled && attackerDef.Skills.HasSkill(Skill.Persist)))
        Troops.ModifyTroop(attackerPosition, (ref TroopData data) => data.Attacked = true);
    }

    return new AttackResult(GameActionResult.Ok, attackerKilled ? 0u : attackerHp, defenderHp, attackerKilled,
      defenderKilled, attackerPosition);
  }

  private void ExploreRuin(PlayerState player, Vector2I position) {
    Grid.ModifyTile(position, (ref Tile t) => t.Ruin = false);
    var roll = (Turn + (uint)(position.X * 7) + (uint)(position.Y * 13)) % 3u;
    switch (roll) {
      case 0:
        player.Stars += 10;
        break;
      case 1: {
        string? bestTechId = null;
        var bestCost = uint.MaxValue;
        var cityCount = OwnedCities(player.Id);
        foreach (var branch in Enum.GetValues<BranchType>()) {
          foreach (var node in player.TechTree[branch].Nodes) {
            if (node.Researched || !player.TechTree.CanResearch(node.Id)) continue;
            var cost = player.TechTree.ComputeCost(node.Id, cityCount);
            if (cost is { } c && c < bestCost) {
              bestCost = c;
              bestTechId = node.Id;
            }
          }
        }
        if (bestTechId != null) {
          player.TechTree.Research(bestTechId);
          player.Score.AddScore(ScoreType.DiscoveredNewTech);
          if (bestTechId == TroopMovement.SAILING) UpdateCityConnections(player);
        }
        else {
          player.Stars += 10;
        }
        break;
      }
      case 2: {
        uint nearestCityId = 0;
        var nearestDistanceSquared = int.MaxValue;
        foreach (var cityId in CityIdsOf(player.Id)) {
          var cityPosition = Grid.IndexToGridPosition(Cities.GetIndex(cityId));
          var distanceSquared = (cityPosition - position).LengthSquared();
          if (distanceSquared < nearestDistanceSquared) {
            nearestDistanceSquared = distanceSquared;
            nearestCityId = cityId;
          }
        }
        if (nearestCityId != 0) AddPopulation(nearestCityId, 3, player);
        else player.Stars += 10;
        break;
      }
    }
    player.Score.AddScore(ScoreType.ClaimedTile);
  }

  private AttackResult ResolveInfiltrate(PlayerState player, Vector2I from, Vector2I target, Troop attackerDef,
    bool canClimb, bool canNavigate) {
    if (ChebyshevDistance(from, target) > attackerDef.Range)
      return RejectedAttack(GameActionResult.OutOfRange);

    var tile = Grid[target];
    if (tile.Kind != TileKind.Village || tile.City == 0)
      return RejectedAttack(GameActionResult.NoTarget);

    var cityId = (uint)tile.City;
    var city = Cities[cityId];
    if (city.Owner == 0 || city.Owner == player.Id)
      return RejectedAttack(GameActionResult.NotEnemy);
    if (AreAllies(player.Id, city.Owner) || IsAttackLocked(player.Id, city.Owner))
      return RejectedAttack(GameActionResult.DiplomacyBlocked);

    TriggerHostileWar(player.Id, city.Owner);
    KillTroop(Grid.GridPositionToIndex(from));

    if (this[city.Owner] is { } victim) {
      var stolen = Math.Min(victim.Stars, city.Level);
      victim.Stars -= stolen;
      player.Stars += stolen;
    }

    var spawnCount = Math.Clamp(city.Level, 2, 4);
    var spawned = 0;
    if (attackerDef.Skills.HasSkill(Skill.Water)) {
      spawned = SpawnRebelsAround(player, target, TroopType.Pirate, spawnCount, spawned,
        (t, o) => (t.Kind == TileKind.Water || (t.Kind == TileKind.Ocean && canNavigate)) && o != TileOverlay.Ice);
    }
    SpawnRebelsAround(player, target, TroopType.Dagger, spawnCount, spawned,
      (t, o) => TroopMovement.IsLandTile(t, canClimb) || o is TileOverlay.Ice or TileOverlay.Algae);

    return new AttackResult(GameActionResult.Ok, 0u, Troops[target].IsValid() ? Troops[target].Hp : 0u, true, false,
      from);
  }

  private int SpawnRebelsAround(PlayerState player, Vector2I target, TroopType type, int spawnCount, int spawned,
    Func<Tile, TileOverlay, bool> canSpawnOn) {
    if (spawned >= spawnCount) return spawned;
    foreach (var offset in _clockwiseFromNorth) {
      if (spawned >= spawnCount) break;
      var pos = target + offset;
      if (!IsInside(pos) || Troops[pos].IsValid() || !canSpawnOn(Grid[pos], GetOverlay(pos))) continue;
      Troops.SpawnTroop(pos, (uint)player.Id, 0, type);
      Troops.ModifyTroop(pos, (ref TroopData data) => {
        data.Moved = true;
        data.Attacked = false;
      });
      RevealAround(player, pos, 1);
      spawned++;
    }
    return spawned;
  }

  private float DefenseBonus(Vector2I position, TroopData defender, Troop defenderDef) {
    float baseBonus;
    if (GetTroopStatus(position).HasFlag(TroopStatusFlags.Poisoned)) {
      baseBonus = 0.7f;
    }
    else {
      var tile = Grid[position];
      baseBonus = 1.0f;
      var fortifiedCity = defenderDef.Skills.HasSkill(Skill.Fortify) && tile.Kind == TileKind.Village && tile.City != 0
        ? Cities[(uint)tile.City]
        : default;
      if (defenderDef.Skills.HasSkill(Skill.Fortify) && tile.Kind == TileKind.Village && tile.City != 0 &&
          fortifiedCity.Owner == (int)defender.Player) {
        baseBonus = fortifiedCity.Wall ? 4.0f : 1.5f;
      }
      else if (this[(int)defender.Player] is { } owner) {
        baseBonus = tile.Kind switch {
          TileKind.Forest when owner.TechTree.HasResearched("archery") => 1.5f,
          TileKind.Mountain when owner.TechTree.HasResearched(TechIds.CLIMBING) => 1.5f,
          TileKind.Water or TileKind.Ocean when owner.TechTree.HasResearched("aquatism") => 1.5f,
          _ => 1.0f,
        };
        if (owner.Tribe == TribeType.Aquarion && GetOverlay(position) == TileOverlay.Flooded &&
            owner.TechTree.HasResearched("aquatism"))
          baseBonus = Math.Max(baseBonus, 1.5f);
      }
    }

    return defenderDef.Skills.HasSkill(Skill.Hide) ? baseBonus * 0.5f : baseBonus;
  }

  private void TransformTroop(Vector2I pos, TroopType newType, uint oldHp) {
    var baseMaxHp = Troops[newType].MaxHp;
    Troops.ModifyTroop(pos, (ref TroopData data) => {
      data.Type = newType;
      var newMaxHp = baseMaxHp + (data.Veteran ? 5u : 0u);
      data.Hp = Math.Min(oldHp, newMaxHp);
      data.Moved = true;
      data.Attacked = true;
    });
  }

  private static AttackResult RejectedAttack(GameActionResult result) => new(result, 0, 0, false, false, default);
  private static int ChebyshevDistance(Vector2I a, Vector2I b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
}

public readonly record struct AttackResult(GameActionResult Result, uint AttackerHp, uint DefenderHp,
  bool AttackerKilled, bool DefenderKilled, Vector2I AttackerPosition);
