namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Common.Network.Packets;

/// <summary>What the people at the table are called, and who comes before whom.</summary>
internal static class People {
  public static string NameOf(GamePlayerData? player) => player == null ? "Unknown" : NameOf(player.Name, player.PlayerId);

  /// <summary>The same for who isn't in the match any more, or never was: whoever has no name has a number.</summary>
  public static string NameOf(string? name, uint id) => string.IsNullOrWhiteSpace(name) ? $"Player {id}" : name;

  public static string NameOf(ClientGameState state, uint id) => NameOf(state.GetPlayer(id)?.Name, id);

  /// <summary>Whoever has won comes first, then the ones who are still there, by their points.</summary>
  public static List<GamePlayerData> Ranked(ClientGameState state) => [.. state.Players
    .OrderByDescending(player => player.PlayerId == state.Winner && state.Winner != 0)
    .ThenByDescending(player => player.Alive)
    .ThenByDescending(player => player.Score)
    .ThenBy(player => player.PlayerId)];
}
