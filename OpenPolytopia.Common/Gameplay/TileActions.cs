namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>Everything a player can do on a tile besides moving, attacking, building and training.</summary>
public enum TileActionKind : uint {
  Disband = 0,
  GrowForest = 1,
  BurnForest = 2,
  DestroyBuilding = 3,
  BreakIce = 4,
  Explode = 5,
  Recover = 6,
  Promote = 7,
  HealOthers = 8,
  Swarm = 9,
  ExamineRuin = 10,
  HarvestStarfish = 11,
  ClearForest = 12,
  EnchantAnimal = 13,
  FreezeArea = 14,
  UpgradeScout = 15,
  UpgradeRammer = 16,
  UpgradeBomber = 17,
}

/// <summary>What was inside a ruin.</summary>
public enum RuinReward : uint {
  None = 0,
  Stars = 1,
  Tech = 2,
  Population = 3,
  Explorer = 4,
  Veteran = 5,
  LostCity = 6,
}

/// <summary>When tile actions are possible and what they cost.</summary>
public static class TileActions {
  public const uint KILLS_TO_PROMOTE = 3;
  public const uint STARFISH_STARS = 8;
  public const uint RUIN_STARS = 10;
  private const uint GROW_FOREST_COST = 5;
  private const uint BURN_FOREST_COST = 5;
  private const uint ENCHANT_COST = 3;
  private const uint SUPER_UNIT_REFUND = 5;
  private const uint HEAL_AT_HOME = 4;
  private const uint HEAL_AWAY = 2;

  public static readonly IReadOnlyList<TileActionKind> All = Enum.GetValues<TileActionKind>();

  /// <summary>Whether an action is up to the unit on the tile, and not something done to the land.</summary>
  public static bool IsForTroop(TileActionKind action) => action is not (TileActionKind.GrowForest or
    TileActionKind.BurnForest or TileActionKind.ClearForest or TileActionKind.DestroyBuilding or
    TileActionKind.EnchantAnimal or TileActionKind.BreakIce);

  /// <summary>Whether a player can take an action on a tile, and if not, why.</summary>
  public static GameActionResult Check(IMatch match, int playerId, Vector2I position, TileActionKind action) {
    if (!match.IsInside(position)) return GameActionResult.InvalidPosition;
    var result = action switch {
      TileActionKind.GrowForest or TileActionKind.BurnForest or TileActionKind.ClearForest or
        TileActionKind.DestroyBuilding or TileActionKind.EnchantAnimal => CheckLand(match, playerId, position, action),
      TileActionKind.BreakIce => CheckBreakIce(match, playerId, position),
      _ when Enum.IsDefined(action) => CheckTroop(match, playerId, position, action),
      _ => GameActionResult.InvalidParameters,
    };
    if (result != GameActionResult.Ok) return result;
    return match.StarsOf(playerId) < (int)CostOf(match, action)
      ? GameActionResult.NotEnoughStars
      : GameActionResult.Ok;
  }

  public static uint CostOf(IMatch match, TileActionKind action) => action switch {
    TileActionKind.GrowForest => GROW_FOREST_COST,
    TileActionKind.BurnForest => BURN_FOREST_COST,
    TileActionKind.EnchantAnimal => ENCHANT_COST,
    TileActionKind.UpgradeScout or TileActionKind.UpgradeRammer or TileActionKind.UpgradeBomber =>
      match.Troops[UpgradeOf(action)].UpgradeCost,
    _ => 0,
  };

  /// <summary>The ship a raft becomes with an upgrade.</summary>
  public static TroopType UpgradeOf(TileActionKind action) => action switch {
    TileActionKind.UpgradeScout => TroopType.Scout,
    TileActionKind.UpgradeRammer => TroopType.Rammer,
    TileActionKind.UpgradeBomber => TroopType.Bomber,
    _ => throw new ArgumentOutOfRangeException(nameof(action), action, "not an upgrade"),
  };

  /// <summary>Stars back for a disbanded unit.</summary>
  public static uint RefundOf(IMatch match, Vector2I position) {
    var troop = match.Troops[match.GetTroopNote(position).Carried ?? match.Troops[position].Type];
    return troop.Super ? SUPER_UNIT_REFUND : troop.Cost / 2;
  }

  /// <summary>Health a resting troop gets back: more on friendly land.</summary>
  public static uint RecoveryAt(IMatch match, Vector2I position) {
    var owner = match.Grid[position].Owner;
    return owner > 0 && match.AreFriends((int)match.Troops[position].Player, owner) ? HEAL_AT_HOME : HEAL_AWAY;
  }

