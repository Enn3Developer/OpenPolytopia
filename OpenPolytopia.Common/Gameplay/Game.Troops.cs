namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>Movement, combat, and training actions.</summary>
public partial class Game {
  public GameActionResult MoveTroop(int playerId, Vector2I from, Vector2I to) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return turnResult;
    if (!IsInside(from) || !IsInside(to)) return GameActionResult.InvalidPosition;

    var troop = Troops[from];
    if (!troop.IsValid()) return GameActionResult.NoTroop;
    if (troop.Player != (uint)playerId) return GameActionResult.NotTroopOwner;
    if (troop.Moved) return GameActionResult.TroopAlreadyMoved;

    var troopDef = Troops[troop.Type];
    if (troop.Attacked && !troopDef.Skills.HasSkill(Skill.Escape))
      return GameActionResult.TroopAlreadyAttacked;

    var canClimb = player.TechTree.HasResearched(TechIds.CLIMBING);
    var canNavigate = player.TechTree.HasResearched(TroopMovement.NAVIGATION);
    if (!new TroopMovement(Troops, Grid).ReachableTiles(from, canClimb, canNavigate, canEmbark: true, canDisembark: true).Contains(to))
      return GameActionResult.Unreachable;

    var oldHp = troop.Hp;
    var oldMaxHp = MaxHpOf(troop);
    Troops.MoveTroop(from, to);

    var targetTile = Grid[to];
    var isNaval = troopDef.Skills.HasSkill(Skill.Water);
    var isFlying = troopDef.Skills.HasSkill(Skill.Fly);
    if (!isNaval && !isFlying && TroopMovement.IsFriendlyPort(targetTile, (uint)playerId)) {
      var shipType = player.TechTree.HasResearched(TroopMovement.RAMMING) ? TroopType.Rammer : TroopType.Scout;
      TransformTroop(to, shipType, oldHp);
    }
    else if (isNaval && troopDef.Skills.HasSkill(Skill.Carry) && TroopMovement.IsLandTile(targetTile, canClimb)) {
      var landType = oldMaxHp >= 40
        ? TroopType.Giant
        : player.TechTree.HasResearched(TroopMovement.SMITHERY)
          ? TroopType.Swordsman
          : TroopType.Warrior;
      TransformTroop(to, landType, oldHp);
    }

