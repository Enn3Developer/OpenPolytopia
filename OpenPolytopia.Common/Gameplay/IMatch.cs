namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// A match as the rules see it. The server's <see cref="Game"/> and the client's mirror of it both answer these questions,
/// so what a player is shown and what really happens come from the same code.
/// </summary>
public interface IMatch {
  Grid Grid { get; }
  TroopManager Troops { get; }
  BuildingManager Buildings { get; }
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

  /// <summary>Whether lighthouses and everything about them are in play; without fog there is nothing to find.</summary>
  bool HasLighthouses { get; }
}

/// <summary>A player's achievements, and the income that has nothing to do with land.</summary>
public readonly record struct PlayerProgress(uint Kills, uint PeacefulTurns, uint Lighthouses, uint MonumentsReady,
  uint MonumentsBuilt, int DiplomacyIncome, bool HasCrazyBonus);

/// <summary>Small questions about a match that both sides ask all the time.</summary>
public static class MatchExtensions {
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

  /// <summary>The city standing on a tile, if there is one; neutral villages count.</summary>
  public static CityData? CityAt(this IMatch match, Vector2I position) {
    if (!match.IsInside(position)) return null;
    var tile = match.Grid[position];
    return tile.Kind == TileKind.Village && tile.City != 0 ? tile.GetCustomData<CityData>() : null;
  }

  /// <summary>The most health a troop can have. A ship is as sturdy as whoever is on board.</summary>
  public static uint MaxHpAt(this IMatch match, Vector2I position) {
    var troop = match.Troops[position];
    var type = match.GetTroopNote(position).Carried ?? troop.Type;
    return match.Troops[type].MaxHp + (troop.Veteran ? TroopManager.VETERAN_HP : 0u);
  }

  /// <summary>Whether an enemy unit sits on the city, cutting it off.</summary>
  public static bool IsBesieged(this IMatch match, uint cityId) {
    if (match.FindCityPosition(cityId) is not { } position || match.CityAt(position) is not { Owner: > 0 } city)
      return false;
    var troop = match.Troops[position];
    return troop.IsValid() && !match.AreFriends(city.Owner, (int)troop.Player);
  }

  /// <summary>Whether a player's troop can take the village or the city it stands on.</summary>
  public static GameActionResult CheckCapture(this IMatch match, int playerId, Vector2I position) {
    if (!match.IsInside(position)) return GameActionResult.InvalidPosition;
    var troop = match.Troops[position];
    if (!troop.IsValid()) return GameActionResult.NoTroop;
    if (troop.Player != (uint)playerId) return GameActionResult.NotTroopOwner;
    if (match.CityAt(position) is not { } city || city.Owner == playerId) return GameActionResult.NotACaptureTarget;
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

  /// <summary>A free tile next to a troop where it can step aside.</summary>
  public static Vector2I? FindRoomNextTo(this IMatch match, Vector2I position) {
    var troop = match.Troops[position];
    foreach (var neighbor in match.NeighborsOf(position)) {
      if (match.Troops[neighbor].IsValid() || !match.CanStand((int)troop.Player, troop.Type, neighbor)) continue;
      if (!match.Troops[troop.Type].Skills.Walks() ||
          TroopMovement.FollowsBridges(match.Grid[position], match.Grid[neighbor], neighbor - position))
        return neighbor;
    }
    return null;
  }

  public static int Distance(Vector2I a, Vector2I b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

  /// <summary>The tiles a troop can move to right now, as far as its owner can tell.</summary>
  public static HashSet<Vector2I> ReachableTiles(this IMatch match, TroopMovement movement, Vector2I from,
    byte[] overlays, byte[] statuses) {
    if (!match.IsInside(from)) return [];
    var troop = match.Troops[from];
    if (!troop.IsValid() || !CanStillMove(match, from)) return [];
    var player = (int)troop.Player;
    return movement.ReachableTiles(from, new MovementOptions {
      CanClimb = match.Unlocks(player, TechIds.CLIMBING),
      CanSail = match.Unlocks(player, TechIds.SAILING),
      CanEmbark = true,
      CanDisembark = true,
      AreAllies = (a, b) => match.AreFriends((int)a, (int)b),
      AreAtPeace = (a, b) => match.AreAtPeace((int)a, (int)b),
      TribeOf = id => match.TribeOf((int)id),
      TileOverlays = overlays,
      TroopStatuses = statuses,
      IsExplored = match.ExploredBy(player),
      IsHidden = index => match.IsTroopHiddenFrom(player, match.Grid.IndexToGridPosition(index)),
      Tail = match.GetTroopNote(from).Tail,
    });
  }

  /// <summary>Whether a troop has a move left: its first, or the one that a unit with Escape gets after attacking.</summary>
  public static bool CanStillMove(this IMatch match, Vector2I position) {
    var troop = match.Troops[position];
    return troop.IsValid() && !troop.Moved &&
           (!troop.Attacked || match.Troops[troop.Type].Skills.HasSkill(Skill.Escape)) &&
           !match.GetTroopStatus(position).HasFlag(TroopStatusFlags.Frozen);
  }
}
