namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>What somebody misses while they are away: how they left the match, and everything they would have seen since then.</summary>
/// <param name="then">The match in their eyes when they looked away, ready to be sent.</param>
public sealed class Absence(byte[] then) {
  /// <summary>Whoever has missed more than this only gets to see the end of it.</summary>
  private const int MOST_NEWS = 400, MOST_BYTES = 1 << 20;

  private readonly List<byte[]> _news = [];
  private int _size;

  public byte[] Then { get; } = then;
  public IReadOnlyList<byte[]> News => _news;
  public bool IsTooLong => _news.Count >= MOST_NEWS || _size >= MOST_BYTES;

  public void Add(IPacket news) {
    var frame = PacketProtocol.FramePacket(news);
    _news.Add(frame);
    _size += frame.Length;
  }
}

/// <summary>Who isn't looking, and what they will want to know. It's only kept in memory: after a restart it begins again.</summary>
public partial class GameSession {
  private readonly Dictionary<int, Absence> _absences = [];

  /// <summary>The players who are not looking.</summary>
  public int[] Absent => [.. _absences.Keys];

  private void LookAway(int playerId) {
    if (Game.Over || Game[playerId] is not { BotDifficulty: 0 }) _absences.Remove(playerId);
    else _absences[playerId] = new Absence(PacketProtocol.FramePacket(BuildState(playerId)));
  }

  /// <summary>Writes down something that a player would have seen.</summary>
  public void Miss(int playerId, IPacket news) {
    if (!_absences.TryGetValue(playerId, out var absence)) return;
    if (absence.IsTooLong) LookAway(playerId);
    else absence.Add(news);
  }
}
