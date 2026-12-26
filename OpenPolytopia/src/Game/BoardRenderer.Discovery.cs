namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// How the unknown becomes known: the tiles leap up and turn over one after the other, away from whoever gets there. The land
/// is on their back, and what stands on it comes up once they are down again.
/// </summary>
public partial class BoardRenderer {
  private const float TURN_OVER_TIME = 0.44f;
  private const float GROW_TIME = 0.28f;
  /// <summary>Not everything on a tile comes up in the same moment.</summary>
  private const float GROW_SPREAD = 0.12f;
  private const float LEAP = 0.72f;
  /// <summary>Between a tile and the next one, unless there are so many that nobody would wait for the last.</summary>
  private const float RIPPLE = 0.055f;
  private const float LONGEST_RIPPLE = 1.3f;
  /// <summary>The models of the tiles are open below. In the air there are two of them back to back, each half as thick.</summary>
  private const float HALF_TILE = 0.18f;

  /// <summary>A tile that is being turned over.</summary>
  /// <param name="Start">When it leaves its place, on <see cref="_clock"/>.</param>
  /// <param name="Axis">What it turns around.</param>
  /// <param name="IsDown">Whether it is back in its place, with the land up.</param>
  private readonly record struct TurningTile(double Start, Vector3 Axis, bool IsDown = false);

  /// <summary>
  /// Where the ground of a tile is at this moment, how long ago it came down, and whether everything on it goes along, or only what
  /// somebody has built there.
  /// </summary>
  private readonly record struct Pose(Transform3D Ground, float SinceDown, bool CarriesAll = false, bool CarriesWorks = false);
  /// <summary>Long enough for everything to have come up.</summary>
  private const float AGES = 60f;

  private readonly Dictionary<uint, TurningTile> _turning = [];
  private readonly List<uint> _turningScratch = [];
  private ModelBatcher _moving = null!;
  /// <summary>The pose of the tile that is being built, when it is one that moves.</summary>
  private Pose? _pose;
  /// <summary>Markers on tiles that are not down yet.</summary>
  private readonly List<(uint Index, Node3D Marker)> _waiting = [];
  private double _clock;

  /// <summary>Whether a tile is still in the air, or waits for its turn: what is on it can't be seen yet.</summary>
  private bool IsInTheAir(uint index) => _turning.TryGetValue(index, out var tile) && !tile.IsDown;

  /// <summary>Puts a tile in its place without waiting for it to turn: there is somebody who wants to stand on it.</summary>
  private void PutDown(uint index) {
    if (IsInTheAir(index)) _turning[index] = new TurningTile(_clock - TURN_OVER_TIME, Vector3.Up, IsDown: true);
  }

