namespace OpenPolytopia.Common.Gameplay;

using Godot;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// The board in front of somebody who goes through a recording: that only says what changes, and the rest has to be there already.
/// </summary>
/// <param name="size">Tiles on each side.</param>
public sealed class ReplayBoard(uint size) {
  private readonly Tile[] _tiles = new Tile[size * size];
  private readonly TroopData[] _troops = new TroopData[size * size];
  private readonly TileOverlay[] _overlays = new TileOverlay[size * size];

  /// <summary>How many tiles there are.</summary>
  public int Count => _tiles.Length;

  public Tile TileAt(uint index) => _tiles[index];
  public TroopData TroopAt(uint index) => _troops[index];
  public TileOverlay OverlayAt(uint index) => _overlays[index];

  public uint IndexOf(Vector2I position) => ((uint)position.Y * size) + (uint)position.X;
  public Vector2I PositionOf(uint index) => new((int)(index % size), (int)(index / size));
  public bool IsInside(Vector2I position) => (uint)position.X < size && (uint)position.Y < size;

  /// <summary>Puts a tile as it is after something has happened.</summary>
  public void Lay(TileUpdate update) => (_tiles[update.Index], _troops[update.Index], _overlays[update.Index]) =
    (new Tile { Raw = update.Tile }, new TroopData { Raw = update.Troop }, (TileOverlay)update.Overlay);
}