    return GameActionResult.Ok;
  }

  public AttackResult Attack(int playerId, Vector2I from, Vector2I target) {
    var turnResult = CheckTurn(playerId, out var player);
    if (turnResult != GameActionResult.Ok) return RejectedAttack(turnResult);
    if (!IsInside(from) || !IsInside(target)) return RejectedAttack(GameActionResult.InvalidPosition);

    var attacker = Troops[from];
    if (!attacker.IsValid()) return RejectedAttack(GameActionResult.NoTroop);
    if (attacker.Player != (uint)playerId) return RejectedAttack(GameActionResult.NotTroopOwner);
    if (attacker.Attacked) return RejectedAttack(GameActionResult.TroopAlreadyAttacked);

    var attackerDef = Troops[attacker.Type];
    if (attacker.Moved && !attackerDef.Skills.HasSkill(Skill.Dash))
      return RejectedAttack(GameActionResult.TroopAlreadyMoved);
    if (attackerDef.Attack == 0) return RejectedAttack(GameActionResult.CannotAttack);

    var defender = Troops[target];
    if (!defender.IsValid()) return RejectedAttack(GameActionResult.NoTarget);
    if (defender.Player == attacker.Player) return RejectedAttack(GameActionResult.NotEnemy);

    var distance = ChebyshevDistance(from, target);
    if (distance > attackerDef.Range) return RejectedAttack(GameActionResult.OutOfRange);

    var canClimb = player.TechTree.HasResearched(TechIds.CLIMBING);
    var canNavigate = player.TechTree.HasResearched(TroopMovement.NAVIGATION);
    return ResolveAttack(from, target, attacker, attackerDef, defender, distance, canClimb, canNavigate);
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
    if (troopDef.RequiredTech != null && !player.TechTree.HasResearched(troopDef.RequiredTech))
      return GameActionResult.TechLocked;
    if (cityData.Troops >= cityData.Level + 1) return GameActionResult.CityFull;
    if (player.Stars < (int)troopDef.Cost) return GameActionResult.NotEnoughStars;

    player.Stars -= (int)troopDef.Cost;
    Troops.SpawnTroop(city, (uint)playerId, cityId, type);
    Troops.ModifyTroop(city, (ref TroopData data) => {
      data.Moved = true;
      data.Attacked = true;
    });
    Cities.ModifyCity(cityId, (ref CityData c) => c.Troops++);
    player.Score.AddScore(ScoreType.TroopSpawned(1, troopDef.Cost));
    return GameActionResult.Ok;
  }

  public HashSet<Vector2I> ReachableTiles(int playerId, Vector2I from) {
    if (!IsInside(from)) return [];
    var troop = Troops[from];
    if (!troop.IsValid() || troop.Player != (uint)playerId || this[playerId] is not { } player) return [];
    var canClimb = player.TechTree.HasResearched(TechIds.CLIMBING);
    var canNavigate = player.TechTree.HasResearched(TroopMovement.NAVIGATION);
    return new TroopMovement(Troops, Grid).ReachableTiles(from, canClimb, canNavigate, canEmbark: true, canDisembark: true);
  }

  public uint MaxHpOf(TroopData troop) => Troops[troop.Type].MaxHp + (troop.Veteran ? 5u : 0u);

  private AttackResult ResolveAttack(Vector2I from, Vector2I target, TroopData attacker, Troop attackerDef,
    TroopData defender, int distance, bool canClimb, bool canNavigate) {
    var defenderDef = Troops[defender.Type];
    var defenderBonus = DefenseBonus(target, defender, defenderDef);

    DamageCalculator.ComputeMeleeDamage(attackerDef.Attack, attacker.Hp, MaxHpOf(attacker), defenderDef.Defense,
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
      if (distance <= defenderDef.Range && defenderDef.Attack > 0) {
        attackerHp = defenseDamage >= attacker.Hp ? 0u : attacker.Hp - defenseDamage;
        attackerKilled = attackerHp == 0;
        if (attackerKilled) KillTroop(Grid.GridPositionToIndex(from));
        else Troops.ModifyTroop(from, (ref TroopData data) => data.Hp = attackerHp);
      }
    }

    var attackerPosition = from;
    if (!attackerKilled) {
      if (defenderKilled && distance == 1 && !attackerDef.Skills.HasSkill(Skill.Stiff) &&
          attackerDef.Skills.CanEnter(Grid[target], canClimb, canNavigate)) {
        Troops.MoveTroop(from, target);
        var wasMoved = attacker.Moved;
        Troops.ModifyTroop(target, (ref TroopData data) => data.Moved = wasMoved);
        attackerPosition = target;
      }
      if (!(defenderKilled && attackerDef.Skills.HasSkill(Skill.Persist)))
        Troops.ModifyTroop(attackerPosition, (ref TroopData data) => data.Attacked = true);
    }

    return new AttackResult(GameActionResult.Ok, attackerKilled ? 0u : attackerHp, defenderHp, attackerKilled,
      defenderKilled, attackerPosition);
  }

  private float DefenseBonus(Vector2I position, TroopData defender, Troop defenderDef) {
    if (!defenderDef.Skills.HasSkill(Skill.Fortify)) return 1.0f;
    var tile = Grid[position];
    if (tile.Kind != TileKind.Village || tile.City == 0) return 1.0f;
    var city = Cities[(uint)tile.City];
    return city.Owner == (int)defender.Player ? (city.Wall ? 4.0f : 1.5f) : 1.0f;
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
