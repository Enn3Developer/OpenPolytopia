namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>Explorers: nobody gives them orders, and the tiles turn over as they go by.</summary>
internal sealed class Explorers(BoardRenderer board) : BoardPart(board) {
  private const float EXPLORER_STEP = 0.24f;

  /// <summary>Tiles that are known already, but wait face down for the explorer.</summary>
  public readonly HashSet<uint> _veiled = [];

  private Node3D? _explorer;

  /// <summary>Whether a tile waits for an explorer: it's known, but nobody can see it yet.</summary>
  public bool Wait(uint index) => _veiled.Contains(index);

  /// <summary>
  /// Shows the way that an explorer has already gone, step by step. To be called before the refresh, so that the tiles it
  /// discovers wait for it.
  /// </summary>
  public void Send(ClientGameState state, IReadOnlyList<Vector2I> trail, uint playerId) {
    var stops = trail.Where(state.IsInside).ToList();
    if (stops.Count == 0 || state.WorldSize != Board.WorldSize) return;
    if (_explorer != null) Board.RefreshTiles(state, CallBack());

    for (var i = 0u; i < state.WorldSize * state.WorldSize; i++) {
      if (!Sight.WasShown(i) && state.IsTileExplored(i)) _veiled.Add(i);
    }

    var root = new Node3D { Name = "Explorer", Position = StopOf(state, stops[0]) };
    var figure = Models.PlaceFigure("units/explorer", state.EditionOf(playerId), state.ColorOf(playerId), material: Materials.Figurine);
    figure.Scale = Vector3.One * PIECE_SIZE;
    root.AddChild(figure);
    Effects.Root.AddChild(root);
    _explorer = root;

    var (tween, gait) = (Effects.Animate(root), Gait.OfExplorer(state.EditionOf(playerId)));
    tween.TweenCallback(Callable.From(() => LookAround(stops[0])));
    tween.TweenInterval(EXPLORER_STEP);
    for (var i = 1; i < stops.Count; i++) {
      var (last, next, gone) = (stops[i - 1], stops[i], i - 1);
      var yaw = YawTowards(Compass.Towards(last, next));
      var before = i > 1 ? YawTowards(Compass.Towards(stops[i - 2], last)) : yaw;
      tween.TweenMethod(Callable.From<float>(t => {
        var pose = gait.At(gone + t, stops.Count - 1);
        root.Position = StopOf(state, last).Lerp(StopOf(state, next), gait.Floats ? t : pose.Along) + new Vector3(0f, pose.Height * Moves.HOP_HEIGHT * 0.7f, 0f);
        root.Rotation = new Vector3(0f, Mathf.LerpAngle(before, yaw, Mathf.Min(1f, t * 3f)), 0f);
        (figure.Rotation, figure.Scale) = (pose.Turn, pose.Shape * PIECE_SIZE);
      }), 0f, 1f, EXPLORER_STEP * Mathf.Sqrt(gait.Slowness));
      tween.TweenCallback(Callable.From(() => LookAround(next)));
    }
    tween.TweenInterval(EXPLORER_STEP);
    tween.TweenCallback(Callable.From(() => {
      Effects.Puff(root.Position, 7, 0.7f);
      if (State != null) Board.RefreshTiles(State, CallBack());
    }));
  }

  /// <summary>Explorers keep to the side of the tile that pieces leave free.</summary>
  private Vector3 StopOf(ClientGameState state, Vector2I pos) =>
    Sight.StandingPlace(state, pos, naval: false) + (state.Troops[pos].IsValid() ? new Vector3(-0.30f, 0f, 0.22f) : Vector3.Zero);

  /// <summary>Turns over the tiles next to the explorer, two steps away from the top of a mountain.</summary>
  private void LookAround(Vector2I pos) {
    if (State is not { } state || !state.IsInside(pos)) return;
    var sight = state.Grid[pos].Kind == TileKind.Mountain ? 2 : 1;
    var found = _veiled.Where(index => Distance(state.Grid.IndexToGridPosition(index), pos) <= sight).ToList();
    if (found.Count == 0) return;
    _veiled.ExceptWith(found);
    Board.RefreshTiles(state, found);
  }

  /// <summary>Takes the explorer off the board. Returns the tiles that were still waiting for it.</summary>
  public List<uint> CallBack() {
    if (_explorer != null && IsInstanceValid(_explorer)) _explorer.QueueFree();
    _explorer = null;
    var left = _veiled.ToList();
    _veiled.Clear();
    return left;
  }
}
