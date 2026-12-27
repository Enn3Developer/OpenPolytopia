namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>
/// Land that the sea takes, and gives back. A tile goes down with everything that is on it until it is as low as the sea, and
/// then the water closes over it from all sides; when somebody drains it, all of that happens the other way round.
/// </summary>
internal sealed class Tides(BoardRenderer board) : BoardPart(board), ITileShow {
  private const float SINK_TIME = 0.50f;
  private const float CLOSE_TIME = 0.62f;

  /// <summary>From here on the water has got to whatever stands on a tile.</summary>
  public const float CLOSED = 0.9f;

  /// <summary>How far a tile leans while it goes down or comes up.</summary>
  private const float LIST = 0.075f;

  private const float SHOAL = LAND_TOP_Y - WATER_TOP_Y;

  /// <summary>A tile on its way down, or up again.</summary>
  /// <param name="Start">Since when, on <see cref="BoardRenderer.Clock"/>.</param>
  /// <param name="IsSinking">Which way it goes.</param>
  /// <param name="HasSplashed">Whether it has gone through the surface.</param>
  private readonly record struct Dive(double Start, bool IsSinking, bool HasSplashed = false);

  private readonly Dictionary<uint, Dive> _diving = [];
  private readonly List<uint> _done = [];

  /// <summary>Tiles that are flooded by now, but not as far as anybody can see: whoever does it is still on the way.</summary>
  private readonly HashSet<Vector2I> _stillDry = [];

  /// <summary>Where there was water the last time that anybody looked.</summary>
  private bool[] _lastWet = [];

  public bool IsBusy => _diving.Count > 0;
  public bool Holds(uint index) => _diving.ContainsKey(index);
  public void Forget() => _diving.Clear();
  /// <summary>Whether somebody is on the way who brings water along.</summary>
  internal bool IsWaiting => _stillDry.Count > 0;
  /// <summary>Whether a tile is flooded, but nobody can see it yet.</summary>
  public bool IsStillDry(Vector2I tile) => _stillDry.Contains(tile);
  /// <summary>Nobody is on the way any more who brings water along.</summary>
  public void ForgetWhoBringsWater() => _stillDry.Clear();

  /// <summary>Leaves a tile dry until whoever floods it gets there: a shot, or somebody who carries the water along.</summary>
  public void Hold(Vector2I tile) {
    if (State is not { } state || !_stillDry.Add(tile)) return;
    var index = state.Grid.GridPositionToIndex(tile);
    _diving.Remove(index);
    if (index < _lastWet.Length) _lastWet[index] = false;
    Show(state, index);
  }

  public void LetIn(Vector2I tile) {
    if (!_stillDry.Remove(tile) || State is not { } state) return;
    Watch(state);
    Show(state, state.Grid.GridPositionToIndex(tile));
  }

  /// <summary>Lets it in after a while, whatever happens in the meantime to the piece that brings it.</summary>
  public void LetIn(Vector2I tile, float after) {
    if (!_stillDry.Contains(tile)) return;
    var tween = Effects.Animate();
    tween.TweenInterval(after);
    tween.TweenCallback(Callable.From(() => LetIn(tile)));
  }

  private void Show(ClientGameState state, uint index) {
    Landscape.Rebuild(state);
    Pieces.Put(state, index, animate: true, wasThere: true);
    // Right now: a tile on its way down can't be missing until the next frame.
    if (Board.IsProcessing()) Board.LayMovingThings(state);
  }

  /// <summary>Finds the tiles that have gone below the sea since the last time, and the ones that have come out of it.</summary>
  public void Watch(ClientGameState state, bool animate = true) {
    var cells = state.WorldSize * state.WorldSize;
    if (_lastWet.Length != (int)cells) (_lastWet, animate) = (new bool[cells], false);
    for (var i = 0u; i < cells; i++) {
      var pos = state.Grid.IndexToGridPosition(i);
      var wet = Sight.IsWet(state, pos) && Sight.IsShown(state, pos);
      if (wet == _lastWet[i]) continue;
      _lastWet[i] = wet;
      _diving.Remove(i);
      Frost.Drop(i);
      Works.Drop(i);
      // What has just been turned over was like that before.
      if (!animate || Board.IsTooFast || Discovery.Holds(i) || !Sight.IsShown(state, pos)) continue;
      _diving[i] = new Dive(Board.Clock, wet);
      Board.Wake();
    }
  }

  public bool GoOn(ClientGameState state) {
    _done.Clear();
    foreach (var (index, dive) in _diving) {
      if (!dive.HasSplashed && Board.Clock >= dive.Start + (dive.IsSinking ? SINK_TIME * 0.9f : CLOSE_TIME)) _done.Add(index);
    }
    foreach (var index in _done) {
      _diving[index] = _diving[index] with { HasSplashed = true };
      Effects.Splash(TileOrigin(state.Grid.IndexToGridPosition(index)) + new Vector3(0f, WATER_TOP_Y + 0.05f, 0f), 14, 1.25f);
      Board.Make(Noise.Splash);
    }

    _done.Clear();
    foreach (var (index, dive) in _diving) {
      if (Board.Clock >= dive.Start + SINK_TIME + CLOSE_TIME) _done.Add(index);
    }
    foreach (var index in _done) {
      _diving.Remove(index);
      if (!Pieces.All.TryGetValue(state.Grid.IndexToGridPosition(index), out var piece) || piece.IsTraveling || !IsInstanceValid(piece.Root)) continue;
      piece.Root.Transform = new Transform3D(Basis.Identity, piece.Look.Place);
      if (piece.Foam is { } foam) foam.Visible = true;
    }
    return _done.Count > 0;
  }

  public void Lay(ClientGameState state) {
    foreach (var (index, dive) in _diving) LayDive(state, index, dive);
  }

  /// <summary>Builds a tile that is going down or coming up, wherever it is now.</summary>
  private void LayDive(ClientGameState state, uint index, Dive dive) {
    var pos = state.Grid.IndexToGridPosition(index);
    var (where, isDown, fill) = Follow(pos, dive);
    Placer.TilePose = isDown ? new Pose(Transform3D.Identity, Pose.AGES) : new Pose(where, Pose.AGES, CarriesAll: true);
    Landscape.BuildTile(Landscape.SiteAt(state, pos) with { IsWet = isDown, Fill = fill });
    Carry(pos, dive);
  }

  /// <summary>Takes whoever stands on a tile along, if that tile is on its way.</summary>
  public void Carry(uint index, Vector2I pos) {
    if (_diving.TryGetValue(index, out var dive)) Carry(pos, dive);
  }

  /// <summary>Takes whoever stands on such a tile along.</summary>
  private void Carry(Vector2I pos, Dive dive) {
    if (!Pieces.All.TryGetValue(pos, out var piece) || piece.IsTraveling || !IsInstanceValid(piece.Root)) return;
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
    var passed = (float)(Board.Clock - dive.Start);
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
}
