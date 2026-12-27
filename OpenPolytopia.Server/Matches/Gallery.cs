namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// Where people stand who only watch a match. If the table has wanted it like that they see everything two turns late, so that nobody can
/// whisper anything to the players.
/// </summary>
internal sealed class Gallery {
  private const int DELAY = 2;
  /// <summary>More than these nobody will ever need.</summary>
  private const int MOST_PICTURES = DELAY + 2;

  private readonly HashSet<uint> _connections = [];
  /// <summary>What the match was like when each of the last turns began, the oldest one first.</summary>
  private readonly List<GameStatePacket> _pictures = [];

  public IReadOnlyCollection<uint> Connections => _connections;
  public bool Add(uint connection) => _connections.Add(connection);
  public bool Remove(uint connection) => _connections.Remove(connection);
  public bool Has(uint connection) => _connections.Contains(connection);

  /// <summary>Everybody who was there comes back, and nobody else is.</summary>
  public void Restore(IEnumerable<uint> connections) {
    _connections.Clear();
    _connections.UnionWith(connections);
  }

  public bool HasPictureOf(uint turn) => _pictures.Exists(picture => picture.Turn == turn);

  /// <summary>Keeps what the match is like now for later.</summary>
  public void Keep(GameStatePacket picture) {
    (picture.IsSpectator, picture.SpectatorDelayed) = (true, true);
    _pictures.Add(picture);
    if (_pictures.Count > MOST_PICTURES) _pictures.RemoveAt(0);
  }

  /// <summary>What they may see in a turn. In the beginning they have to wait in front of the first picture.</summary>
  public GameStatePacket PictureFor(uint turn) => _pictures.FindLast(picture => picture.Turn + DELAY <= turn) ?? _pictures[0];
}
