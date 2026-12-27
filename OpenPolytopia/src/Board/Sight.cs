namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>
/// What can be seen on the board at this moment. The match is a little ahead of it: some tiles wait for an explorer to turn them over, water for
/// whoever brings it along, and frost for its turn.
/// </summary>
internal sealed class Sight(BoardRenderer board) : BoardPart(board) {
  /// <summary>How far towards the player pieces stand that share a tile with a lighthouse.</summary>
  public const float LANDING = 0.245f;

  /// <summary>The cloth, and the edge of the tray.</summary>
  private const float CLOTH_TOP = -0.43f, TRAY_TOP = 0.155f, TRAY_WIDTH = 0.36f;

  /// <summary>What was turned over the last time that anybody looked.</summary>
  private bool[] _wasShown = [];

  public bool WasShown(uint index) => index < _wasShown.Length && _wasShown[index];

  /// <summary>Has a look at everything.</summary>
  public void Remember(ClientGameState state) {
    var cells = state.WorldSize * state.WorldSize;
    if (_wasShown.Length != (int)cells) _wasShown = new bool[cells];
    for (var i = 0u; i < cells; i++) _wasShown[i] = IsShown(state, state.Grid.IndexToGridPosition(i));
  }

  /// <summary>Has another look, and tells what isn't as it was.</summary>
  /// <param name="state">The match.</param>
  /// <param name="changed">Every tile that has been turned over, or back, is added here.</param>
  /// <returns>The ones that were face down until now.</returns>
  public List<uint> LookAgain(ClientGameState state, HashSet<uint> changed) {
    if (_wasShown.Length != (int)(state.WorldSize * state.WorldSize)) Remember(state);
    var found = new List<uint>();
    for (var i = 0u; i < _wasShown.Length; i++) {
      var isShown = IsShown(state, state.Grid.IndexToGridPosition(i));
      if (isShown == _wasShown[i]) continue;
      _wasShown[i] = isShown;
      changed.Add(i);
      if (isShown) found.Add(i);
    }
    return found;
  }

  /// <summary>Whether a tile has been turned over: known tiles wait for the explorer who is on its way to them.</summary>
  public bool IsShown(ClientGameState state, Vector2I pos) =>
    state.IsTileExplored(pos) && !Explorers.Wait(state.Grid.GridPositionToIndex(pos));

  /// <summary>
  /// Whether the sea has come over a tile of land, as far as anybody can see. In the replays of old matches there was water in
  /// cities and on mountains too: nobody has ever seen it.
  /// </summary>
  public bool IsWet(ClientGameState state, Vector2I pos) =>
    state.GetOverlay(pos) == TileOverlay.Flooded && state.Grid[pos].Kind is TileKind.Field or TileKind.Forest && !Tides.IsStillDry(pos);

  /// <summary>What lies on a tile, as far as anybody can see.</summary>
  public TileOverlay CoverAt(ClientGameState state, Vector2I pos) =>
    Frost.CoverBefore(state, pos) ?? state.GetOverlay(pos);

  /// <summary>How high a tile is: the sea is as high above flooded land as everywhere else.</summary>
  public float TopY(ClientGameState state, Vector2I pos) => IsWet(state, pos) ? WATER_TOP_Y : TileTopY(state.Grid[pos].Kind);

  public Vector3 TileTop(ClientGameState state, Vector2I pos) =>
    TileOrigin(pos) + new Vector3(0f, IsShown(state, pos) ? TopY(state, pos) : LAND_TOP_Y, 0f);

  /// <summary>The same with whatever lies there: a mark on frozen water lies on the ice, and not below it.</summary>
  public Vector3 SurfaceOf(ClientGameState state, Vector2I pos) => TileTop(state, pos) + new Vector3(0f, IsShown(state, pos) ? OverlayRise(CoverAt(state, pos)) : 0f, 0f);

  public float? SeaLevel(ClientGameState state, Vector2I pos) =>
    state.IsInside(pos) && IsShown(state, pos) && (IsSea(state.Grid[pos].Kind) || IsWet(state, pos)) ? TopY(state, pos) : null;

