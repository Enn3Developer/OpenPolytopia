namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;

/// <summary>
/// The board seen from far away and turned the same way as on the table: a mosaic with one square for every tile in
/// a wooden frame, with a mark for every town and piece.
/// </summary>
public abstract partial class BoardMap : Control {
  /// <summary>Pixels of a tile in the mosaic, the joint between two of them included.</summary>
  private const int CELL = 10;
  private const int BORDER = 3;
  private const float SQUASH = 0.62f;
  private const float FRAME = 0.034f;
  private const float THICKNESS = 7f;

  private static readonly Color _unknown = Color.FromHtml("#3F5162");
  private static readonly Color _ocean = Color.FromHtml("#357FA9");
  private static readonly Color _water = Color.FromHtml("#5CB8D3");
  private static readonly Color _mountain = Color.FromHtml("#94969E");
  private static readonly Dictionary<Color, StyleBoxFlat> _towns = [];

  /// <param name="Land">Color of the tile.</param>
  /// <param name="Owner">Player it belongs to, 0 for nobody.</param>
  protected readonly record struct Square(Color Land, int Owner);

  protected readonly record struct Mark(Vector2I Tile, Color Color, bool Town, float Size = 1f, bool Capital = false);

  private readonly List<Mark> _marks = [];
  private Image? _mosaic;
  private ImageTexture? _print;

  /// <summary>Tiles on a side; 0 while there is nothing to show.</summary>
  protected int Tiles { get; private set; }

  protected BoardMap(float width) {
    CustomMinimumSize = new Vector2(width, Mathf.Ceil(width * SQUASH) + THICKNESS);
    Size = CustomMinimumSize;
    TextureFilter = TextureFilterEnum.LinearWithMipmaps;
  }

  protected static Color Land(TileKind kind, TribeType? biome) => kind switch {
    TileKind.Ocean => _ocean,
    TileKind.Water => _water,
    TileKind.Mountain => _mountain,
    TileKind.Forest => TechCatalog.BiomeForestColor(biome ?? TribeType.Imperius),
    _ => TechCatalog.BiomeGroundColor(biome ?? TribeType.Imperius),
  };

  protected static Square Unknown(int x, int y) => new(((x + y) & 1) == 0 ? _unknown : _unknown.Darkened(0.08f), 0);

  protected void Forget() {
    (Tiles, _print) = (0, null);
    _marks.Clear();
    QueueRedraw();
  }

  /// <summary>Lays the mosaic again: colors of the land, washed with the color of the owner, and the borders.</summary>
  /// <param name="tiles">How many of them a side has.</param>
  /// <param name="square">What a tile is like.</param>
  /// <param name="marks">Towns and units.</param>
  /// <param name="colorOf">The paint of an owner.</param>
  protected void Lay(int tiles, Func<int, int, Square> square, IEnumerable<Mark> marks, Func<uint, Color> colorOf) {
    Tiles = tiles;
    _marks.Clear();
    // Towns come last: no crowd around them hides them.
    _marks.AddRange(marks.OrderBy(mark => mark.Town));
    var side = tiles * CELL;
    if (_mosaic == null || _mosaic.GetWidth() != side) {
      _mosaic = Image.CreateEmpty(side, side, false, Image.Format.Rgb8);
      _print = null;
    }

    var owners = new int[tiles, tiles];
    for (var y = 0; y < tiles; y++) {
      for (var x = 0; x < tiles; x++) {
        var (land, owner) = square(x, y);
        owners[x, y] = owner;
        if (owner != 0) land = land.Lerp(colorOf((uint)owner), 0.28f);
        _mosaic.FillRect(new Rect2I(x * CELL, y * CELL, CELL, CELL), land.Darkened(0.16f));
        _mosaic.FillRect(new Rect2I((x * CELL) + 1, (y * CELL) + 1, CELL - 1, CELL - 1), land);
      }
    }
    for (var y = 0; y < tiles; y++) {
      for (var x = 0; x < tiles; x++) {
        if (owners[x, y] == 0) continue;
        var ink = colorOf((uint)owners[x, y]);
        if (x == 0 || owners[x - 1, y] != owners[x, y]) _mosaic.FillRect(new Rect2I(x * CELL, y * CELL, BORDER, CELL), ink);
        if (y == 0 || owners[x, y - 1] != owners[x, y]) _mosaic.FillRect(new Rect2I(x * CELL, y * CELL, CELL, BORDER), ink);
        if (x == tiles - 1 || owners[x + 1, y] != owners[x, y]) _mosaic.FillRect(new Rect2I(((x + 1) * CELL) - BORDER, y * CELL, BORDER, CELL), ink);
        if (y == tiles - 1 || owners[x, y + 1] != owners[x, y]) _mosaic.FillRect(new Rect2I(x * CELL, ((y + 1) * CELL) - BORDER, CELL, BORDER), ink);
      }
    }
    if (_print == null) _print = ImageTexture.CreateFromImage(_mosaic);
    else _print.Update(_mosaic);
    QueueRedraw();
  }

