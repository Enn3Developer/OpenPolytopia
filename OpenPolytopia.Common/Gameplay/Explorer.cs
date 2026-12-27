namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Where the explorer of a player went, from the tile it came out of.</summary>
public sealed record ExplorerTrail(int Player, IReadOnlyList<Vector2I> Tiles);

/// <summary>Explorers: they come out of a city or a ruin, walk into the unknown on their own, and are never seen again.</summary>
internal static class Explorer {
  private const int STEPS = 15;
  /// <summary>How many steps ahead an explorer looks for fog, beyond the next one.</summary>
  private const int FORESIGHT = 3;

  // The lower the score of a tile, the better: every tile of fog that it uncovers takes some points off.
  private const int NO_FOG_SCORE = 1000;
  private const int FOG_SCORE = 183;
  private const int FOG_TILE_SCORE = 10;
  private const int LIGHTHOUSE_SCORE = 33;
  private const int STEP_SCORE = 100;
  private const int FOOTSTEP_SCORE = 5;
  /// <summary>Five tiles at once would always send an explorer along the diagonals.</summary>
  private const int MOST_FOG_TILES = 4;

  /// <summary>
  /// At every step an explorer goes for the closest fog it can walk to. Between tiles just as close it picks the one that uncovers more,
  /// better still if a lighthouse is behind it, and then whichever. With no fog within reach it wanders, trying not to walk back.
  /// </summary>
  public static ExplorerTrail Run(Game game, PlayerState player, Vector2I start) {
    var at = start;
    List<Vector2I> trail = [start];
    game.RevealAround(player, at, SightAt(game, at));
    for (var step = 0; step < STEPS; step++) {
      var scores = ScoreFogAround(game, player, at);
      var ways = game.NeighborsOf(at).Where(way => CanEnter(game, player, way))
        .Select(way => (Tile: way, Score: scores.GetValueOrDefault(way, NO_FOG_SCORE) + (trail.Contains(way) ? FOOTSTEP_SCORE : 0)))
        .ToList();
      if (ways.Count == 0) break;
      var best = ways.Min(way => way.Score);
      var equals = ways.Where(way => way.Score == best).ToList();
      at = equals[game.Random.Next(equals.Count)].Tile;
      trail.Add(at);
      game.RevealAround(player, at, SightAt(game, at));
    }
    return new ExplorerTrail(player.Id, trail);
  }

  private static int SightAt(Game game, Vector2I position) => game.Grid[position].Kind == TileKind.Mountain ? 2 : 1;

  /// <summary>Scores the tiles around an explorer: the ones next to the fog, and the ones that lead there.</summary>
  private static Dictionary<Vector2I, int> ScoreFogAround(Game game, PlayerState player, Vector2I explorer) {
    var isExplored = game.ExploredBy(player.Id);
    bool IsKnown(Vector2I tile) => isExplored(game.Grid.GridPositionToIndex(tile));

    var scores = new Dictionary<Vector2I, int>();
    foreach (var tile in game.TilesAround(explorer, FORESIGHT + 1)) {
      if (tile == explorer || !IsKnown(tile) || !CanEnter(game, player, tile)) continue;
      var fog = game.NeighborsOf(tile).Where(next => !IsKnown(next)).ToList();
      if (fog.Count == 0) continue;
      scores[tile] = FOG_SCORE - (FOG_TILE_SCORE * Math.Min(fog.Count, MOST_FOG_TILES)) -
                     (fog.Exists(next => Monuments.LighthouseAt(game, next) != 0) ? LIGHTHOUSE_SCORE : 0);
    }

    var edge = scores.Keys.ToList();
    for (var step = 0; step < FORESIGHT; step++) {
      var farther = new Dictionary<Vector2I, int>();
      foreach (var tile in edge) {
        foreach (var next in game.NeighborsOf(tile)) {
          var score = scores[tile] + STEP_SCORE;
          if (!scores.ContainsKey(next) && score < farther.GetValueOrDefault(next, NO_FOG_SCORE) && IsKnown(next) &&
              CanEnter(game, player, next))
            farther[next] = score;
        }
      }
      foreach (var (tile, score) in farther) scores[tile] = score;
      edge = [.. farther.Keys];
    }
    return scores;
  }

  /// <summary>Explorers walk past everybody, but they need to know how to climb and how to swim.</summary>
  private static bool CanEnter(Game game, PlayerState player, Vector2I position) {
    var tile = game.Grid[position];
    var isBridged = tile.Roads || game.GetOverlay(position) is TileOverlay.Ice or TileOverlay.Algae;
    return tile.Kind switch {
      TileKind.Mountain => player.TechTree.Unlocks(TechIds.CLIMBING),
      TileKind.Water => isBridged || player.TechTree.Unlocks(TechIds.FISHING),
      TileKind.Ocean => isBridged || player.TechTree.Unlocks(TechIds.SAILING),
      _ => true,
    };
  }
}