  public bool TryGetSurface(Vector2I pos, out float topY) {
    var known = State != null && State.IsInside(pos);
    topY = known ? TileTop(State!, pos).Y : LAND_TOP_Y;
    return known;
  }

  /// <summary>How high whatever a chip falls on is: the board, the tray around it, the cloth.</summary>
  public float HeightAt(Vector3 place) {
    var tile = new Vector2I(Mathf.RoundToInt(place.X), Mathf.RoundToInt(place.Z));
    if (TryGetSurface(tile, out var top)) return top;
    var (low, high) = (-0.5f - TRAY_WIDTH, Board.WorldSize - 0.5f + TRAY_WIDTH);
    return place.X > low && place.X < high && place.Z > low && place.Z < high ? TRAY_TOP : CLOTH_TOP;
  }

  /// <summary>
  /// Place of a piece on its tile: in front of whatever is built there, on the ledge of mountains, on the deck
  /// of bridges and beside the pier of ports.
  /// </summary>
  public Vector3 StandingPlace(ClientGameState? state, Vector2I pos, bool? naval = null) {
    var origin = TileOrigin(pos);
    if (state == null || !state.IsInside(pos)) return origin + new Vector3(0f, LAND_TOP_Y, 0f);

    var tile = state.Grid[pos];
    var top = origin + new Vector3(0f, TopY(state, pos), 0f);
    // In front of the lighthouse there is always some room.
    if (Construction.IsLighthouse(tile)) return top + new Vector3(LANDING, OverlayRise(state.GetOverlay(pos)), LANDING);
    if (Construction.IsPort(tile)) return top + new Vector3(0.27f, 0f, 0.13f).Rotated(Vector3.Up, Mathf.DegToRad(PortYaw(state, pos)));
    switch (tile.Kind) {
      case TileKind.Village:
        return top + new Vector3(0.17f, PLAZA_Y, 0.17f);
      case TileKind.Mountain:
        return top + new Vector3(0.138f, LEDGE_Y * 0.95f, 0.138f);
      case TileKind.Forest:
        return top + (tile.Building != 0 || tile.Ruin ? new Vector3(0.23f, 0f, 0.23f) : new Vector3(0.10f, 0f, 0.10f));
      case TileKind.Field when tile.GetTileBuilding<FieldTileBuilding>() == FieldTileBuilding.Farm:
        return top + new Vector3(0.17f, FARM_Y, 0.17f);
      case TileKind.Field when tile.Building != 0 || tile.Ruin:
        return top + new Vector3(0.23f, 0f, 0.23f);
      case TileKind.Field:
        return top + (tile.GetTileModifier<FieldTileModifier>() == FieldTileModifier.Normal ? Vector3.Zero : new Vector3(0.12f, 0f, 0.12f));
    }

    // Water and ocean.
    var ship = naval ?? (state.Troops[pos] is var troop && troop.IsValid() && troop.Type.Floats());
    top.Y += OverlayRise(state.GetOverlay(pos));
    if (tile.Roads) return top + (ship ? new Vector3(0.24f, 0f, 0.24f) : new Vector3(0f, DECK_Y, 0f));
    if (tile.Building != 0 || tile.Ruin) return top + new Vector3(0.23f, 0f, 0.23f);
    return tile.GetTileModifier<WaterTileModifier>() == WaterTileModifier.Normal ? top : top + new Vector3(0.12f, 0f, 0.12f);
  }

  /// <summary>
  /// Pieces look where their last step went, because that decides where they end up when somebody pushes them. Ships in a
  /// port lie along the pier.
  /// </summary>
  public static float StandingYaw(ClientGameState state, Vector2I pos, TroopType type) =>
    type.Floats() && Construction.IsPort(state.Grid[pos]) ? Mathf.DegToRad(PortYaw(state, pos)) : YawTowards(state.FacingAt(pos));
}
