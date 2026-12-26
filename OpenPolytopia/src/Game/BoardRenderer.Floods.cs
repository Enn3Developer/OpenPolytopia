namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// Land that the sea takes, and gives back. A tile goes down with everything that is on it until it is as low as the sea, and
/// then the water closes over it from all sides; when somebody drains it, all of that happens the other way round.
/// </summary>
public partial class BoardRenderer {
  private const float SINK_TIME = 0.50f;
  private const float CLOSE_TIME = 0.62f;
  /// <summary>From here on the water has got to whatever stands on a tile.</summary>
  private const float CLOSED = 0.9f;
  /// <summary>How far a tile leans while it goes down or comes up.</summary>
  private const float LIST = 0.075f;
  private const float SHOAL = LAND_TOP_Y - WATER_TOP_Y;

  /// <summary>A tile on its way down, or up again.</summary>
  /// <param name="Start">Since when, on <see cref="_clock"/>.</param>
  /// <param name="IsSinking">Which way it goes.</param>
  /// <param name="HasSplashed">Whether it has gone through the surface.</param>
  private readonly record struct Dive(double Start, bool IsSinking, bool HasSplashed = false);

  private readonly Dictionary<uint, Dive> _diving = [];
  /// <summary>Tiles that are flooded by now, but not as far as anybody can see: whoever does it is still on the way.</summary>
  private readonly HashSet<Vector2I> _stillDry = [];
  /// <summary>Where there was water the last time that anybody looked.</summary>
  private bool[] _lastWet = [];

  /// <summary>Water has closed over a tile, or has let go of it.</summary>
  public event Action? OnSplash;

  /// <summary>
  /// Whether the sea has come over a tile of land, as far as anybody can see. In the replays of old matches there was water in
  /// cities and on mountains too: nobody has ever seen it.
  /// </summary>
  private bool IsWet(ClientGameState state, Vector2I pos) =>
    state.GetOverlay(pos) == TileOverlay.Flooded && state.Grid[pos].Kind is TileKind.Field or TileKind.Forest && !_stillDry.Contains(pos);

  /// <summary>Leaves a tile dry until whoever floods it gets there: a shot, or somebody who carries the water along.</summary>
  public void HoldWater(Vector2I tile) {
    if (_lastState is not { } state || !_stillDry.Add(tile)) return;
    var index = state.Grid.GridPositionToIndex(tile);
    _diving.Remove(index);
    if (index < _lastWet.Length) _lastWet[index] = false;
    ShowWater(state, index);
  }

  private void LetWaterIn(Vector2I tile) {
    if (!_stillDry.Remove(tile) || _lastState is not { } state) return;
    WatchWater(state);
    ShowWater(state, state.Grid.GridPositionToIndex(tile));
  }

  /// <summary>Lets it in after a while, whatever happens in the meantime to the piece that brings it.</summary>
  private void LetWaterIn(Vector2I tile, float after) {
    if (!_stillDry.Contains(tile)) return;
    var tween = Animate(this);
    tween.TweenInterval(after);
    tween.TweenCallback(Callable.From(() => LetWaterIn(tile)));
  }

  private void ShowWater(ClientGameState state, uint index) {
    RebuildScenery(state);
    PutPiece(state, index, animate: true, wasThere: true);
    // Right now: a tile on its way down can't be missing until the next frame.
    if (IsProcessing()) LayMovingThings(state);
  }

  /// <summary>Finds the tiles that have gone below the sea since the last time, and the ones that have come out of it.</summary>
  private void WatchWater(ClientGameState state, bool animate = true) {
    var cells = state.WorldSize * state.WorldSize;
    if (_lastWet.Length != (int)cells) (_lastWet, animate) = (new bool[cells], false);
    for (var i = 0u; i < cells; i++) {
      var pos = state.Grid.IndexToGridPosition(i);
      var wet = IsWet(state, pos) && IsShown(state, pos);
      if (wet == _lastWet[i]) continue;
      _lastWet[i] = wet;
      _diving.Remove(i);
      _shivering.Remove(i);
      _working.Remove(i);
      // What has just been turned over was like that before.
      if (!animate || Pace >= BLUR || _turning.ContainsKey(i) || !IsShown(state, pos)) continue;
      _diving[i] = new Dive(_clock, wet);
      SetProcess(true);
    }
  }

