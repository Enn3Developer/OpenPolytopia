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
  private const uint SUPER_UNIT_REFUND = 5;
  private const uint HEAL_AT_HOME = 4;
  private const uint HEAL_AWAY = 2;

  public static readonly IReadOnlyList<TileActionKind> All = Enum.GetValues<TileActionKind>();

  /// <summary>Whether an action is up to the unit on the tile, and not something done to the land.</summary>
  public static bool IsForTroop(TileActionKind action) => UnitAction.Of(action) != null;

  /// <summary>Whether a player can take an action on a tile, and if not, why.</summary>
  /// <param name="match">The match.</param>
  /// <param name="playerId">Who wants to.</param>
  /// <param name="position">Where.</param>
  /// <param name="action">What.</param>
  public static GameActionResult Check(IMatch match, int playerId, Vector2I position, TileActionKind action) {
    if (!match.IsInside(position)) return GameActionResult.InvalidPosition;
    if (!Enum.IsDefined(action)) return GameActionResult.InvalidParameters;
    var result = LandAction.Of(action)?.Check(match, playerId, position) ?? UnitAction.Of(action)!.Check(match, playerId, position);
    // The new polytaur takes the tile: whoever is on it needs room to step aside.
    if (action == TileActionKind.EnchantAnimal && result == GameActionResult.Ok && match.Troops[position].IsValid() &&
        match.FindRoomNextTo(position, playerId) == null)
      return GameActionResult.TileOccupied;
    if (result != GameActionResult.Ok) return result;
    return match.StarsOf(playerId) < (int)CostOf(match, action)
      ? GameActionResult.NotEnoughStars
      : GameActionResult.Ok;
  }

  public static uint CostOf(IMatch match, TileActionKind action) =>
    UnitAction.Of(action)?.Ship is { } ship ? match.Troops[ship].UpgradeCost : LandAction.Of(action)?.Cost ?? 0;

  /// <summary>The ship a raft becomes with an upgrade.</summary>
  public static TroopType UpgradeOf(TileActionKind action) =>
    UnitAction.Of(action)?.Ship ?? throw new ArgumentOutOfRangeException(nameof(action), action, "not an upgrade");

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

  /// <summary>
  /// The ice that gives way when a unit breaks it: all of it, around the unit and below it. It only holds where somebody stands on it who would
  /// fall in.
  /// </summary>
  public static IEnumerable<Vector2I> IceAround(IMatch match, Vector2I unit) =>
    match.NeighborsOf(unit).Append(unit).Where(tile => match.GetOverlay(tile) == TileOverlay.Ice &&
      (match.Troops[tile] is var troop && !troop.IsValid() || match.Troops[troop.Type].Skills.CanEnter(match.Grid[tile], canClimb: true)));

  /// <summary>Whether two tiles hold units of the same player or team.</summary>
  public static bool IsComrade(IMatch match, Vector2I position, Vector2I other) {
    var (mine, theirs) = (match.Troops[position], match.Troops[other]);
    return theirs.IsValid() &&
           (mine.Player == theirs.Player || match.AreTeammates((int)mine.Player, (int)theirs.Player));
  }
}
