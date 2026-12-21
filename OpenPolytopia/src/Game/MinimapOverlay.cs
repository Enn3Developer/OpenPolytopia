namespace OpenPolytopia;

using System;
using Godot;
using OpenPolytopia.Common;

/// <summary>Interactive 2D strategic minimap rendered with cached styles and zero allocations per draw.</summary>
public partial class MinimapOverlay : Control {
  private const float MAP_SIZE = 176f;
  private const float FRAME_PAD = 12f;
  private const float TOTAL_SIZE = MAP_SIZE + (FRAME_PAD * 2f);
  private const float CELL_OVERLAP = 0.35f;

  private static readonly Rect2 MAP_RECT = new(FRAME_PAD, FRAME_PAD, MAP_SIZE, MAP_SIZE);

  private static readonly Color FRAME_BACKGROUND = new(0x0C / 255f, 0x14 / 255f, 0x24 / 255f, 0.93f);
  private static readonly Color FRAME_BORDER = new(0.30f, 0.42f, 0.62f, 0.85f);
  private static readonly Color FRAME_SHADOW = new(0f, 0f, 0f, 0.45f);
  private static readonly Color MAP_BACKING = new(0.04f, 0.07f, 0.12f, 1.0f);
  private static readonly Color INNER_BORDER = new(0.28f, 0.40f, 0.58f, 0.72f);

  private static readonly Color FOG_LIGHT = new(0xCB / 255f, 0xD5 / 255f, 0xE1 / 255f, 1.0f);
  private static readonly Color FOG_DARK = new(0.73f, 0.78f, 0.84f, 1.0f);

  private static readonly Color OCEAN_COLOR = new(0.10f, 0.24f, 0.58f);
  private static readonly Color WATER_COLOR = new(0.18f, 0.62f, 0.84f);
  private static readonly Color MOUNTAIN_COLOR = new(0.42f, 0.46f, 0.54f);
  private static readonly Color RUIN_COLOR = new(0.98f, 0.82f, 0.26f);

  private static readonly Color NEUTRAL_CITY_COLOR = new(0.94f, 0.95f, 0.97f);
  private static readonly Color CAPITAL_RIM_COLOR = new(1.0f, 0.82f, 0.22f);
  private static readonly Color CITY_RIM_COLOR = new(0.05f, 0.08f, 0.14f, 0.92f);
  private static readonly Color UNIT_BACKING_COLOR = new(0.04f, 0.06f, 0.12f, 0.95f);
  private static readonly Color RETICLE_COLOR = new(1.0f, 1.0f, 1.0f, 0.96f);

  private readonly StyleBoxFlat _frameStyle;
  private ClientGameState? _state;
  private Vector2I? _focusTile;
  private Vector2I? _lastEmittedTile;
  private bool _dragging;

  public event Action<Vector2I>? OnTileSelected;

  public MinimapOverlay() {
    _frameStyle = new StyleBoxFlat {
      BgColor = FRAME_BACKGROUND,
      BorderColor = FRAME_BORDER,
      ShadowColor = FRAME_SHADOW,
      ShadowSize = 8,
      ShadowOffset = new Vector2(0f, 3f),
    };
    _frameStyle.SetBorderWidthAll(2);
    _frameStyle.SetCornerRadiusAll(10);

    CustomMinimumSize = new Vector2(TOTAL_SIZE, TOTAL_SIZE);
    Size = new Vector2(TOTAL_SIZE, TOTAL_SIZE);
    MouseFilter = MouseFilterEnum.Stop;
    MouseDefaultCursorShape = CursorShape.PointingHand;
    TooltipText = "Strategic Map — click or drag to jump (G to toggle)";
  }

  public void Refresh(ClientGameState state, Vector2I? focusTile = null) {
    _state = state;
    _focusTile = focusTile;
    QueueRedraw();
  }

