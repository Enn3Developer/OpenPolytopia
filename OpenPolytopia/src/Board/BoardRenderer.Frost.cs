namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;

/// <summary>
/// Frost creeps from tile to tile. Each of them looks the way it did until it gets there: then it jumps, shivers, and has another
/// coat on.
/// </summary>
public partial class BoardRenderer {
  private const float SHIVER_TIME = 0.62f;
  /// <summary>Between a ring of tiles and the next one, and how far apart the tiles of the same ring can be.</summary>
  private const float CREEP = 0.20f, STRAGGLE = 0.42f;
  /// <summary>How long the color of the land takes to go.</summary>
  private const float FADE_TIME = 0.26f;
  /// <summary>However many tiles freeze at once, nobody wants to hear each of them.</summary>
  private const float NEXT_CRACKLE = 0.17f;

  /// <summary>A tile that the frost is on its way to, or has just got to.</summary>
  /// <param name="Start">When it gets there, on <see cref="_clock"/>.</param>
  /// <param name="Biome">What kind of land it was until then.</param>
  /// <param name="Cover">What lay on it.</param>
  /// <param name="IsFrozen">Whether it has got there.</param>
  private readonly record struct Shiver(double Start, TribeType Biome, TileOverlay Cover, bool IsFrozen = false);

  private readonly Dictionary<uint, Shiver> _shivering = [];
  private double _lastCrackle = double.NegativeInfinity;

  /// <summary>Frost has got to some tiles.</summary>
  public event Action? OnFrost;

  /// <summary>What lies on a tile, as far as anybody can see.</summary>
  private TileOverlay CoverAt(ClientGameState state, Vector2I pos) =>
    _shivering.Count > 0 && _shivering.TryGetValue(state.Grid.GridPositionToIndex(pos), out var tile) && !tile.IsFrozen ? tile.Cover : state.GetOverlay(pos);

  /// <summary>
  /// Lets tiles freeze one after the other, although all of them already have: it starts in their middle, where whoever brings the
  /// cold is.
  /// </summary>
  /// <param name="tiles">Which ones, with what they were like before.</param>
  public void SpreadFrost(IReadOnlyCollection<(Vector2I Tile, TribeType Biome, TileOverlay Cover)> tiles) {
    ArgumentNullException.ThrowIfNull(tiles);
    EnsureInitialized();
    if (_lastState is not { } state || tiles.Count == 0 || Pace >= BLUR) return;
    var middle = Vector2.Zero;
    foreach (var (tile, _, _) in tiles) middle += (Vector2)tile / tiles.Count;
    foreach (var (tile, biome, cover) in tiles) {
      var index = state.Grid.GridPositionToIndex(tile);
      if (!IsShown(state, tile) || _turning.ContainsKey(index) || _diving.ContainsKey(index)) continue;
      _working.Remove(index);
      var way = tile - middle;
      var ring = Mathf.Max(Mathf.Abs(way.X), Mathf.Abs(way.Y));
      _shivering[index] = new Shiver(_clock + (ring * CREEP) + (Chance(HashTile(tile.X, tile.Y), 41) * STRAGGLE), biome, cover);
    }
    if (_shivering.Count == 0) return;
    SetProcess(true);
    RebuildScenery(state);
    LayMovingThings(state);
  }

  /// <summary>Whoever brings the cold has to get there first: it doesn't start around a tile before some time has gone by.</summary>
  private void HoldFrost(Vector2I around, float time) {
    if (_shivering.Count == 0 || _lastState is not { } state) return;
    foreach (var (index, tile) in _shivering.ToList()) {
      if (!tile.IsFrozen && Distance(state.Grid.IndexToGridPosition(index), around) <= 1) _shivering[index] = tile with { Start = tile.Start + time };
    }
  }

