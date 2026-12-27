namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;

/// <summary>Explorers: nobody gives them orders, and the tiles turn over as they go by.</summary>
public partial class BoardRenderer {
  private const float EXPLORER_STEP = 0.24f;

  /// <summary>Tiles that are known already, but wait face down for the explorer.</summary>
  private readonly HashSet<uint> _veiled = [];
  private Node3D? _explorer;

  /// <summary>
  /// Shows the way that an explorer has already gone, step by step. To be called before the refresh, so that the tiles it
  /// discovers wait for it.
  /// </summary>
  public void SendExplorer(ClientGameState state, IReadOnlyList<Vector2I> trail, uint playerId) {
    ArgumentNullException.ThrowIfNull(state);
    ArgumentNullException.ThrowIfNull(trail);
    EnsureInitialized();
    var stops = trail.Where(state.IsInside).ToList();
    if (stops.Count == 0 || state.WorldSize != _renderedWorldSize) return;
    if (_explorer != null) RefreshTiles(state, CallExplorerBack());

    for (var i = 0u; i < _lastShown.Length; i++) {
      if (!_lastShown[i] && state.IsTileExplored(i)) _veiled.Add(i);
    }

    var root = new Node3D { Name = "Explorer", Position = StopOf(state, stops[0]) };
    var figure = _models.PlaceFigure("units/explorer", state.EditionOf(playerId), state.ColorOf(playerId), material: LoadMaterial(FIGURINE_MATERIAL));
    figure.Scale = Vector3.One * PIECE_SIZE;
    root.AddChild(figure);
    _effectsRoot.AddChild(root);
    _explorer = root;

    var (tween, gait) = (Animate(root), Gait.OfExplorer(state.EditionOf(playerId)));
    tween.TweenCallback(Callable.From(() => LookAround(stops[0])));
    tween.TweenInterval(EXPLORER_STEP);
    for (var i = 1; i < stops.Count; i++) {
      var (last, next, gone) = (stops[i - 1], stops[i], i - 1);
      var yaw = YawTowards(Compass.Towards(last, next));
      var before = i > 1 ? YawTowards(Compass.Towards(stops[i - 2], last)) : yaw;
      tween.TweenMethod(Callable.From<float>(t => {
        var pose = gait.At(gone + t, stops.Count - 1);
        root.Position = StopOf(state, last).Lerp(StopOf(state, next), gait.Floats ? t : pose.Along) + new Vector3(0f, pose.Height * HOP_HEIGHT * 0.7f, 0f);
        root.Rotation = new Vector3(0f, Mathf.LerpAngle(before, yaw, Mathf.Min(1f, t * 3f)), 0f);
        (figure.Rotation, figure.Scale) = (pose.Turn, pose.Shape * PIECE_SIZE);
      }), 0f, 1f, EXPLORER_STEP * Mathf.Sqrt(gait.Slowness));
      tween.TweenCallback(Callable.From(() => LookAround(next)));
    }
    tween.TweenInterval(EXPLORER_STEP);
    tween.TweenCallback(Callable.From(() => {
      Puff(root.Position, 7, 0.7f);
      if (_lastState != null) RefreshTiles(_lastState, CallExplorerBack());
    }));
  }

  /// <summary>Explorers keep to the side of the tile that pieces leave free.</summary>
  private Vector3 StopOf(ClientGameState state, Vector2I pos) =>
    StandingPlace(state, pos, naval: false) + (state.Troops[pos].IsValid() ? new Vector3(-0.30f, 0f, 0.22f) : Vector3.Zero);

  /// <summary>Turns over the tiles next to the explorer, two steps away from the top of a mountain.</summary>
  private void LookAround(Vector2I pos) {
    if (_lastState is not { } state || !state.IsInside(pos)) return;
    var sight = state.Grid[pos].Kind == TileKind.Mountain ? 2 : 1;
    var found = _veiled.Where(index => Distance(state.Grid.IndexToGridPosition(index), pos) <= sight).ToList();
    if (found.Count == 0) return;
    _veiled.ExceptWith(found);
    RefreshTiles(state, found);
  }

  /// <summary>Takes the explorer off the board. Returns the tiles that were still waiting for it.</summary>
  private List<uint> CallExplorerBack() {
    if (_explorer != null && IsInstanceValid(_explorer)) _explorer.QueueFree();
    _explorer = null;
    var left = _veiled.ToList();
    _veiled.Clear();
    return left;
  }
}