  /// <summary>From tiles to pixels: x goes down to the right and y down to the left, as on the table.</summary>
  protected Transform2D Floor() {
    var half = Mathf.Min(Size.X * 0.5f, (Size.Y - THICKNESS) / (SQUASH * 2f));
    var step = half / (Tiles * (1f + (FRAME * 2f)));
    var center = new Vector2(Size.X * 0.5f, half * SQUASH);
    var (x, y) = (new Vector2(step, step * SQUASH), new Vector2(-step, step * SQUASH));
    return new Transform2D(x, y, center - ((x + y) * Tiles * 0.5f));
  }

  public override void _Draw() {
    if (Tiles == 0 || _print == null) return;
    var floor = Floor();
    var step = floor.X.X;

    // Frame of the tray
    var outside = Ring(floor, -FRAME * Tiles);
    var below = Array.ConvertAll(outside, p => p + new Vector2(0f, THICKNESS));
    foreach (var (ring, color) in ((Vector2[], Color)[])[(below, UiTheme.Walnut.Darkened(0.45f)), (outside, UiTheme.Walnut), (Ring(floor, -FRAME * Tiles * 0.28f), UiTheme.Walnut.Darkened(0.35f))]) {
      DrawColoredPolygon(ring, color);
      DrawPolyline([.. ring, ring[0]], color, 1.2f, antialiased: true);
    }

    DrawSetTransformMatrix(floor);
    DrawTextureRect(_print, new Rect2(0f, 0f, Tiles, Tiles), false);
    DrawSetTransformMatrix(Transform2D.Identity);

    foreach (var mark in _marks) {
      var at = floor * (new Vector2(mark.Tile.X, mark.Tile.Y) + new Vector2(0.5f, 0.5f));
      if (mark.Town) {
        var size = Mathf.Clamp(step * 1.25f, 13f, 21f) * mark.Size;
        var plate = new Rect2(at - new Vector2(size * 0.5f, size * 0.62f), new Vector2(size, size));
        DrawStyleBox(Town(mark.Color), plate);
        if (mark.Capital) DrawTextureRect(UiTheme.Icon("crown"), plate.Grow(-size * 0.20f), false, UiTheme.TextOn(mark.Color));
      }
      else {
        var radius = Mathf.Clamp(step * 0.32f, 2.6f, 6f);
        DrawCircle(at, radius + 1.2f, UiTheme.InkDeep, antialiased: true);
        DrawCircle(at, radius, mark.Color.Lightened(0.15f), antialiased: true);
      }
    }
  }

  /// <summary>Outline of the board, moved by some tiles: inwards when positive.</summary>
  private Vector2[] Ring(Transform2D floor, float inset) {
    var (low, high) = (inset, Tiles - inset);
    return [floor * new Vector2(low, low), floor * new Vector2(high, low), floor * new Vector2(high, high), floor * new Vector2(low, high)];
  }

  private static StyleBoxFlat Town(Color color) {
    if (_towns.TryGetValue(color, out var town)) return town;
    town = new StyleBoxFlat { BgColor = color, BorderColor = UiTheme.Cream, CornerDetail = 1, AntiAliasingSize = 0.7f };
    town.SetCornerRadiusAll(4);
    town.SetBorderWidthAll(2);
    return _towns[color] = town;
  }
}
