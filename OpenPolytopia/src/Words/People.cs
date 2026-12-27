namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Common.Network.Packets;

/// <summary>What the people at the table are called, and who comes before whom.</summary>
internal static class People {
  public static string NameOf(GamePlayerData? player) =>
    player == null ? "Unknown" : string.IsNullOrWhiteSpace(player.Name) ? $"Player {player.PlayerId}" : player.Name;

  /// <summary>Whoever has won comes first, then the ones who are still there, by their points.</summary>
  public static List<GamePlayerData> Ranked(ClientGameState state) => [.. state.Players
    .OrderByDescending(player => player.PlayerId == state.Winner && state.Winner != 0)
    .ThenByDescending(player => player.Alive)
    .ThenByDescending(player => player.Score)
    .ThenBy(player => player.PlayerId)];
}
