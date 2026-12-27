namespace OpenPolytopia;

using Common;

/// <summary>
/// What people agree on at a table when a test is about something else: a day for every turn, fog, and whoever wants to may watch.
/// </summary>
internal static class UsualRules {
  public static TableRules For(uint players, uint size) => new LobbyData { MaxPlayers = players, WorldSize = size }.Rules;
}