  /// <summary>Whether rest would do a troop any good: wounds to close, or poison to get rid of.</summary>
  public static bool NeedsRest(IMatch match, Vector2I position) =>
    match.Troops[position].Hp < match.MaxHpAt(position) ||
    match.GetTroopStatus(position).HasFlag(TroopStatusFlags.Poisoned);

  /// <summary>Turns a unit needs to grow up; dragon tamers get them sooner.</summary>
  public static uint GrowthTurnsOf(IMatch match, Vector2I position) {
    var troop = match.Troops[position];
    var turns = match.Troops[troop.Type].GrowthTurns;
    var isTamed = match.TribeOf((int)troop.Player) == TribeType.Elyrion &&
                  match.Unlocks((int)troop.Player, TechIds.CHIVALRY);
    return isTamed && turns > 1 ? turns - 1 : turns;
  }

  private static GameActionResult CheckLand(IMatch match, int playerId, Vector2I position, TileActionKind action) {
    var isElyrion = match.TribeOf(playerId) == TribeType.Elyrion;
    var (tech, isForTribe) = action switch {
      TileActionKind.GrowForest => (TechIds.SPIRITUALISM, true),
      TileActionKind.BurnForest => (TechIds.CONSTRUCTION, !isElyrion),
      TileActionKind.ClearForest => (TechIds.FORESTRY, !isElyrion),
      TileActionKind.EnchantAnimal => (TechIds.HUNTING, isElyrion),
      _ => (TechIds.CHIVALRY, true),
    };
    if (!isForTribe || !match.Unlocks(playerId, tech)) return GameActionResult.TechLocked;
    var tile = match.Grid[position];
    if (tile.Owner != playerId) return GameActionResult.TileNotOwned;

    var isBare = tile is { Building: 0, Wonder: Wonder.None, Ruin: false };
    var suits = action switch {
      TileActionKind.GrowForest => isBare && tile is { Kind: TileKind.Field, Modifier: 0 },
      TileActionKind.BurnForest => isBare && tile.Kind == TileKind.Forest,
      TileActionKind.ClearForest => isBare && tile is { Kind: TileKind.Forest, Modifier: 0 },
      TileActionKind.EnchantAnimal =>
        isBare && tile.Kind == TileKind.Forest && tile.Modifier == (int)ForestTileModifier.Animal,
      _ => tile.Building != 0 && tile.Wonder == Wonder.None && tile.Kind != TileKind.Village,
    };
    if (!suits) return GameActionResult.WrongTile;
    // The new polytaur takes the tile: whoever is on it needs room to step aside.
    return action == TileActionKind.EnchantAnimal && match.Troops[position].IsValid() &&
           match.FindRoomNextTo(position, playerId) == null
      ? GameActionResult.TileOccupied
      : GameActionResult.Ok;
  }

  private static GameActionResult CheckBreakIce(IMatch match, int playerId, Vector2I position) {
    if (match.TribeOf(playerId) == TribeType.Polaris) return GameActionResult.InvalidParameters;
    if (match.GetOverlay(position) != TileOverlay.Ice) return GameActionResult.WrongTile;
    if (IceBreakerNear(match, playerId, position, out var sawFriend) != null) return GameActionResult.Ok;
    return sawFriend ? GameActionResult.TroopAlreadyActed : GameActionResult.NoTroop;
  }

