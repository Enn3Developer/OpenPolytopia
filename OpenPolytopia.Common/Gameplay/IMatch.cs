namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// A match as the rules see it. The server's <see cref="Game"/> and the client's mirror of it both answer these questions,
/// so what a player is shown and what really happens come from the same code.
/// </summary>
public interface IMatch {
  Grid Grid { get; }
  TroopManager Troops { get; }
  BuildingCatalog Buildings { get; }
  uint Turn { get; }

  TileOverlay GetOverlay(Vector2I position);
  TroopStatusFlags GetTroopStatus(Vector2I position);
  TroopNote GetTroopNote(Vector2I position);
  /// <summary>The turn a building went up; 0 when there is none, or nobody remembers.</summary>
  uint GetBuiltTurn(Vector2I position);

  CityData? FindCity(uint cityId);
  Vector2I? FindCityPosition(uint cityId);
  IEnumerable<uint> CityIdsOf(int playerId);

  TribeType TribeOf(int playerId);
  int StarsOf(int playerId);
  /// <summary>What a player has achieved so far, or null when there is no such player.</summary>
  PlayerProgress? ProgressOf(int playerId);
  /// <summary>Whether a player has a technology, or its tribe's own version of it.</summary>
  bool Unlocks(int playerId, string techId);
  /// <summary>Technologies a player has, out of how many there are.</summary>
  (uint Known, uint Total) TechCountOf(int playerId);

  bool AreTeammates(int a, int b);
  bool AreAtPeace(int a, int b);
  bool IsAttackLocked(int attackerId, int targetId);

  /// <summary>Tells which tiles a player has seen.</summary>
  Func<uint, bool> ExploredBy(int playerId);
  bool IsTroopHiddenFrom(int viewerId, Vector2I position);
  /// <summary>Whether the people of the unit on a tile know how to make the most of the land there, see <see cref="Combat.CoverAt"/>.</summary>
  bool IsCovered(Vector2I position);
  /// <summary>Whether somebody in the fog makes the units of a player stop on a tile; a match that knows everybody doesn't need it.</summary>
  Func<uint, bool>? HeldFromFog(int playerId);

  /// <summary>Whether lighthouses and everything about them are in play; without fog there is nothing to find.</summary>
  bool HasLighthouses { get; }
}

/// <summary>A player's achievements, and the income that has nothing to do with land.</summary>
public readonly record struct PlayerProgress(uint Kills, uint PeacefulTurns, uint Converts, uint Lighthouses, uint MonumentsReady,
  uint MonumentsBuilt, int DiplomacyIncome, bool HasCrazyBonus);

/// <summary>Small questions about a match that both sides ask all the time.</summary>
public static class MatchExtensions {
  /// <summary>Where a unit looks when it stands in the very middle of the map.</summary>
  private static readonly Vector2I _southEast = new(1, 1);

  public static bool IsInside(this IMatch match, Vector2I position) =>
    (uint)position.X < match.Grid.Size && (uint)position.Y < match.Grid.Size;

  /// <summary>The same player, a teammate, or somebody at peace.</summary>
  public static bool AreFriends(this IMatch match, int a, int b) =>
    a == b || match.AreTeammates(a, b) || match.AreAtPeace(a, b);