  /// <summary>Goes on with the frost. Returns whether the scenery has changed because of it.</summary>
  private bool SettleFrost(ClientGameState state) {
    if (_shivering.Count == 0) return false;
    _turningScratch.Clear();
    foreach (var (index, tile) in _shivering) {
      if (!tile.IsFrozen && _clock >= tile.Start) _turningScratch.Add(index);
    }
    foreach (var index in _turningScratch) {
      _shivering[index] = _shivering[index] with { IsFrozen = true };
      var pos = state.Grid.IndexToGridPosition(index);
      Throw("fx/flake", TileOrigin(pos) + new Vector3(0f, TopY(state, pos) + 0.05f, 0f), 8, 0.62f, [Colors.White], 1.1f, gravity: 1.1f, lift: 1.7f);
    }
    if (_turningScratch.Count > 0 && _clock >= _lastCrackle + NEXT_CRACKLE) {
      _lastCrackle = _clock;
      OnFrost?.Invoke();
    }

    _turningScratch.Clear();
    foreach (var (index, tile) in _shivering) {
      if (_clock >= tile.Start + SHIVER_TIME) _turningScratch.Add(index);
    }
    foreach (var index in _turningScratch) {
      _shivering.Remove(index);
      if (Standing(state.Grid.IndexToGridPosition(index)) is { } piece) piece.Root.Transform = new Transform3D(Basis.Identity, piece.Look.Place);
    }
    return _turningScratch.Count > 0;
  }

  /// <summary>Whoever stands on a tile and isn't on the way to another one.</summary>
  private Piece? Standing(Vector2I pos) => _pieces.TryGetValue(pos, out var piece) && !piece.IsTraveling && IsInstanceValid(piece.Root) ? piece : null;

  /// <summary>The color of the land: what it was before goes away little by little.</summary>
  private Color GroundAt(in Site site) {
    var color = TechCatalog.BiomeGroundColor(site.Tile.Biome);
    if (_shivering.Count == 0 || !_shivering.TryGetValue(site.State.Grid.GridPositionToIndex(site.Pos), out var tile) || !tile.IsFrozen) return color;
    return TechCatalog.BiomeGroundColor(tile.Biome).Lerp(color, Mathf.SmoothStep(0f, 1f, Mathf.Clamp((float)(_clock - tile.Start) / FADE_TIME, 0f, 1f)));
  }

  /// <summary>
  /// Builds a tile that waits for the frost, or shakes because of it, and takes whoever stands there along. Ice closes over the water
  /// from the middle, and whatever grows on land comes up again the way it does in the cold.
  /// </summary>
  private void LayShiver(ClientGameState state, uint index, Shiver tile) {
    var pos = state.Grid.IndexToGridPosition(index);
    var passed = (float)(_clock - tile.Start);
    var t = Mathf.Clamp(passed / SHIVER_TIME, 0f, 1f);
    var hash = HashTile(pos.X, pos.Y);
    var axis = new Vector3(Chance(hash, 42) - 0.5f, 0f, Chance(hash, 43) - 0.5f).Normalized();
    var left = (1f - t) * (1f - t);
    var middle = TileOrigin(pos) + new Vector3(0f, TopY(state, pos), 0f);
    var shake = new Basis(axis.IsZeroApprox() ? Vector3.Right : axis, tile.IsFrozen ? Mathf.Sin(t * 34f) * 0.06f * left : 0f);
    var jump = tile.IsFrozen ? Mathf.Sin(Mathf.Min(t * 2.2f, 1f) * Mathf.Pi) * 0.075f : 0f;
    var where = new Transform3D(shake, middle - (shake * middle) + new Vector3(0f, jump, 0f));
    _pose = tile.IsFrozen ? new Pose(where, passed, CarriesWorks: true) : new Pose(where, AGES, CarriesAll: true);
    BuildTile(SiteAt(state, pos));
    if (tile.IsFrozen && Standing(pos) is { } piece) piece.Root.Transform = where * new Transform3D(Basis.Identity, piece.Look.Place);
  }
}
