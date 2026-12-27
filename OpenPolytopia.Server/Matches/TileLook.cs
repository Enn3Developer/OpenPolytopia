namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// All that there is to see on a tile: the land, what lies over it, when its building went up, and who stands on it and how they are.
/// </summary>
internal readonly record struct TileLook(ulong Tile, byte Overlay, uint BuiltTurn, uint Troop, byte Status, uint Note) {
  public static TileLook At(Game game, uint index) {
    var cover = game.IsCovered(game.Grid.IndexToGridPosition(index)) ? TroopStatusFlags.Covered : TroopStatusFlags.None;
    return new TileLook(game.Grid[index].Raw, (byte)game.Board.GetOverlay(index), game.Board.GetBuiltTurn(index), game.Troops[index].Raw,
      (byte)(game.Board.GetTroopStatus(index) | cover), game.Board.GetTroopNote(index).Raw);
  }

  public static TileLook Of(TileUpdate tile) => new(tile.Tile, tile.Overlay, tile.BuiltTurn, tile.Troop, tile.TroopStatus, tile.TroopNote);

  /// <summary>The same tile as if nobody was there.</summary>
  public TileLook WithoutTroop() => this with { Troop = 0, Status = 0, Note = 0 };
  public bool HasSameLandAs(TileLook other) => WithoutTroop() == other.WithoutTroop();

  public TileUpdate ToUpdate(uint index) => new() {
    Index = index, Tile = Tile, Overlay = Overlay, BuiltTurn = BuiltTurn, Troop = Troop, TroopStatus = Status, TroopNote = Note
  };

  /// <summary>Clears the whole board of a packet, for the tiles that <see cref="PutInto"/> lays on it.</summary>
  public static void MakeRoom(GameStatePacket state) {
    var tiles = state.WorldSize * state.WorldSize;
    (state.Tiles, state.TileOverlays, state.BuiltTurns) = (new ulong[tiles], new byte[tiles], new uint[tiles]);
    (state.Troops, state.TroopStatuses, state.TroopNotes) = (new uint[tiles], new byte[tiles], new uint[tiles]);
  }

  public void PutInto(GameStatePacket state, uint index) {
    (state.Tiles[index], state.TileOverlays[index], state.BuiltTurns[index]) = (Tile, Overlay, BuiltTurn);
    (state.Troops[index], state.TroopStatuses[index], state.TroopNotes[index]) = (Troop, Status, Note);
  }
}
