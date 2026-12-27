namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>What keeps the parts of a centipede together: a row of rings from each segment to the one in front of it.</summary>
internal sealed partial class Centipedes(BoardRenderer board) : BoardPart(board) {
  private const int MOST_RINGS = 6;
  private readonly Dictionary<Vector2I, Links> _links = [];

  /// <summary>How many segments hang on somebody.</summary>
  internal int Count => _links.Count;

  public void Clear() => _links.Clear();

  public void Link(ClientGameState state) {
    foreach (var (pos, link) in _links.ToList()) {
      if (Pieces.All.GetValueOrDefault(pos) == link.Behind && state.FrontOf(pos) is { } front && Pieces.All.GetValueOrDefault(front) == link.Ahead) continue;
      _links.Remove(pos);
      link.QueueFree();
    }
    foreach (var (pos, piece) in Pieces.All) {
      if (piece.Look.Type != TroopType.Segment || _links.ContainsKey(pos)) continue;
      if (state.FrontOf(pos) is not { } front || !Pieces.All.TryGetValue(front, out var ahead)) continue;
      var link = new Links(ahead, piece);
      for (var i = 0; i < MOST_RINGS; i++) link.AddChild(Models[ModelLibrary.BodyFile("units/link", piece.Look.Edition)].Place(state.ColorOf(piece.Look.Player), piece.Look.Spent, Materials.Figurine));
      if (piece.Look.Status.HasFlag(TroopStatusFlags.Poisoned)) Figurines.Sicken(link);
      _links[pos] = link;
      Board.TroopsRoot.AddChild(link);
    }
  }

  /// <summary>The rings between two pieces: they follow both of them, whatever they are doing.</summary>
  private sealed partial class Links : Node3D {
    private const float RING = 0.175f;
    /// <summary>From the middle of a part to where its rings begin, forwards and backwards.</summary>
    private const float NECK = 0.17f;
    private const float RUMP = 0.17f;
    private const float RUMP_OF_HEAD = 0.25f;

    private Transform3D _lastAhead;
    private Transform3D _lastBehind;

    public Piece Ahead { get; } = null!;
    public Piece Behind { get; } = null!;

    public Links() { }

    public Links(Piece ahead, Piece behind) {
      (Ahead, Behind) = (ahead, behind);
      Name = "Links";
    }

    public override void _Ready() => Follow();
    public override void _Process(double delta) => Follow();

    private void Follow() {
      if (!IsInstanceValid(Ahead.Pivot) || !IsInstanceValid(Behind.Pivot) || !Ahead.Pivot.IsInsideTree() || !Behind.Pivot.IsInsideTree()) return;
      var (ahead, behind) = (Ahead.Pivot.GlobalTransform, Behind.Pivot.GlobalTransform);
      if (ahead == _lastAhead && behind == _lastBehind) return;
      (_lastAhead, _lastBehind) = (ahead, behind);

      // The row bends like a spine: it leaves both parts the way they look.
      var (pull, push) = (behind.Basis.Z, ahead.Basis.Z);
      var from = behind.Origin + (pull * NECK);
      var to = ahead.Origin - (push * (Ahead.Look.Type == TroopType.Segment ? RUMP : RUMP_OF_HEAD));
      var gap = from.DistanceTo(to);
      var rings = Mathf.Clamp(Mathf.RoundToInt(gap / RING), 1, MOST_RINGS);
      var handle = gap / 3f;
      for (var i = 0; i < GetChildCount(); i++) {
        var ring = GetChild<Node3D>(i);
        ring.Visible = i < rings;
        if (!ring.Visible) continue;
        var t = (i + 0.5f) / rings;
        var (bend, stretch) = (from.BezierInterpolate(from + (pull * handle), to - (push * handle), to, t), from.BezierDerivative(from + (pull * handle), to - (push * handle), to, t));
        ring.Transform = new Transform3D(stretch.LengthSquared() < 0.0001f ? Basis.Identity : Basis.LookingAt(stretch, Vector3.Up, useModelFront: true), bend).ScaledLocal(Vector3.One * PIECE_SIZE);
      }
    }
  }
}