  public static IEnumerable<Vector2I> NeighborsOf(this IMatch match, Vector2I position) {
    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        if (dx == 0 && dy == 0) continue;
        var neighbor = position + new Vector2I(dx, dy);
        if (match.IsInside(neighbor)) yield return neighbor;
      }
    }
  }

  /// <summary>All the tiles up to some steps away from another one, and that one as well, row by row.</summary>
  public static IEnumerable<Vector2I> TilesAround(this IMatch match, Vector2I center, int radius) {
    for (var dy = -radius; dy <= radius; dy++) {
      for (var dx = -radius; dx <= radius; dx++) {
        var tile = center + new Vector2I(dx, dy);
        if (match.IsInside(tile)) yield return tile;
      }
    }
  }

  /// <summary>The city standing on a tile, if there is one; neutral villages count.</summary>
  public static CityData? CityAt(this IMatch match, Vector2I position) {
    if (!match.IsInside(position)) return null;
    var tile = match.Grid[position];
    return tile.Kind == TileKind.Village && tile.City != 0 ? tile.GetCustomData<CityData>() : null;
  }

  /// <summary>
  /// Whether a city takes orders from a player, and if not, why. About what they haven't seen they only hear that there is no such place:
  /// otherwise one could find everybody by trying.
  /// </summary>
  public static GameActionResult CheckOwnCity(this IMatch match, int playerId, Vector2I position) {
    var city = match.CityAt(position);
    if (city is { } own && own.Owner == playerId) return GameActionResult.Ok;
    if (!match.IsInside(position) || !match.ExploredBy(playerId)(match.Grid.GridPositionToIndex(position))) return GameActionResult.InvalidPosition;
    return city == null ? GameActionResult.NotACity : GameActionResult.CityNotOwned;
  }

  /// <summary>The most health a troop can have. A ship is as sturdy as whoever is on board.</summary>
  public static uint MaxHpAt(this IMatch match, Vector2I position) =>
    match.Troops.MaxHpOf(match.Troops[position], match.GetTroopNote(position).Carried);

  /// <summary>Whether an enemy unit sits on the city, cutting it off.</summary>
  public static bool IsBesieged(this IMatch match, uint cityId) {
    if (match.FindCityPosition(cityId) is not { } position || match.CityAt(position) is not { Owner: > 0 } city)
      return false;
    var troop = match.Troops[position];
    return troop.IsValid() && !match.AreFriends(city.Owner, (int)troop.Player);
  }

  /// <summary>Whether an enemy stands on a tile, as far as a player can see: nobody works the land below their feet.</summary>
  public static bool IsHeldByEnemy(this IMatch match, int playerId, Vector2I position) {
    var troop = match.Troops[position];
    return troop.IsValid() && !match.AreFriends(playerId, (int)troop.Player) && !match.IsTroopHiddenFrom(playerId, position);
  }

  /// <summary>Whether a player's troop can take the village or the city it stands on.</summary>
  public static GameActionResult CheckCapture(this IMatch match, int playerId, Vector2I position) {
    if (!match.IsInside(position)) return GameActionResult.InvalidPosition;
    var troop = match.Troops[position];
    if (!troop.IsValid()) return GameActionResult.NoTroop;
    if (troop.Player != (uint)playerId) return GameActionResult.NotTroopOwner;
    if (match.CityAt(position) is not { } city || city.Owner == playerId) return GameActionResult.NotACaptureTarget;
    // A segment in a city cuts it off, but it takes a head to give orders.
    if (troop.Type == TroopType.Segment) return GameActionResult.InvalidTroopType;
    if (city.Owner != 0 && (match.AreFriends(playerId, city.Owner) || match.IsAttackLocked(playerId, city.Owner)))
      return GameActionResult.DiplomacyBlocked;
    return match.IsFresh(position) ? GameActionResult.Ok : GameActionResult.TroopAlreadyActed;
  }

  /// <summary>Whether a unit still has its whole turn ahead.</summary>
  public static bool IsFresh(this IMatch match, Vector2I position) {
    var troop = match.Troops[position];
    return troop.IsValid() && !troop.Moved && !troop.Attacked &&
           !match.GetTroopStatus(position).HasFlag(TroopStatusFlags.Frozen);
  }

  /// <summary>Whether a kind of unit could stand on a tile, whoever is there now.</summary>
  public static bool CanStand(this IMatch match, int playerId, TroopType type, Vector2I position) {
    var tile = match.Grid[position];
    return (tile.Kind != TileKind.Village || tile.Owner == 0 || !match.AreAtPeace(playerId, tile.Owner)) &&
           match.Troops[type].Skills.CanEnter(tile, match.Unlocks(playerId, TechIds.CLIMBING),
             match.Unlocks(playerId, TechIds.SAILING), match.GetOverlay(position));
  }

  /// <summary>Whether the people of a player have ships at all: Polaris walk over the ice, and others fly or swim.</summary>
  public static bool HasShips(this IMatch match, int playerId) =>
    match.Buildings[BuildingType.Port]?.IsFor(match.TribeOf(playerId)) ?? false;

  /// <summary>
  /// Whether the people of a player know their way around a port, whoever it belongs to: only those who could build one do.
  /// </summary>
  public static bool CanEmbark(this IMatch match, int playerId) => match.HasShips(playerId) &&
    (match.Buildings[BuildingType.Port]!.TechFor(match.TribeOf(playerId)) is not { } tech || match.Unlocks(playerId, tech));

  /// <summary>
  /// Whether a troop would find room on board. A centipede doesn't, with everything that it drags behind it and whoever it belongs to by
  /// now: its tail would be pulled through the sea.
  /// </summary>
  public static bool FitsOnAShip(this IMatch match, Vector2I position) => match.GetTroopNote(position).Tail == 0;

  /// <summary>Whether a unit of a player goes aboard on a tile. In a frozen port it only stands on the ice.</summary>
  public static bool EmbarksAt(this IMatch match, int playerId, TroopType type, Vector2I position) =>
    match.Troops[type].Skills.Walks() && match.GetOverlay(position) != TileOverlay.Ice && match.CanEmbark(playerId) &&
    TroopMovement.IsFriendlyPort(match.Grid[position], (uint)playerId, (a, b) => match.AreFriends((int)a, (int)b));

  /// <summary>The way a troop looks: where its last step or blow went, or towards the middle of the map if it is new.</summary>
  public static Vector2I FacingAt(this IMatch match, Vector2I position) {
    var facing = match.GetTroopNote(position).Facing;
    if (facing == Vector2I.Zero) facing = Compass.TowardsCenter(position, match.Grid.Size);
    return facing == Vector2I.Zero ? _southEast : facing;
  }

  /// <summary>
  /// The tile where a troop ends up when somebody else appears on its own: straight ahead if they are on the same side,
  /// straight back if they aren't. When that is taken it goes as little out of its way as it can, to the left first.
  /// </summary>
  public static Vector2I? FindRoomNextTo(this IMatch match, Vector2I position, int newcomer) {
    var troop = match.Troops[position];
    var player = (int)troop.Player;
    var skills = match.Troops[troop.Type].Skills;
    var facing = match.FacingAt(position);
    var free = Compass.FanOut(player == newcomer ? facing : -facing).Select(way => position + way)
      .Where(at => match.IsInside(at) && !match.Troops[at].IsValid()).ToList();
    foreach (var at in free) {
      if (match.CanStand(player, troop.Type, at) &&
          (!skills.Walks() || TroopMovement.FollowsBridges(match.Grid[position], match.Grid[at], at - position)))
        return at;
    }
    // A ship runs aground only when there is no water left around it.
    foreach (var at in free) {
      if (match.CanLand(position, at)) return at;
    }
    return null;
  }

  /// <summary>Whether whoever is on board of the ship on a tile could get off on another one, be it land or ice.</summary>
  public static bool CanLand(this IMatch match, Vector2I ship, Vector2I at) {
    var troop = match.Troops[ship];
    return match.Troops[troop.Type].Skills.HasSkill(Skill.Carry) && TroopMovement.IsLanding(match.Grid[at], match.GetOverlay(at)) &&
           match.CanStand((int)troop.Player, match.GetTroopNote(ship).Carried ?? TroopType.Warrior, at);
  }

  public static int Distance(Vector2I a, Vector2I b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

  /// <summary>The tiles a troop can move to right now, as far as its owner can tell.</summary>
  public static HashSet<Vector2I> ReachableTiles(this IMatch match, TroopMovement movement, Vector2I from,
    byte[] overlays, byte[] statuses) =>
    match.IsInside(from) && match.CanStillMove(from)
      ? movement.ReachableTiles(from, match.MovementOf(from, overlays, statuses))
      : [];

  /// <summary>
  /// The tiles a troop could move to if its whole turn was ahead, as far as somebody else can tell. What its people have learned is their
  /// own business: whoever has to fear them had better think that they know their way over mountains and water.
  /// </summary>
  /// <param name="match">The match, as they know it.</param>
  /// <param name="movement">How troops move.</param>
  /// <param name="from">Where the troop is.</param>
  /// <param name="overlays">What lies on the tiles.</param>
  /// <param name="statuses">What has happened to the troops.</param>
  /// <param name="isKnown">Whether they have seen a tile.</param>
  public static HashSet<Vector2I> ImagineReach(this IMatch match, TroopMovement movement, Vector2I from, byte[] overlays, byte[] statuses,
    Func<uint, bool> isKnown) =>
    match.IsInside(from) && match.Troops[from].IsValid() && !match.GetTroopNote(from).Dragged && !match.GetTroopStatus(from).HasFlag(TroopStatusFlags.Frozen)
      ? movement.ReachableTiles(from, match.MovementOf(from, overlays, statuses) with {
        IsExplored = isKnown,
        IsHeldFromFog = null,
        CanClimb = true,
        CanSail = true,
        CanGlide = match.TribeOf((int)match.Troops[from].Player).Glides(),
        CanEmbark = match.FitsOnAShip(from) && match.HasShips((int)match.Troops[from].Player),
      })
      : [];

  /// <summary>The way a troop takes to a tile that it can reach, step by step.</summary>
  public static List<Vector2I> FindPath(this IMatch match, TroopMovement movement, Vector2I from, Vector2I to,
    byte[] overlays, byte[] statuses) =>
    match.IsInside(from) && match.CanStillMove(from)
      ? movement.FindPath(from, to, match.MovementOf(from, overlays, statuses))
      : [];

  /// <summary>Everything about the owner of a troop, and about the match, that decides where it can go.</summary>
  private static MovementOptions MovementOf(this IMatch match, Vector2I from, byte[] overlays, byte[] statuses) {
    var player = (int)match.Troops[from].Player;
    return new MovementOptions {
      CanClimb = match.Unlocks(player, TechIds.CLIMBING),
      CanSail = match.Unlocks(player, TechIds.SAILING),
      CanGlide = match.TribeOf(player).Glides() && match.Unlocks(player, TechIds.AQUATISM),
      CanEmbark = match.CanEmbark(player) && match.FitsOnAShip(from),
      CanDisembark = true,
      AreAllies = (a, b) => match.AreFriends((int)a, (int)b),
      AreAtPeace = (a, b) => match.AreAtPeace((int)a, (int)b),
      TribeOf = id => match.TribeOf((int)id),
      TileOverlays = overlays,
      TroopStatuses = statuses,
      IsExplored = match.ExploredBy(player),
      IsHidden = index => match.IsTroopHiddenFrom(player, match.Grid.IndexToGridPosition(index)),
      IsHeldFromFog = match.HeldFromFog(player),
      Tail = match.GetTroopNote(from).Tail,
    };
  }

  /// <summary>Whether a troop has a move left: its first, or the one that a unit with Escape gets after attacking.</summary>
  public static bool CanStillMove(this IMatch match, Vector2I position) {
    var troop = match.Troops[position];
    return troop.IsValid() && !troop.Moved && !match.GetTroopNote(position).Dragged &&
           (!troop.Attacked || match.Troops[troop.Type].Skills.HasSkill(Skill.Escape)) &&
           !match.GetTroopStatus(position).HasFlag(TroopStatusFlags.Frozen);
  }
}
