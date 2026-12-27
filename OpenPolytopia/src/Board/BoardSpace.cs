namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>
/// Where things are on a board, whatever match is on it. A tile is one unit wide, and its place in the grid is its place in the world: X stays X,
/// and Y is Z. Everything that looks like chance is worked out from the tile: the same board looks the same every time.
/// </summary>
internal static class BoardSpace {
  public const float TILE_SIZE = 1.0f;

  /// <summary>How high land, water and the ocean are.</summary>
  public const float LAND_TOP_Y = 0.25f, WATER_TOP_Y = 0.09f, OCEAN_TOP_Y = 0.02f;
  /// <summary>
  /// What is above the tile that it belongs to, and how far: the ledge of a mountain, the square of a city, the soil of a farm, the deck of a bridge,
  /// ice, algae and a reef.
  /// </summary>
  public const float LEDGE_Y = 0.14f, PLAZA_Y = 0.020f, FARM_Y = 0.030f, DECK_Y = 0.166f, ICE_Y = 0.036f, ALGAE_Y = 0.022f, REEF_Y = 0.050f;

  /// <summary>How deep things stand in the water of flooded land. Their foam is cut at this height.</summary>
  public const float WADE = 0.034f;

  /// <summary>How large pieces are, compared with their models.</summary>
  public const float PIECE_SIZE = 0.88f;
  /// <summary>From the middle of a tile to the rails along its sides.</summary>
  public const float RAIL = 0.468f;

  public static readonly Vector2I[] CARDINALS = [new(0, 1), new(1, 0), new(0, -1), new(-1, 0)];

  public static readonly Vector2I[] AROUND = [
    new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(-1, 1), new(1, -1), new(-1, -1),
  ];

  public static Vector3 TileOrigin(Vector2I pos) => new(pos.X * TILE_SIZE, 0f, pos.Y * TILE_SIZE);

  public static float TileTopY(TileKind kind) => kind switch {
    TileKind.Water => WATER_TOP_Y,
    TileKind.Ocean => OCEAN_TOP_Y,
    _ => LAND_TOP_Y,
  };

  public static bool IsSea(TileKind kind) => kind is TileKind.Water or TileKind.Ocean;

  public static float OverlayRise(TileOverlay overlay) => overlay switch {
    TileOverlay.Ice => ICE_Y,
    TileOverlay.Algae => ALGAE_Y,
    _ => 0f,
  };

  public static int Distance(Vector2I a, Vector2I b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

  /// <summary>Rotation that turns the model's +Z towards a direction of the grid.</summary>
  public static float YawTowards(Vector2I dir) => Mathf.Atan2(dir.X, dir.Y);

  /// <summary>Where the pier of a port begins: on dry land, or on whatever land there is.</summary>
  private static Vector2I? PortLandDirection(ClientGameState state, Vector2I pos) {
    Vector2I? wet = null;
    foreach (var dir in CARDINALS) {
      var next = pos + dir;
      if (!state.IsInside(next) || !TroopMovement.IsGround(state.Grid[next])) continue;
      if (state.GetOverlay(next) != TileOverlay.Flooded) return dir;
      wet ??= dir;
    }
    return wet;
  }

  public static float PortYaw(ClientGameState state, Vector2I pos) =>
    PortLandDirection(state, pos) is { } land ? Mathf.RadToDeg(YawTowards(-land)) : 0f;

  public static uint HashTile(int x, int y) {
    var hash = unchecked((uint)((x * 73856093) ^ (y * 19349663)) ^ 0x9E3779B9u);
    hash = unchecked((hash ^ (hash >> 15)) * 0x85EB_CA77u);
    return hash ^ (hash >> 13);
  }

  /// <summary>Repeatable random number between 0 and 1 for a tile.</summary>
  public static float Chance(uint hash, int salt) {
    var mixed = unchecked((hash + ((uint)salt * 0x27D4EB2Du)) * 0x9E3779B1u);
    mixed = unchecked((mixed ^ (mixed >> 15)) * 0x85EB_CA77u);
    mixed ^= mixed >> 13;
    return (mixed & 0xFFFFFFu) / 16777216f;
  }

  /// <summary>Seeds that shift the grain without changing the shade, for pieces that must match their neighbors.</summary>
  public static float QuietSeed(uint hash) => ((hash % 7) + 0.5f) / 7.31f;

  /// <summary>From nothing to the right size, going a little over it before settling.</summary>
  public static float SpringUp(float t) {
    if (t <= 0f) return 0f;
    if (t >= 1f) return 1f;
    const float spring = 1.9f;
    var left = t - 1f;
    return 1f + ((spring + 1f) * left * left * left) + (spring * left * left);
  }
}
