namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Remembers what the board was like, to tell what has changed since then.</summary>
internal sealed class BoardMemory {
  private readonly Game _game;
  private readonly TileLook[] _looks;
  /// <summary>What the tiles that have changed the last time were like before.</summary>
  private readonly Dictionary<uint, TileLook> _before = [];
  /// <summary>The tiles that have changed the last time for everybody, and not just for who stands on them.</summary>
  private readonly HashSet<uint> _changedLand = [];

  public BoardMemory(Game game) {
    _game = game;
    _looks = new TileLook[game.Grid.Size * game.Grid.Size];
    for (var i = 0u; i < _looks.Length; i++) _looks[i] = TileLook.At(game, i);
  }

  /// <summary>What has changed since the last time that somebody asked. From now on it's known.</summary>
  public List<TileUpdate> TakeChanges() {
    _changedLand.Clear();
    _before.Clear();
    List<TileUpdate> changes = [];
    for (var i = 0u; i < _looks.Length; i++) {
      var (before, now) = (_looks[i], TileLook.At(_game, i));
      if (now == before) continue;
      changes.Add(now.ToUpdate(i));
      (_before[i], _looks[i]) = (before, now);
      // Somebody unseen gives nothing away, unless they came out of nowhere or left something behind.
      if (!now.HasSameLandAs(before) || now.Troop == 0 || !WasHereBefore(before.Troop, now.Troop)) _changedLand.Add(i);
    }
    return changes;
  }

  private static bool WasHereBefore(uint before, uint after) => before != 0 && new TroopData { Raw = before } is var then &&
    new TroopData { Raw = after } is var now && then.Player == now.Player && then.Type == now.Type;

  /// <summary>Whether everybody who sees the tile can tell that something has happened there the last time.</summary>
  public bool HasLandChanged(uint index) => _changedLand.Contains(index);

  /// <summary>What a tile was like before the last changes; null if it isn't one of them.</summary>
  public TileLook? Before(uint index) => _before.TryGetValue(index, out var look) ? look : null;
}
