namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Common.Network.Packets;

/// <summary>What the player has seen of the land, and the few things that come out of the fog although nobody can see what is in there.</summary>
internal sealed class Fog {
  /// <summary>One bit for every tile that has been seen. In a match without fog there is nothing in here.</summary>
  private byte[] _seen = [];
  private HashSet<uint> _ruins = [], _smoke = [], _held = [];
  /// <summary>Units of the player on land that others have never seen: who they are, one bit each.</summary>
  private Dictionary<uint, uint> _unseen = [];

  /// <summary>Whether there is any.</summary>
  public bool IsThere { get; private set; }

  public void Load(GameStatePacket match) {
    _seen = [.. match.FogMask];
    IsThere = match.FogEnabled && _seen.Length > 0;
    Hear(match.SensedRuins, match.Smoke, match.HeldTiles, match.UnseenUnits);
  }

  /// <summary>The server only talks about tiles that somebody on this side has seen.</summary>
  public void Lift(GameUpdate update) {
    foreach (var index in update.Tiles.Select(tile => tile.Index)) {
      if (index >> 3 < _seen.Length) _seen[index >> 3] |= (byte)(1 << (int)(index & 7));
    }
    Hear(update.SensedRuins, update.Smoke, update.HeldTiles, update.UnseenUnits);
  }

  private void Hear(uint[] ruins, uint[] smoke, uint[] held, uint[] unseen) =>
    (_ruins, _smoke, _held, _unseen) = ([.. ruins], [.. smoke], [.. held], unseen.ToDictionary(entry => entry >> 16, entry => entry & 0xFFFF));

  public bool IsLifted(uint index) => !IsThere || (index >> 3 < _seen.Length && (_seen[index >> 3] & (1 << (int)(index & 7))) != 0);

  /// <summary>Whether the player's tribe can feel a ruin there.</summary>
  public bool HasRuin(uint index) => _ruins.Contains(index);
  /// <summary>Whether smoke comes out of it, because an enemy sits on a city there.</summary>
  public bool Smokes(uint index) => _smoke.Contains(index);
  /// <summary>Whether somebody in there makes the units of the player stop on a tile.</summary>
  public bool Holds(uint index) => _held.Contains(index);
  /// <summary>Whether another player has never seen the land where a unit of ours is.</summary>
  public bool HidesFrom(int player, uint index) => _unseen.TryGetValue(index, out var blind) && (blind & (1u << (player - 1))) != 0;
}