  /// <summary>Goes on with the tiles that are moving. Returns whether one of them is done.</summary>
  private bool SettleDives(ClientGameState state) {
    _turningScratch.Clear();
    foreach (var (index, dive) in _diving) {
      if (!dive.HasSplashed && _clock >= dive.Start + (dive.IsSinking ? SINK_TIME * 0.9f : CLOSE_TIME)) _turningScratch.Add(index);
    }
    foreach (var index in _turningScratch) {
      _diving[index] = _diving[index] with { HasSplashed = true };
      Splash(TileOrigin(state.Grid.IndexToGridPosition(index)) + new Vector3(0f, WATER_TOP_Y + 0.05f, 0f), 14, 1.25f);
      OnSplash?.Invoke();
    }

    _turningScratch.Clear();
    foreach (var (index, dive) in _diving) {
      if (_clock >= dive.Start + SINK_TIME + CLOSE_TIME) _turningScratch.Add(index);
    }
    foreach (var index in _turningScratch) {
      _diving.Remove(index);
      if (!_pieces.TryGetValue(state.Grid.IndexToGridPosition(index), out var piece) || piece.IsTraveling || !IsInstanceValid(piece.Root)) continue;
      piece.Root.Transform = new Transform3D(Basis.Identity, piece.Look.Place);
      if (piece.Foam is { } foam) foam.Visible = true;
    }
    return _turningScratch.Count > 0;
  }

  /// <summary>Builds a tile that is going down or coming up, wherever it is now.</summary>
  private void LayDive(ClientGameState state, uint index, Dive dive) {
    var pos = state.Grid.IndexToGridPosition(index);
    var (where, isDown, fill) = Follow(pos, dive);
    _pose = isDown ? new Pose(Transform3D.Identity, AGES) : new Pose(where, AGES, CarriesAll: true);
    BuildTile(SiteAt(state, pos) with { IsWet = isDown, Fill = fill });
    Carry(pos, dive);
  }

  /// <summary>Takes whoever stands on such a tile along.</summary>
  private void Carry(Vector2I pos, Dive dive) {
    if (!_pieces.TryGetValue(pos, out var piece) || piece.IsTraveling || !IsInstanceValid(piece.Root)) return;
    // They have already been given the place that they end up in, and the foam that there will be.
    var dry = piece.Look.Place with { Y = piece.Look.Place.Y + (dive.IsSinking ? SHOAL : 0f) };
    var (where, _, fill) = Follow(pos, dive);
    piece.Root.Transform = where * new Transform3D(Basis.Identity, dry);
    if (piece.Foam is { } foam) foam.Visible = fill >= CLOSED;
  }

  /// <summary>
  /// Where a tile has taken what was on it when it was dry, whether it's as low as it gets, and how far the water has closed over
  /// it: that only happens while it's down.
  /// </summary>
  private (Transform3D Where, bool IsDown, float Fill) Follow(Vector2I pos, Dive dive) {
    var passed = (float)(_clock - dive.Start);
    var (sink, fill) = dive.IsSinking
      ? (Mathf.Clamp(passed / SINK_TIME, 0f, 1f), Mathf.Clamp((passed - SINK_TIME) / CLOSE_TIME, 0f, 1f))
      : (1f - Mathf.Clamp((passed - CLOSE_TIME) / SINK_TIME, 0f, 1f), 1f - Mathf.Clamp(passed / CLOSE_TIME, 0f, 1f));
    var hash = HashTile(pos.X, pos.Y);
    var axis = new Vector3(Chance(hash, 31) - 0.5f, 0f, Chance(hash, 32) - 0.5f).Normalized();
    var middle = TileOrigin(pos) + new Vector3(0f, LAND_TOP_Y, 0f);
    var depth = SHOAL * sink * sink * (3f - (2f * sink));
    var lean = new Basis(axis.IsZeroApprox() ? Vector3.Right : axis, LIST * Mathf.Sin(sink * Mathf.Pi) * (1f - (sink * 0.4f)));
    return (new Transform3D(lean, middle - (lean * middle) - new Vector3(0f, depth, 0f)), sink >= 1f, fill);
  }

  /// <summary>Land below the sea: the same water as next to it, and the ground shines through.</summary>
  private void LayFlood(in Site site, Color ground) {
    var (dry, sea) = (0, 0);
    for (var i = 0; i < _allDirs.Length; i++) {
      var next = site.Pos + _allDirs[i];
      if (!site.State.IsInside(next) || !IsShown(site.State, next) || IsWet(site.State, next)) continue;
      if (IsSea(site.State.Grid[next].Kind)) sea |= 1 << i;
      else dry |= 1 << i;
    }
    Lay(_models["terrain/water"], new Transform3D(Basis.Identity, site.Top), Shallows(ground, dry, sea, site.Fill), shadow: false, LoadMaterial(FLOOD_MATERIAL), isGround: true);
  }

  /// <summary>What <c>flood.gdshader</c> has to know about a tile, packed into the four numbers that there is room for.</summary>
  /// <param name="ground">Color of the land.</param>
  /// <param name="dry">The neighbors that are dry land, one bit for each.</param>
  /// <param name="sea">The ones that are open sea.</param>
  /// <param name="fill">How far the water has closed over it.</param>
  internal static Color Shallows(Color ground, int dry, int sea, float fill = 1f) {
    const float most = 0.98f;
    var color = ground.SrgbToLinear();
    return new Color((sea & 7) + Mathf.Min(color.R, most), ((sea >> 3) & 7) + Mathf.Min(color.G, most), (sea >> 6) + Mathf.Min(color.B, most), dry + ((1f - fill) * most));
  }
}