  public override void _Draw() {
    DrawStyleBox(_frameStyle, new Rect2(Vector2.Zero, Size));
    DrawRect(MAP_RECT, MAP_BACKING);

    if (_state == null || _state.WorldSize == 0) return;

    var worldSize = (int)_state.WorldSize;
    var cellSize = MAP_SIZE / worldSize;
    var halfCell = cellSize * 0.5f;
    var ruinRadius = Mathf.Clamp(cellSize * 0.22f, 1.3f, 3.0f);
    var cityOuterRadius = Mathf.Clamp(cellSize * 0.42f, 2.2f, 5.2f);
    var capitalInnerRadius = Mathf.Max(cityOuterRadius - 1.3f, 1.1f);
    var cityInnerRadius = Mathf.Max(cityOuterRadius - 1.0f, 1.1f);
    var unitSize = Mathf.Clamp(cellSize * 0.54f, 2.8f, 6.4f);
    var halfUnit = unitSize * 0.5f;

    for (var y = 0; y < worldSize; y++) {
      var cellY = FRAME_PAD + (y * cellSize);
      for (var x = 0; x < worldSize; x++) {
        var cellX = FRAME_PAD + (x * cellSize);
        var position = new Vector2I(x, y);
        var rect = new Rect2(cellX, cellY, cellSize + CELL_OVERLAP, cellSize + CELL_OVERLAP);

        if (!_state.IsTileExplored(position)) {
          DrawRect(rect, ((x + y) & 1) == 0 ? FOG_LIGHT : FOG_DARK);
          continue;
        }

        var tile = _state.Grid[position];
        var terrain = tile.Kind switch {
          TileKind.Ocean => OCEAN_COLOR,
          TileKind.Water => WATER_COLOR,
          TileKind.Forest => TechCatalog.BiomeForestColor(tile.Biome),
          TileKind.Mountain => MOUNTAIN_COLOR,
          TileKind.Field or TileKind.Village => TechCatalog.BiomeGroundColor(tile.Biome),
          _ => TechCatalog.BiomeGroundColor(tile.Biome),
        };

        if (tile.Owner != 0)
          terrain = terrain.Lerp(TechCatalog.PlayerColor((uint)tile.Owner), 0.32f);

        DrawRect(rect, terrain);

        var center = new Vector2(cellX + halfCell, cellY + halfCell);

        if (tile.Ruin && tile.Kind != TileKind.Village)
          DrawCircle(center, ruinRadius, RUIN_COLOR);

        if (_state.GetCityAt(position) is { } city) {
          var cityFill = city.Owner == 0
            ? NEUTRAL_CITY_COLOR
            : TechCatalog.PlayerColor((uint)city.Owner).Lightened(0.12f);
          DrawCircle(center, cityOuterRadius, city.Capital ? CAPITAL_RIM_COLOR : CITY_RIM_COLOR);
          DrawCircle(center, city.Capital ? capitalInnerRadius : cityInnerRadius, cityFill);
        }

        var troop = _state.Troops[position];
        if (troop.IsValid()) {
          var backingRect = new Rect2(
            center.X - halfUnit - 1f,
            center.Y - halfUnit - 1f,
            unitSize + 2f,
            unitSize + 2f);
          var fillRect = new Rect2(center.X - halfUnit, center.Y - halfUnit, unitSize, unitSize);
          DrawRect(backingRect, UNIT_BACKING_COLOR);
          DrawRect(fillRect, TechCatalog.PlayerColor(troop.Player).Lightened(0.20f));
        }
      }
    }

    if (_focusTile is { } focus && _state.IsInside(focus))
      DrawFocusReticle(focus, cellSize);

    DrawRect(MAP_RECT, INNER_BORDER, filled: false, width: 1.0f);
  }

  public override void _GuiInput(InputEvent @event) {
    if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left } mouseButton) {
      _dragging = mouseButton.Pressed;
      if (mouseButton.Pressed) {
        EmitTileAt(mouseButton.Position, forceEmit: true);
        AcceptEvent();
      } else {
        _lastEmittedTile = null;
        AcceptEvent();
      }
      return;
    }

    if (@event is InputEventMouseMotion mouseMotion && _dragging) {
      EmitTileAt(mouseMotion.Position, forceEmit: false);
      AcceptEvent();
    }
  }

  private void DrawFocusReticle(Vector2I focus, float cellSize) {
    var pad = Mathf.Max(1.5f, cellSize * 0.18f);
    var left = Mathf.Max(FRAME_PAD, FRAME_PAD + (focus.X * cellSize) - pad);
    var top = Mathf.Max(FRAME_PAD, FRAME_PAD + (focus.Y * cellSize) - pad);
    var right = Mathf.Min(FRAME_PAD + MAP_SIZE, FRAME_PAD + ((focus.X + 1) * cellSize) + pad);
    var bottom = Mathf.Min(FRAME_PAD + MAP_SIZE, FRAME_PAD + ((focus.Y + 1) * cellSize) + pad);
    var arm = Mathf.Clamp(cellSize * 0.45f, 3.0f, 6.0f);

    DrawLine(new Vector2(left, top), new Vector2(left + arm, top), RETICLE_COLOR, 1.6f);
    DrawLine(new Vector2(left, top), new Vector2(left, top + arm), RETICLE_COLOR, 1.6f);

    DrawLine(new Vector2(right, top), new Vector2(right - arm, top), RETICLE_COLOR, 1.6f);
    DrawLine(new Vector2(right, top), new Vector2(right, top + arm), RETICLE_COLOR, 1.6f);

    DrawLine(new Vector2(left, bottom), new Vector2(left + arm, bottom), RETICLE_COLOR, 1.6f);
    DrawLine(new Vector2(left, bottom), new Vector2(left, bottom - arm), RETICLE_COLOR, 1.6f);

    DrawLine(new Vector2(right, bottom), new Vector2(right - arm, bottom), RETICLE_COLOR, 1.6f);
    DrawLine(new Vector2(right, bottom), new Vector2(right, bottom - arm), RETICLE_COLOR, 1.6f);
  }

  private void EmitTileAt(Vector2 localPosition, bool forceEmit) {
    if (_state == null || _state.WorldSize == 0) return;

    var worldSize = (int)_state.WorldSize;
    var cellSize = MAP_SIZE / worldSize;
    var x = Math.Clamp(Mathf.FloorToInt((localPosition.X - FRAME_PAD) / cellSize), 0, worldSize - 1);
    var y = Math.Clamp(Mathf.FloorToInt((localPosition.Y - FRAME_PAD) / cellSize), 0, worldSize - 1);
    var tile = new Vector2I(x, y);

    if (!forceEmit && _lastEmittedTile == tile) return;

    _lastEmittedTile = tile;
    _focusTile = tile;
    QueueRedraw();
    OnTileSelected?.Invoke(tile);
  }
}