  /// <summary>The unit that would break the ice on a tile: one that stands there or next to it, with its turn ahead.</summary>
  public static Vector2I? IceBreakerNear(IMatch match, int playerId, Vector2I position, out bool sawFriend) {
    sawFriend = false;
    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        var candidate = position + new Vector2I(dx, dy);
        if (!match.IsInside(candidate) || match.Troops[candidate].Player != (uint)playerId ||
            match.Troops[candidate].Type == TroopType.Segment)
          continue;
        sawFriend = true;
        if (match.IsFresh(candidate)) return candidate;
      }
    }
    return null;
  }

  private static GameActionResult CheckTroop(IMatch match, int playerId, Vector2I position, TileActionKind action) {
    if (action == TileActionKind.Disband && !match.Unlocks(playerId, TechIds.FREE_SPIRIT))
      return GameActionResult.TechLocked;
    var troop = match.Troops[position];
    if (!troop.IsValid()) return GameActionResult.NoTroop;
    if (troop.Player != (uint)playerId) return GameActionResult.NotTroopOwner;
    // All a segment can do without its head is blow up.
    if (troop.Type == TroopType.Segment && action != TileActionKind.Explode) return GameActionResult.InvalidTroopType;

    var skills = match.Troops[troop.Type].Skills;
    var tile = match.Grid[position];
    // First whether the action makes sense for this unit here, then whether the unit still has it in it.
    var suits = action switch {
      TileActionKind.Explode => skills.HasSkill(Skill.Explode) ? GameActionResult.Ok : GameActionResult.CannotAttack,
      TileActionKind.Recover => Suits(NeedsRest(match, position)),
      TileActionKind.HealOthers => !skills.HasSkill(Skill.Heal)
        ? GameActionResult.InvalidParameters
        : Suits(HasNeighbor(match, position, neighbor => NeedsRest(match, neighbor))),
      TileActionKind.Swarm => !skills.HasSkill(Skill.Boost)
        ? GameActionResult.InvalidParameters
        : Suits(HasNeighbor(match, position,
          neighbor => !match.GetTroopStatus(neighbor).HasFlag(TroopStatusFlags.Boosted))),
      TileActionKind.FreezeArea => skills.HasSkill(Skill.FreezeArea)
        ? GameActionResult.Ok
        : GameActionResult.InvalidParameters,
      TileActionKind.ExamineRuin => tile.Ruin ? GameActionResult.Ok : GameActionResult.WrongTile,
      TileActionKind.HarvestStarfish => CheckStarfish(match, playerId, tile, skills),
      TileActionKind.Promote => CheckPromote(match, position, troop, skills),
      TileActionKind.UpgradeScout or TileActionKind.UpgradeRammer or TileActionKind.UpgradeBomber =>
        CheckUpgrade(match, playerId, tile, troop, UpgradeOf(action)),
      _ => GameActionResult.Ok,
    };
    if (suits != GameActionResult.Ok) return suits;

    var isFrozen = match.GetTroopStatus(position).HasFlag(TroopStatusFlags.Frozen);
    var hasTurn = action switch {
      TileActionKind.Promote or TileActionKind.UpgradeScout or TileActionKind.UpgradeRammer or
        TileActionKind.UpgradeBomber => true,
      TileActionKind.Explode => !troop.Attacked && !isFrozen,
      _ => match.IsFresh(position),
    };
    return hasTurn ? GameActionResult.Ok : GameActionResult.TroopAlreadyActed;
  }

  private static GameActionResult Suits(bool isUseful) =>
    isUseful ? GameActionResult.Ok : GameActionResult.NothingToDo;

  /// <summary>Whether some unit of the same side stands next to a tile and meets a condition.</summary>
  private static bool HasNeighbor(IMatch match, Vector2I position, Func<Vector2I, bool> condition) {
    foreach (var neighbor in match.NeighborsOf(position)) {
      if (IsComrade(match, position, neighbor) && condition(neighbor)) return true;
    }
    return false;
  }

  /// <summary>Whether two tiles hold units of the same player or team.</summary>
  public static bool IsComrade(IMatch match, Vector2I position, Vector2I other) {
    var (mine, theirs) = (match.Troops[position], match.Troops[other]);
    return theirs.IsValid() &&
           (mine.Player == theirs.Player || match.AreTeammates((int)mine.Player, (int)theirs.Player));
  }

  private static GameActionResult CheckStarfish(IMatch match, int playerId, Tile tile, Skill[] skills) {
    if (!TroopMovement.IsWater(tile) || tile.Modifier != (int)WaterTileModifier.Star || skills.Walks())
      return GameActionResult.WrongTile;
    return match.Unlocks(playerId, TechIds.NAVIGATION) ? GameActionResult.Ok : GameActionResult.TechLocked;
  }

  private static GameActionResult CheckPromote(IMatch match, Vector2I position, TroopData troop, Skill[] skills) {
    if (troop.Veteran || skills.NeverPromotes()) return GameActionResult.NothingToDo;
    return match.GetTroopNote(position).Kills >= KILLS_TO_PROMOTE
      ? GameActionResult.Ok
      : GameActionResult.NotEnoughKills;
  }

  private static GameActionResult CheckUpgrade(IMatch match, int playerId, Tile tile, TroopData troop,
    TroopType upgrade) {
    if (troop.Type != TroopType.Raft) return GameActionResult.InvalidTroopType;
    if (match.Troops[upgrade].RequiredTech is { } tech && !match.Unlocks(playerId, tech))
      return GameActionResult.TechLocked;
    return tile.Owner == playerId ? GameActionResult.Ok : GameActionResult.TileNotOwned;
  }
}
