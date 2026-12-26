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
  /// <summary>Aquarion let the water in where one of their units stands.</summary>
  Flood = 18,
  /// <summary>Everybody else fills the hole up again.</summary>
  Drain = 19,
  /// <summary>A crew leaves its ship on a bridge, or on flooded land.</summary>
  Disembark = 20,
  /// <summary>Crops for a flooded field.</summary>
  Fertilize = 21,
  /// <summary>Microbes eat a building until the end of the turn, and give back what it was made of.</summary>
  Decompose = 22,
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
  private const uint BURN_FOREST_COST = 3;
  private const uint FERTILIZE_COST = 3;
  private const uint ENCHANT_COST = 3;
  private const uint SUPER_UNIT_REFUND = 5;
  private const uint HEAL_AT_HOME = 4;
  private const uint HEAL_AWAY = 2;

  public static readonly IReadOnlyList<TileActionKind> All = Enum.GetValues<TileActionKind>();

  /// <summary>Whether an action is up to the unit on the tile, and not something done to the land.</summary>
  public static bool IsForTroop(TileActionKind action) => action is not (TileActionKind.GrowForest or
    TileActionKind.BurnForest or TileActionKind.ClearForest or TileActionKind.DestroyBuilding or
    TileActionKind.EnchantAnimal or TileActionKind.BreakIce or TileActionKind.Fertilize or TileActionKind.Decompose);

  /// <summary>Whether a player can take an action on a tile, and if not, why.</summary>
  /// <param name="match">The match.</param>
  /// <param name="playerId">Who wants to.</param>
  /// <param name="position">Where.</param>
  /// <param name="action">What.</param>
  /// <param name="by">The unit that has to break the ice; without it anybody will do.</param>
  public static GameActionResult Check(IMatch match, int playerId, Vector2I position, TileActionKind action, Vector2I? by = null) {
    if (!match.IsInside(position)) return GameActionResult.InvalidPosition;
    var result = action switch {
      TileActionKind.GrowForest or TileActionKind.BurnForest or TileActionKind.ClearForest or
        TileActionKind.DestroyBuilding or TileActionKind.EnchantAnimal or TileActionKind.Fertilize or
        TileActionKind.Decompose => CheckLand(match, playerId, position, action),
      TileActionKind.BreakIce => CheckBreakIce(match, playerId, position, by),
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
    TileActionKind.Fertilize => FERTILIZE_COST,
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

  private static GameActionResult CheckLand(IMatch match, int playerId, Vector2I position, TileActionKind action) {
    var tribe = match.TribeOf(playerId);
    var (tech, isForTribe) = action switch {
      TileActionKind.GrowForest => (TechIds.SPIRITUALISM, true),
      TileActionKind.BurnForest => (TechIds.CONSTRUCTION, tribe is not (TribeType.Elyrion or TribeType.Aquarion or TribeType.Cymanti)),
      TileActionKind.Fertilize => (TechIds.CONSTRUCTION, tribe == TribeType.Aquarion),
      TileActionKind.Decompose => (TechIds.CONSTRUCTION, tribe == TribeType.Cymanti),
      TileActionKind.ClearForest => (TechIds.FORESTRY, tribe != TribeType.Elyrion),
      TileActionKind.EnchantAnimal => (TechIds.HUNTING, tribe == TribeType.Elyrion),
      _ => (TechIds.CHIVALRY, tribe != TribeType.Cymanti),
    };
    if (!isForTribe || !match.Unlocks(playerId, tech)) return GameActionResult.TechLocked;
    var tile = match.Grid[position];
    if (tile.Owner != playerId) return GameActionResult.TileNotOwned;
    if (match.IsHeldByEnemy(playerId, position)) return GameActionResult.TileOccupied;

    var isBare = tile is { Building: 0, Wonder: Wonder.None, Ruin: false };
    var suits = action switch {
      TileActionKind.GrowForest => isBare && tile is { Kind: TileKind.Field, Modifier: 0 },
      TileActionKind.BurnForest => isBare && tile.Kind == TileKind.Forest,
      TileActionKind.ClearForest => isBare && tile is { Kind: TileKind.Forest, Modifier: 0 },
      TileActionKind.EnchantAnimal =>
        isBare && tile.Kind == TileKind.Forest && tile.Modifier == (int)ForestTileModifier.Animal,
      TileActionKind.Fertilize =>
        isBare && tile is { Kind: TileKind.Field, Modifier: 0 } && match.GetOverlay(position) == TileOverlay.Flooded,
      // Whoever destroys something may just as well do it with a ruin that is in the way.
      _ => (tile.Building != 0 || tile.Ruin) && tile.Wonder == Wonder.None && tile.Kind != TileKind.Village && !Construction.IsDecaying(tile) && !Construction.IsLighthouse(tile),
    };
    if (!suits) return GameActionResult.WrongTile;
    // The new polytaur takes the tile: whoever is on it needs room to step aside.
    return action == TileActionKind.EnchantAnimal && match.Troops[position].IsValid() &&
           match.FindRoomNextTo(position, playerId) == null
      ? GameActionResult.TileOccupied
      : GameActionResult.Ok;
  }

  /// <summary>The ice that a unit could break right now, on its own tile and around it.</summary>
  public static IEnumerable<Vector2I> IceAround(IMatch match, int playerId, Vector2I unit) {
    if (!match.IsInside(unit) || !CanBreakIce(match, playerId, unit)) yield break;
    if (Check(match, playerId, unit, TileActionKind.BreakIce, unit) == GameActionResult.Ok) yield return unit;
    foreach (var tile in match.NeighborsOf(unit)) {
      if (match.ExploredBy(playerId)(match.Grid.GridPositionToIndex(tile)) && Check(match, playerId, tile, TileActionKind.BreakIce, unit) == GameActionResult.Ok) yield return tile;
    }
  }

  private static GameActionResult CheckBreakIce(IMatch match, int playerId, Vector2I position, Vector2I? by) {
    if (match.TribeOf(playerId) == TribeType.Polaris) return GameActionResult.InvalidParameters;
    if (match.GetOverlay(position) != TileOverlay.Ice) return GameActionResult.WrongTile;
    // Nobody saws off the ice that somebody is standing on, not even themselves.
    if (match.Troops[position] is var troop && troop.IsValid() &&
        !match.Troops[troop.Type].Skills.CanEnter(match.Grid[position], canClimb: true))
      return GameActionResult.TileOccupied;
    if (by is { } unit) {
      return !match.IsInside(unit) || MatchExtensions.Distance(unit, position) > 1 || match.Troops[unit].Player != (uint)playerId ? GameActionResult.NoTroop
        : CanBreakIce(match, playerId, unit) ? GameActionResult.Ok : GameActionResult.TroopAlreadyActed;
    }
    if (IceBreakerNear(match, playerId, position, out var sawFriend) != null) return GameActionResult.Ok;
    return sawFriend ? GameActionResult.TroopAlreadyActed : GameActionResult.NoTroop;
  }

  /// <summary>
  /// Whether a unit has the strength left to break some ice: with its whole turn ahead, or after a move if it is quick enough to attack then.
  /// </summary>
  private static bool CanBreakIce(IMatch match, int playerId, Vector2I unit) =>
    match.Troops[unit] is var troop && troop.IsValid() && troop.Player == (uint)playerId && troop.Type != TroopType.Segment &&
    (match.IsFresh(unit) || (!troop.Attacked && match.Troops[troop.Type].Skills.HasSkill(Skill.Dash) && !match.GetTroopStatus(unit).HasFlag(TroopStatusFlags.Frozen)));

  /// <summary>The unit that would break the ice on a tile, when nobody says which: one that stands there or next to it.</summary>
  public static Vector2I? IceBreakerNear(IMatch match, int playerId, Vector2I position, out bool sawFriend) {
    sawFriend = false;
    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        var candidate = position + new Vector2I(dx, dy);
        if (!match.IsInside(candidate) || match.Troops[candidate].Player != (uint)playerId ||
            match.Troops[candidate].Type == TroopType.Segment)
          continue;
        sawFriend = true;
        if (CanBreakIce(match, playerId, candidate)) return candidate;
      }
    }
    return null;
  }

  private static GameActionResult CheckTroop(IMatch match, int playerId, Vector2I position, TileActionKind action) {
    if ((action == TileActionKind.Disband && !match.Unlocks(playerId, TechIds.FREE_SPIRIT)) ||
        (action == TileActionKind.Flood && !(IsSwimmer(match, playerId) && match.Unlocks(playerId, TechIds.ROADS))))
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
      TileActionKind.HarvestStarfish => CheckStarfish(match, playerId, tile),
      TileActionKind.Flood => Combat.CanFlood(match, position) ? GameActionResult.Ok : GameActionResult.WrongTile,
      TileActionKind.Drain => IsSwimmer(match, playerId)
        ? GameActionResult.InvalidParameters
        : match.GetOverlay(position) == TileOverlay.Flooded && !Construction.IsPort(tile)
          // Ships can do it as well: the crew gets off. Whatever only swims would be left high and dry.
          ? skills.HasSkill(Skill.Carry) ? CheckDisembark(match, playerId, position, skills)
          : skills.HasSkill(Skill.Water) ? GameActionResult.InvalidTroopType : GameActionResult.Ok
          : GameActionResult.WrongTile,
      TileActionKind.Disembark => CheckDisembark(match, playerId, position, skills),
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
      // There is always strength left for this, also after a blow.
      TileActionKind.Explode => (!troop.Attacked || match.GetTroopNote(position).StruckOnce) && !isFrozen,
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

  /// <summary>However somebody has got to a starfish, aboard, on the ice or by air, they can pick it up.</summary>
  private static GameActionResult CheckStarfish(IMatch match, int playerId, Tile tile) {
    if (!TroopMovement.IsWater(tile) || tile.Modifier != (int)WaterTileModifier.Star) return GameActionResult.WrongTile;
    return match.Unlocks(playerId, TechIds.NAVIGATION) ? GameActionResult.Ok : GameActionResult.TechLocked;
  }

  /// <summary>Aquarion let water in and never out, and with everybody else it's the other way around.</summary>
  private static bool IsSwimmer(IMatch match, int playerId) => match.TribeOf(playerId) == TribeType.Aquarion;

  private static GameActionResult CheckDisembark(IMatch match, int playerId, Vector2I position, Skill[] skills) {
    if (!skills.HasSkill(Skill.Carry)) return GameActionResult.InvalidTroopType;
    var tile = match.Grid[position];
    return (TroopMovement.IsGround(tile) || TroopMovement.IsBridge(tile)) &&
           match.CanStand(playerId, match.GetTroopNote(position).Carried ?? TroopType.Warrior, position)
      ? GameActionResult.Ok
      : GameActionResult.WrongTile;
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