  /// <summary>Gets some tiles ready to be turned over, the closest first.</summary>
  private void TurnOver(ClientGameState state, IReadOnlyCollection<uint> found) {
    // Too fast to see anything: whatever was still on its way is there.
    if (Pace >= BLUR) _ringing.Clear();
    if (found.Count == 0 || Pace >= BLUR) return;

    // They turn away from what was known before.
    var fresh = found.ToHashSet();
    var (from, count) = (Vector2.Zero, 0);
    foreach (var index in fresh) {
      foreach (var dir in _allDirs) {
        var next = state.Grid.IndexToGridPosition(index) + dir;
        if (!IsShown(state, next) || fresh.Contains(state.Grid.GridPositionToIndex(next))) continue;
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
      _turning[index] = new TurningTile(_clock + (turn++ * step), axis);
    }
    SetProcess(true);
  }

  public override void _Process(double delta) {
    if (_lastState is not { } state) {
      SetProcess(false);
      return;
    }
    _clock += delta * Pace;

    _turningScratch.Clear();
    foreach (var (index, tile) in _turning) {
      if (!tile.IsDown && _clock >= tile.Start + TURN_OVER_TIME) _turningScratch.Add(index);
    }
    foreach (var index in _turningScratch) {
      _turning[index] = _turning[index] with { IsDown = true };
      AttachCityLabel(state, index);
      PutPiece(state, index, animate: true, wasThere: true);
    }
    if (_turningScratch.Count > 0) LinkCentipedes(state);
    ShowWaitingMarkers();

    _turningScratch.Clear();
    foreach (var (index, tile) in _turning) {
      if (_clock >= tile.Start + TURN_OVER_TIME + GROW_TIME + GROW_SPREAD) _turningScratch.Add(index);
    }
    foreach (var index in _turningScratch) _turning.Remove(index);
    var isDone = _turningScratch.Count > 0;
    isDone |= SettleDives(state) | SettleFrost(state) | SettleWorks(state) | SettleBells(state) | SettleSmoke() | _laysSoon;
    _laysSoon = false;
    if (isDone) RebuildScenery(state);

    LayMovingThings(state);
    if (_turning.Count == 0 && _diving.Count == 0 && _shivering.Count == 0 && _working.Count == 0 && _ringing.Count == 0 && _smoldering.Count == 0) SetProcess(false);
  }

  /// <summary>Stops everything where it is, without waiting for the end.</summary>
  private void ForgetDiscoveries() {
    _turning.Clear();
    _diving.Clear();
    _shivering.Clear();
    _working.Clear();
    _ringing.Clear();
    _smoldering.Clear();
    _waiting.Clear();
    _moving.Begin();
    _moving.Commit(_everywhere);
    SetProcess(false);
  }

  private void LayMovingThings(ClientGameState state) {
    _moving.Begin();
    foreach (var (index, tile) in _turning) {
      var pos = state.Grid.IndexToGridPosition(index);
      var site = SiteAt(state, pos);
      if (tile.IsDown) {
        _pose = new Pose(Transform3D.Identity, (float)(_clock - tile.Start) - TURN_OVER_TIME);
        BuildTile(site);
        continue;
      }

      var t = Mathf.Clamp((float)(_clock - tile.Start) / TURN_OVER_TIME, 0f, 1f);
      var angle = Mathf.Pi * t * t * (3f - (2f * t));
      // Seas are lower than what covers them.
      var (cover, land) = (TileOrigin(pos) + new Vector3(0f, LAND_TOP_Y, 0f), site.Top);
      var middle = cover.Lerp(land, t) + new Vector3(0f, (4f * t * (1f - t) * LEAP) - HALF_TILE, 0f);
      _pose = new Pose(InTheAir(cover, middle, tile.Axis, angle), 0f);
      LayCover(site);
      _pose = new Pose(InTheAir(land, middle, tile.Axis, angle + Mathf.Pi), 0f);
      LayGround(site);
    }
    foreach (var (index, dive) in _diving) LayDive(state, index, dive);
    foreach (var (index, tile) in _shivering) LayShiver(state, index, tile);
    foreach (var (index, work) in _working) LaySite(state, index, work);
    foreach (var (index, flowers) in _ringing) LayBells(state, index, flowers);
    LaySmoldering(state);
    _pose = null;
    _moving.Commit(_everywhere);
  }

  private void ShowWaitingMarkers() => _waiting.RemoveAll(waiting => {
    if (IsInTheAir(waiting.Index)) return false;
    if (IsInstanceValid(waiting.Marker)) waiting.Marker.Visible = true;
    return true;
  });

  /// <summary>Takes one side of a tile from where it lies to where it is while it turns around its middle.</summary>
  private static Transform3D InTheAir(Vector3 rest, Vector3 middle, Vector3 axis, float angle) =>
    new Transform3D(new Basis(axis, angle), middle) *
    new Transform3D(Basis.FromScale(new Vector3(1f, 0.5f, 1f)), new Vector3(0f, HALF_TILE, 0f)) *
    new Transform3D(Basis.Identity, -rest);

  /// <summary>Puts a piece in its place or, when its tile is being turned over, wherever it is now.</summary>
  /// <param name="model">Model to place.</param>
  /// <param name="place">Where it goes in the end.</param>
  /// <param name="dye">Custom data for the paint.</param>
  /// <param name="shadow">Whether it casts a shadow.</param>
  /// <param name="material">Instead of the usual paint.</param>
  /// <param name="isGround">Whether it is the tile itself, and not something on it.</param>
  /// <param name="isSheet">Whether it only gets wider when it comes up, and not any thicker.</param>
  private void Lay(PieceModel model, Transform3D place, Color dye, bool shadow = true, Material? material = null, bool isGround = false, bool isSheet = false, float roam = ModelBatcher.SWAY) {
    if (_rise is { } rise) place = rise * place;
    if (_pose is not { } pose) {
      _scenery.Add(model, place, dye, shadow, material, roam);
      return;
    }
    if (isGround || pose.CarriesAll) {
      // Whatever is up in the air has a shadow, even if it doesn't need one when it lies down.
      _moving.Add(model, pose.Ground * place, dye, shadow || pose.SinceDown <= 0f, material, roam);
      return;
    }
    var late = Mathf.PosMod((place.Origin.X * 7.3f) + (place.Origin.Z * 4.7f), 1f) * GROW_SPREAD;
    var size = SpringUp((pose.SinceDown - late) / GROW_TIME);
    if (size > 0f) _moving.Add(model, pose.Ground * new Transform3D(place.Basis.Scaled(new Vector3(size, isSheet ? 1f : size, size)), place.Origin), dye, shadow, material, roam);
  }

  /// <summary>From nothing to the right size, going a little over it before settling.</summary>
  private static float SpringUp(float t) {
    if (t <= 0f) return 0f;
    if (t >= 1f) return 1f;
    const float spring = 1.9f;
    var left = t - 1f;
    return 1f + ((spring + 1f) * left * left * left) + (spring * left * left);
  }
}
