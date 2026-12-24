namespace OpenPolytopia;

using System.Collections.Generic;
using Common.Network.Packets;

/// <summary>What happened in a match while the player was away: how it was when they left, and everything they would have seen since.</summary>
/// <param name="gameId">The match.</param>
/// <param name="count">How many news there are.</param>
public sealed class MissedNews(ulong gameId, uint count) {
  public ulong GameId => gameId;
  public GameStatePacket? Then { get; private set; }
  public List<IPacket> News { get; } = [];

  /// <summary>Takes the next packet from the server if it belongs here. The first one that doesn't is the match as it is now.</summary>
  internal bool Take(IPacket packet) {
    if (Then == null) return (Then = packet as GameStatePacket) != null;
    if (News.Count >= count) return false;
    News.Add(packet);
    return true;
  }
}
