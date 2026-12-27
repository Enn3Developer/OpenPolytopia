namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What a player knows of the board, and the little that gets through to them from the fog.</summary>
public static class Sight {
  /// <summary>How far somebody has to be from a unit in hiding so that it can feel safe, unless they know what to look for.</summary>
  private const int HIDING_DISTANCE = 1;
  private const int DETECTION_DISTANCE = 2;

  /// <summary>The tiles that a player has seen, or anybody in their team.</summary>
  public static HashSet<uint> GetVisibleTiles(this Game game, int viewerId) {
    if (game[viewerId] is not { } viewer) return [];
    if (viewer.TeamId == 0) return viewer.ExploredTiles;
    var union = new HashSet<uint>();
    foreach (var player in game.Players) {
      if (player.TeamId == viewer.TeamId) union.UnionWith(player.ExploredTiles);
    }
    return union;
  }

  /// <summary>Whether a unit hides from a player, and nobody of theirs is close enough to notice.</summary>
  public static bool IsHidden(Game game, int viewerId, Vector2I position) {
    if (!game.IsInside(position) || game.Troops[position] is var troop && !troop.IsValid()) return false;
    if (!game.Troops[troop.Type].Skills.HasSkill(Skill.Hide)) return false;
    if (viewerId == (int)troop.Player || game.AreTeammates(viewerId, (int)troop.Player)) return false;
    foreach (var tile in game.TilesAround(position, DETECTION_DISTANCE)) {
      var other = game.Troops[tile];
      if (tile == position || !other.IsValid() || ((int)other.Player != viewerId && !game.AreTeammates(viewerId, (int)other.Player)))
        continue;
      if (MatchExtensions.Distance(tile, position) <= HIDING_DISTANCE || game.Troops[other.Type].Skills.HasSkill(Skill.Detect))
        return false;
    }
    return true;
  }

  /// <summary>The ruins that a player can tell from the fog over them: magic calls to some, and to nobody else.</summary>
  public static IEnumerable<uint> SensedRuins(this Game game, int playerId) {
    if (game[playerId] is not { } player || !player.Tribe.FeelsMagic()) yield break;
    var seen = game.GetVisibleTiles(playerId);
    for (var index = 0u; index < game.Grid.Size * game.Grid.Size; index++) {
      if (game.Grid[index].Ruin && !seen.Contains(index)) yield return index;
    }
  }

  /// <summary>
  /// Cities in the fog that an enemy is sitting on. The smoke can be seen from the other end of the map, and it's all that a player gets to
  /// know: not whose city it is, and not who is there. Whoever hides doesn't light a fire.
  /// </summary>
  public static IEnumerable<uint> SmokeInTheFog(this Game game, int playerId) {
    if (game[playerId] is null) yield break;
    var seen = game.GetVisibleTiles(playerId);
    foreach (var index in game.Cities.Cities) {
      if (!seen.Contains(index) && game.IsBesieged((uint)game.Grid[index].City) &&
          !game.IsTroopHiddenFrom(playerId, game.Grid.IndexToGridPosition(index)))
        yield return index;
    }
  }

  /// <summary>
  /// The tiles that a player has seen where their units have to stop, because of somebody next to them who is still in the fog. It's all
  /// they get to know.
  /// </summary>
  public static HashSet<uint> TilesHeldFromFog(this Game game, int playerId) {
    var held = new HashSet<uint>();
    if (game[playerId] is null) return held;
    var seen = game.GetVisibleTiles(playerId);
    foreach (var (index, troop) in game.Troops.Troops()) {
      if (seen.Contains(index) || troop.Type == TroopType.Segment || game.AreFriends(playerId, (int)troop.Player)) continue;
      var position = game.Grid.IndexToGridPosition(index);
      if (game.IsTroopHiddenFrom(playerId, position)) continue;
      foreach (var neighbor in game.NeighborsOf(position)) {
        if (game.Grid.GridPositionToIndex(neighbor) is var tile && seen.Contains(tile)) held.Add(tile);
      }
    }
    return held;
  }

  /// <summary>
  /// Where the units of a player stand on land that others have never seen: they don't strike back at what comes out of the fog. Every
  /// number is a tile, and in its lower half there is a bit for everybody who doesn't know it. That is only said of opponents with a unit
  /// that the player can see, and that this one could hit from where it is: where the others have been is their own business.
  /// </summary>
  public static IEnumerable<uint> UnseenUnits(this Game game, int playerId) {
    var seen = game.GetVisibleTiles(playerId);
    var known = new Dictionary<int, HashSet<uint>>();
    foreach (var (index, troop) in game.Troops.Troops()) {
      if (troop.Player != (uint)playerId) continue;
      var blind = 0u;
      foreach (var tile in game.TilesAround(game.Grid.IndexToGridPosition(index), (int)game.Troops[troop.Type].Range)) {
        if (!game.Troops[tile].IsValid() || !seen.Contains(game.Grid.GridPositionToIndex(tile)) || game.IsTroopHiddenFrom(playerId, tile))
          continue;
        var other = (int)game.Troops[tile].Player;
        if (game.AreFriends(playerId, other)) continue;
        if (!known.TryGetValue(other, out var tiles)) known[other] = tiles = game.GetVisibleTiles(other);
        if (!tiles.Contains(index)) blind |= 1u << (other - 1);
      }
      if (blind != 0) yield return (index << 16) | blind;
    }
  }
}
