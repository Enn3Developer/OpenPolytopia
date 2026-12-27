namespace OpenPolytopia;

using Common;
using Godot;
using static BoardSpace;

/// <summary>What everybody who works on a tile needs to know about it.</summary>
internal readonly record struct Site(ClientGameState State, Vector2I Pos, Tile Tile, uint Hash, bool Occupied) {
  /// <summary>Whether it's land below the sea, and how far the water has closed over it.</summary>
  public bool IsWet { get; init; }
  public float Fill { get; init; } = 1f;
  /// <summary>What lies on it, as far as anybody can see.</summary>
  public TileOverlay Cover { get; init; }
  public Vector3 Top => TileOrigin(Pos) + new Vector3(0f, IsWet ? WATER_TOP_Y : TileTopY(Tile.Kind), 0f);
  /// <summary>How much higher than that things stand, because of what lies there.</summary>
  public float Rise => OverlayRise(Cover);
  public string Biome => ModelFiles.OfTribe(Tile.Biome);
  public Color Owner => State.ColorOf((uint)Tile.Owner);

  /// <summary>
  /// Where buildings stand, and how large they are: they make room when a piece is on the same tile. Roads go through below them, and
  /// <c>ModelForge --check</c> looks whether one comes out: whoever changes these numbers changes them in its <c>Roads.cs</c>, too.
  /// </summary>
  public Vector3 BuildingSpot => Occupied ? new Vector3(-0.15f, Rise, -0.15f) : new Vector3(0f, Rise, 0f);
  public float BuildingSize => Occupied ? 0.72f : 0.96f;
}

/// <summary>
/// Where the ground of a tile is at this moment, how long ago it came down, and whether everything on it goes along, or only what
/// somebody has built there.
/// </summary>
internal readonly record struct Pose(Transform3D Ground, float SinceDown, bool CarriesAll = false, bool CarriesWorks = false) {
  /// <summary>How long things take to come up on a tile that has come down.</summary>
  public const float GROW_TIME = 0.28f;
  /// <summary>Not everything on a tile comes up in the same moment.</summary>
  public const float GROW_SPREAD = 0.12f;
  /// <summary>Long enough for everything to have come up.</summary>
  public const float AGES = 60f;
}

/// <summary>
/// What there is to do on a tile: something new, something that only has to be planted, a road, algae on the water, or another size of what is already
/// there.
/// </summary>
internal enum Job { Build, Plant, Pave, Spread, Resize }

/// <summary>Some ice, and what stands on it.</summary>
internal readonly record struct Sheet(Vector2I Tile, string? Building, Color Color, Vector3 Spot, float Size);
