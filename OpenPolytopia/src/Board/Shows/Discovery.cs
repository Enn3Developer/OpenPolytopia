namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>
/// How the unknown becomes known: the tiles leap up and turn over one after the other, away from whoever gets there. The land
/// is on their back, and what stands on it comes up once they are down again.
/// </summary>
internal sealed class Discovery(BoardRenderer board) : BoardPart(board), ITileShow {
  private const float TURN_OVER_TIME = 0.44f;
  private const float LEAP = 0.72f;

  /// <summary>Between a tile and the next one, unless there are so many that nobody would wait for the last.</summary>
  private const float RIPPLE = 0.055f;

  private const float LONGEST_RIPPLE = 1.3f;

  /// <summary>The models of the tiles are open below. In the air there are two of them back to back, each half as thick.</summary>
  private const float HALF_TILE = 0.18f;

  /// <summary>A tile that is being turned over.</summary>
  /// <param name="Start">When it leaves its place, on <see cref="BoardRenderer.Clock"/>.</param>
  /// <param name="Axis">What it turns around.</param>
  /// <param name="IsDown">Whether it is back in its place, with the land up.</param>
  private readonly record struct TurningTile(double Start, Vector3 Axis, bool IsDown = false);

  private readonly Dictionary<uint, TurningTile> _turning = [];
  private readonly List<uint> _done = [];

  public bool IsBusy => _turning.Count > 0;
  public bool Holds(uint index) => _turning.ContainsKey(index);
  public void Forget() => _turning.Clear();
  /// <summary>How many tiles are in the air, or wait for their turn.</summary>
  internal int Leaping => _turning.Values.Count(tile => !tile.IsDown);

  /// <summary>Whether a tile is still in the air, or waits for its turn: what is on it can't be seen yet.</summary>
  public bool IsInTheAir(uint index) => _turning.TryGetValue(index, out var tile) && !tile.IsDown;

  /// <summary>Puts a tile in its place without waiting for it to turn: there is somebody who wants to stand on it.</summary>
  public void PutDown(uint index) {
    if (IsInTheAir(index)) _turning[index] = new TurningTile(Board.Clock - TURN_OVER_TIME, Vector3.Up, IsDown: true);
  }

  /// <summary>Gets some tiles ready to be turned over, the closest first.</summary>
  public void TurnOver(ClientGameState state, IReadOnlyCollection<uint> found) {
    // Too fast to see anything: whatever was still on its way is there.
    if (Board.IsTooFast) Bells.Forget();
    if (found.Count == 0 || Board.IsTooFast) return;

    // They turn away from what was known before.
    var fresh = found.ToHashSet();
    var (from, count) = (Vector2.Zero, 0);
    foreach (var index in fresh) {
      foreach (var dir in AROUND) {
        var next = state.Grid.IndexToGridPosition(index) + dir;
        if (!Sight.IsShown(state, next) || fresh.Contains(state.Grid.GridPositionToIndex(next))) continue;
        from += next;
        count++;
      }
    }
    if (count > 0) from /= count;
    else foreach (var index in fresh) from += (Vector2)state.Grid.IndexToGridPosition(index) / fresh.Count;

    var step = Mathf.Min(RIPPLE, LONGEST_RIPPLE / fresh.Count);
    var turn = 0;
    foreach (var (index, way) in fresh.Select(index => (index, state.Grid.IndexToGridPosition(index) - from)).OrderBy(tile => tile.Item2.LengthSquared()).ThenBy(tile => tile.Item2.Angle())) {
      var across = Mathf.Abs(way.X) > Mathf.Abs(way.Y);
      var axis = across ? new Vector3(0f, 0f, way.X > 0f ? -1f : 1f) : new Vector3(way.Y > 0f ? 1f : -1f, 0f, 0f);
      _turning[index] = new TurningTile(Board.Clock + (turn++ * step), axis);
    }
    Board.Wake();
  }

  public bool GoOn(ClientGameState state) {
    _done.Clear();
    foreach (var (index, tile) in _turning) {
      if (!tile.IsDown && Board.Clock >= tile.Start + TURN_OVER_TIME) _done.Add(index);
    }
    foreach (var index in _done) {
      _turning[index] = _turning[index] with { IsDown = true };
      Signs.Hang(state, index);
      Pieces.Put(state, index, animate: true, wasThere: true);
    }
    if (_done.Count > 0) Centipedes.Link(state);
    Markers.ShowWaiting();

    _done.Clear();
    foreach (var (index, tile) in _turning) {
      if (Board.Clock >= tile.Start + TURN_OVER_TIME + Pose.GROW_TIME + Pose.GROW_SPREAD) _done.Add(index);
    }
    foreach (var index in _done) _turning.Remove(index);
    return _done.Count > 0;
  }

  public void Lay(ClientGameState state) {
    foreach (var (index, tile) in _turning) {
      var pos = state.Grid.IndexToGridPosition(index);
      var site = Landscape.SiteAt(state, pos);
      if (tile.IsDown) {
        Placer.TilePose = new Pose(Transform3D.Identity, (float)(Board.Clock - tile.Start) - TURN_OVER_TIME);
        Landscape.BuildTile(site);
        continue;
      }

      var t = Mathf.Clamp((float)(Board.Clock - tile.Start) / TURN_OVER_TIME, 0f, 1f);
      var angle = Mathf.Pi * t * t * (3f - (2f * t));
      // Seas are lower than what covers them.
      var (cover, land) = (TileOrigin(pos) + new Vector3(0f, LAND_TOP_Y, 0f), site.Top);
      var middle = cover.Lerp(land, t) + new Vector3(0f, (4f * t * (1f - t) * LEAP) - HALF_TILE, 0f);
      Placer.TilePose = new Pose(InTheAir(cover, middle, tile.Axis, angle), 0f);
      Landscape.LayCover(site);
      Placer.TilePose = new Pose(InTheAir(land, middle, tile.Axis, angle + Mathf.Pi), 0f);
      Landscape.LayGround(site);
    }
  }

  /// <summary>Takes one side of a tile from where it lies to where it is while it turns around its middle.</summary>
  private static Transform3D InTheAir(Vector3 rest, Vector3 middle, Vector3 axis, float angle) =>
    new Transform3D(new Basis(axis, angle), middle) *
    new Transform3D(Basis.FromScale(new Vector3(1f, 0.5f, 1f)), new Vector3(0f, HALF_TILE, 0f)) *
    new Transform3D(Basis.Identity, -rest);
}
