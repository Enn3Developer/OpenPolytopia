namespace OpenPolytopia.Common.Gameplay;

using System.Collections.Generic;
using System.Linq;

/// <summary>Who has won, and whether anybody has.</summary>
internal static class Referee {
  /// <summary>Whether there is nobody left to play against, or somebody has the points that a match for glory is about.</summary>
  public static bool IsDecided(IReadOnlyList<PlayerState> players, GameSettings settings) {
    var alive = players.Where(player => player.Alive).ToList();
    if (alive.Count <= 1 || alive.TrueForAll(player => player.IsTeammateOf(alive[0]) || player == alive[0])) return true;
    return settings is { Mode: GameMode.Glory, GloryScoreTarget: > 0 } &&
           alive.Exists(player => ScoreOf(player, players) >= settings.GloryScoreTarget * TeamOf(player, players).Count());
  }

  /// <summary>
  /// Whoever has the best score, together with their team; the best of the team when it comes to one of them. 0 when nobody is left.
  /// </summary>
  public static int WinnerOf(IReadOnlyList<PlayerState> players) => players.Where(player => player.Alive)
    .OrderByDescending(player => ScoreOf(player, players)).ThenByDescending(player => player.Score).FirstOrDefault()?.Id ?? 0;

  /// <summary>The points of a player, and those of everybody in their team who is still there.</summary>
  private static int ScoreOf(PlayerState player, IReadOnlyList<PlayerState> players) =>
    TeamOf(player, players).Where(member => member.Alive).Sum(member => member.Score);

  private static IEnumerable<PlayerState> TeamOf(PlayerState player, IReadOnlyList<PlayerState> players) =>
    players.Where(other => other == player || other.IsTeammateOf(player));
}
