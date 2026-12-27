namespace OpenPolytopia.Common.Maps;

using System;

/// <summary>
/// Hills and valleys between 0 and 1, without a sharp edge anywhere: random heights at some points, and smooth ways between them.
/// </summary>
internal sealed class Noise {
  private readonly float[,] _heights;
  private readonly float _frequency;
  private readonly int _size;

  /// <param name="dice">Where the heights come from.</param>
  /// <param name="size">How many tiles the map has on each side.</param>
  /// <param name="frequency">How many hills fit on it, next to each other.</param>
  public Noise(Random dice, uint size, float frequency) {
    (_size, _frequency) = ((int)size, frequency);
    var points = Math.Max(2, (int)MathF.Ceiling(frequency)) + 1;
    _heights = new float[points, points];
    for (var y = 0; y < points; y++) {
      for (var x = 0; x < points; x++) _heights[x, y] = dice.NextSingle();
    }
  }

  /// <summary>How high it is on a tile.</summary>
  public float At(float x, float y) {
    var (cellX, u) = Place(x);
    var (cellY, v) = Place(y);
    var (northWest, northEast) = (_heights[cellX, cellY], _heights[cellX + 1, cellY]);
    var (southWest, southEast) = (_heights[cellX, cellY + 1], _heights[cellX + 1, cellY + 1]);
    var north = northWest + ((northEast - northWest) * u);
    var south = southWest + ((southEast - southWest) * u);
    return north + ((south - north) * v);
  }

  /// <summary>Between which two points something is, and how far along the way.</summary>
  private (int Cell, float Way) Place(float coordinate) {
    var place = coordinate / Math.Max(1, _size - 1) * _frequency;
    var cell = Math.Clamp((int)MathF.Floor(place), 0, _heights.GetLength(0) - 2);
    var way = Math.Clamp(place - cell, 0f, 1f);
    return (cell, way * way * (3f - (2f * way)));
  }
}
