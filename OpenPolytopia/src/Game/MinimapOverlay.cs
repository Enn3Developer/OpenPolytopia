namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;

/// <summary>Map of the whole board: clicking or dragging on it moves the camera there.</summary>
public partial class MinimapOverlay : BoardMap {
  private const float WIDTH = 320f;
  private const float VIEW = 2.6f;

  private ClientGameState? _state;
  private Vector2I? _focusTile;
  private Vector2I? _lastEmittedTile;
  private bool _dragging;

  public event Action<Vector2I>? OnTileSelected;

  public MinimapOverlay() : base(WIDTH) {
    MouseFilter = MouseFilterEnum.Stop;
    MouseDefaultCursorShape = CursorShape.PointingHand;
  }

  public void Refresh(ClientGameState state, Vector2I? focusTile = null) {
    ArgumentNullException.ThrowIfNull(state);
    (_state, _focusTile) = (state, focusTile);
    if (state.WorldSize == 0) {
      Forget();
      return;
    }
    Lay((int)state.WorldSize, (x, y) => {
      var tile = state.Grid[new Vector2I(x, y)];
      return state.IsTileExplored(new Vector2I(x, y)) ? new Square(Land(tile.Kind, tile.Biome), tile.Owner) : Unknown(x, y);
    }, Marks(state));
  }

  private static IEnumerable<Mark> Marks(ClientGameState state) {
    for (var y = 0; y < state.WorldSize; y++) {
      for (var x = 0; x < state.WorldSize; x++) {
        var pos = new Vector2I(x, y);
        if (!state.IsTileExplored(pos)) continue;
        if (state.GetCityAt(pos) is { } city) {
          yield return new Mark(pos, TechCatalog.PlayerColor((uint)city.Owner), Town: true, city.Capital ? 1.35f : 1f, city.Capital);
        }
        else if (state.Troops[pos] is var troop && troop.IsValid()) {
          yield return new Mark(pos, TechCatalog.PlayerColor(troop.Player), Town: false);
        }
      }
    }
  }

  public override void _Draw() {
    base._Draw();
    if (Tiles == 0 || _focusTile is not { } focus) return;

    // What the camera is looking at
    var floor = Floor();
    var (low, high) = (new Vector2(0f, 0f), new Vector2(Tiles, Tiles));
    var middle = new Vector2(focus.X + 0.5f, focus.Y + 0.5f);
    var (from, to) = ((middle - new Vector2(VIEW, VIEW)).Clamp(low, high), (middle + new Vector2(VIEW, VIEW)).Clamp(low, high));
    Vector2[] ring = [floor * from, floor * new Vector2(to.X, from.Y), floor * to, floor * new Vector2(from.X, to.Y), floor * from];
    DrawPolyline(ring, UiTheme.InkDeep, 5f, antialiased: true);
    DrawPolyline(ring, UiTheme.BrassLight, 2.6f, antialiased: true);
  }

  public override void _GuiInput(InputEvent @event) {
    if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } mouseButton) {
      _dragging = mouseButton.Pressed;
      _lastEmittedTile = null;
      if (mouseButton.Pressed) EmitTileAt(mouseButton.Position);
      AcceptEvent();
    }
    else if (@event is InputEventMouseMotion mouseMotion && _dragging) {
      EmitTileAt(mouseMotion.Position);
      AcceptEvent();
    }
  }

  private void EmitTileAt(Vector2 localPosition) {
    if (_state == null || Tiles == 0) return;
    var spot = Floor().AffineInverse() * localPosition;
    var tile = new Vector2I(Math.Clamp(Mathf.FloorToInt(spot.X), 0, Tiles - 1), Math.Clamp(Mathf.FloorToInt(spot.Y), 0, Tiles - 1));
    if (_lastEmittedTile == tile) return;
    _lastEmittedTile = _focusTile = tile;
    QueueRedraw();
    OnTileSelected?.Invoke(tile);
  }
}
