namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;

/// <summary>
/// Pieces that have been told what to do. The server has to nod first, and until then they are up in the hand and look where they are about to
/// go: whoever has sent them sees at once that somebody has listened.
/// </summary>
public partial class BoardRenderer {
  /// <summary>Clearly higher than a piece that is only selected.</summary>
  private const float SENT = 0.22f;
  /// <summary>How long a piece that sets out takes to come down to the height of its steps.</summary>
  private const float SETTING_OUT = 0.13f;

  /// <summary>Where each of them is about to go.</summary>
  private readonly Dictionary<Vector2I, Vector2I> _sent = [];
  /// <summary>How high the pieces were that the last refresh has taken away: the ones that walk set out from there.</summary>
  private readonly Dictionary<Vector2I, float> _heights = [];

  /// <summary>Shows which pieces have something to do. Whoever isn't among them any more has done it, or doesn't have to.</summary>
  public void ShowOrders(ClientGameState state, IReadOnlyCollection<(Vector2I From, Vector2I To)> orders) {
    ArgumentNullException.ThrowIfNull(state);
    ArgumentNullException.ThrowIfNull(orders);
    EnsureInitialized();
    foreach (var done in _sent.Keys.Where(from => orders.All(order => order.From != from)).ToList()) {
      _sent.Remove(done);
      if (!_pieces.TryGetValue(done, out var piece) || !IsInstanceValid(piece.Root)) continue;
      Raise(piece, HeightOf(done));
      if (!piece.IsTraveling) Turn(piece, piece.Pivot.Rotation.Y);
    }
    foreach (var (from, to) in orders) {
      if (state.Troops[to].IsValid()) LayMarker("markers/attack", "target", _attackColor, StandingPlace(state, to), to);
      else LayMarker("markers/select", "select", _selectColor, TileTop(state, to), to);
      if (!_sent.TryAdd(from, to) || !_pieces.TryGetValue(from, out var piece) || !IsInstanceValid(piece.Root)) continue;
      Raise(piece, SENT);
      if (!piece.IsTraveling) Turn(piece, piece.Pivot.Rotation.Y, YawTowards(Compass.Towards(from, to)));
    }
  }

  private float HeightOf(Vector2I tile) => _sent.ContainsKey(tile) ? SENT : tile == _pickedUp ? PICKED_UP : 0f;

  /// <summary>Puts a new figurine as high as the one that it takes the place of.</summary>
  private static void Hold(Piece piece, float height) {
    foreach (var part in (Node3D?[])[piece.Figure, piece.Dial?.Node]) if (part != null) part.Position = part.Position with { Y = height };
  }

  /// <summary>Whoever was up in the hand comes down with the first step.</summary>
  private void SetOut(Piece piece, Vector2I from) {
    if (!_heights.TryGetValue(from, out var height) || height < 0.01f) return;
    Hold(piece, height);
    Raise(piece, 0f, SETTING_OUT, Tween.TransitionType.Sine);
  }
}
