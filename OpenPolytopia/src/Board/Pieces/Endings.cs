namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>How a player leaves the board, and how a match ends.</summary>
internal sealed class Endings(BoardRenderer board) : BoardPart(board) {
  /// <summary>Seconds between a piece that falls and the next, and between the first and the last one.</summary>
  private const float NEXT_FALL = 0.11f, ALL_FALLS = 1.1f;

  /// <summary>Seconds that joy needs to get to the next tile, and to the last one.</summary>
  private const float NEXT_HOP = 0.09f, ALL_HOPS = 0.9f;

  /// <summary>Seconds from the first hop until everybody has seen enough.</summary>
  private const float PARTY = 2.9f;

  private static readonly Color _birch = Color.FromHtml("#D9B98A");
  private LastAct? _act;

  private LastAct Act {
    get {
      if (_act == null || !IsInstanceValid(_act)) Board.AddChild(_act = new LastAct { Name = "LastAct" });
      return _act;
    }
  }

  /// <summary>Whatever is still falling or hopping is gone.</summary>
  public void Clear() {
    if (_act != null && GodotObject.IsInstanceValid(_act)) _act.Clear();
  }

  /// <summary>
  /// Takes a player off the board: the pieces that have just lost their owner fall one after the other, the closest to where it
  /// happened first, roll a little and are picked up.
  /// </summary>
  public void SayGoodbye(uint player, Vector2I from) {
    var leaving = Pieces.Fallen.Where(piece => piece.Value.Player == player).OrderBy(piece => (piece.Key - from).LengthSquared()).ToList();
    // Nobody can follow it at that speed.
    if (leaving.Count == 0 || Board.IsTooFast) return;
    Act.Pace = Board.Pace;
    var step = Mathf.Min(NEXT_FALL, ALL_FALLS / leaving.Count);
    for (var i = 0; i < leaving.Count; i++) {
      var (pos, look) = leaving[i];
      var (piece, chance) = (new Node3D { Position = look.Place }, new Random((pos.X * 97) + pos.Y));
      piece.AddChild(Figurines.Figurine(look).Pivot);
      var isLong = ModelLibrary.IsLongUnit(look.Type) || ModelLibrary.IsNavalUnit(look.Type);
      var roll = (isLong ? 0.22f : Mathf.Lerp(0.8f, 1.7f, chance.NextSingle())) * (chance.Next(2) == 0 ? 1f : -1f);
      var (shape, way) = (new Silhouette(Models, look.Type, look.Edition, PIECE_SIZE), WayDown(look, pos, from, isLong, chance));
      // From a mountain or from the coast its head ends up lower than its foot.
      var drop = look.Place.Y - Sight.HeightAt(look.Place + (way * shape.Height * 0.8f));
      Act.Drop(piece, new Toppling(shape, look.Yaw, way, roll, drop), i * step);
    }
  }

  /// <summary>
  /// Where a piece falls: away from where the blow came from, but never on what stands behind it. What is longer than wide goes
  /// down on its side.
  /// </summary>
  private static Vector3 WayDown(PieceLook look, Vector2I pos, Vector2I from, bool isLong, Random chance) {
    var front = new Vector3(1f, 0f, 1f).Normalized();
    var way = new Vector3(pos.X - from.X, 0f, pos.Y - from.Y);
    way = (way.LengthSquared() < 0.1f ? front : way.Normalized()).Rotated(Vector3.Up, Mathf.Lerp(-0.6f, 0.6f, chance.NextSingle()));
    var isAgainstSomething = !look.Place.IsEqualApprox(TileOrigin(pos) with { Y = look.Place.Y });
    if (isAgainstSomething && way.Dot(front) < 0.35f) way = (way + (front * 1.4f)).Normalized();
    if (!isLong) return way;
    var side = Vector3.Right.Rotated(Vector3.Up, look.Yaw);
    return side.Dot(isAgainstSomething ? front : way) < 0f ? -side : side;
  }

  /// <summary>
  /// The match has been won: the pieces of the winner hop for joy, from the capital to the farthest one, and somebody throws
  /// confetti. It waits for whoever is still falling. Returns the seconds until it has been seen.
  /// </summary>
  public float Celebrate(ClientGameState state, uint winner) {
    var after = _act != null && IsInstanceValid(_act) ? _act.FallsFor : 0f;
    if (winner == 0) return after;
    Dials.PutAway();

    bool HasWon(uint player) => player == winner || state.AreTeammates(player, winner);
    var happy = Pieces.All.Where(piece => HasWon(piece.Value.Look.Player)).ToList();
    var home = state.CapitalOf(winner) ?? (happy.Count > 0 ? happy[0].Key : new Vector2I((int)state.WorldSize / 2, (int)state.WorldSize / 2));
    float Far(Vector2I pos) => ((Vector2)(pos - home)).Length();
    var step = Mathf.Min(NEXT_HOP, ALL_HOPS / Mathf.Max(1f, happy.Count > 0 ? happy.Max(piece => Far(piece.Key)) : 1f));
    foreach (var (pos, piece) in happy) {
      var floats = Moves.Glides(piece);
      Act.Cheer(() => Pieces.All.TryGetValue(pos, out var now) && IsInstanceValid(now.Figure) ? now.Figure : null, state.KitOf(piece.Look.Player).Cheer, after + (step * Far(pos)), floats ? 0.35f : 1f);
    }
    IMatch match = state;
    foreach (var id in state.Players.Where(player => HasWon(player.PlayerId)).SelectMany(player => match.CityIdsOf((int)player.PlayerId)).ToList()) {
      if (match.FindCityPosition(id) is { } city && Sight.IsShown(state, city)) Act.After(after + (step * Far(city)), () => Effects.Burst(city, UiTheme.BrassLight, 14));
    }

    var color = state.ColorOf(winner);
    Act.After(after + 0.1f, () => Toss(color, color, color.Lightened(0.35f), UiTheme.BrassLight, UiTheme.Cream, _birch));
    return after + PARTY;
  }

  /// <summary>Somebody throws confetti over whatever can be seen of the table.</summary>
  private void Toss(params Color[] colors) =>
    Act.Rain(root => new Confetti(root, Models, Materials.Scenery, Board.Room.Direction, ViewOfTheTable(), Sight.HeightAt, colors));

  /// <summary>A new year is not of one player more than of another.</summary>
  public void TossForEverybody() => Toss(TechCatalog.SeatColor(1), TechCatalog.SeatColor(2), TechCatalog.SeatColor(3), TechCatalog.SeatColor(4), UiTheme.BrassLight, UiTheme.Cream);

  /// <summary>What can be seen of the table now: its middle, and how far it goes to the right and up from there.</summary>
  private (Vector3 Middle, Vector3 Right, Vector3 Up) ViewOfTheTable() {
    var view = IsometricCamera.View;
    var (right, away) = (view.X, (view.Y with { Y = 0f }).Normalized());
    var middle = new Vector3(Board.WorldSize * 0.5f, 0f, Board.WorldSize * 0.5f);
    if (Board.GetViewport()?.GetCamera3D() is not { Projection: Camera3D.ProjectionType.Orthogonal } camera) return (middle, right * 9f, away * 9f);
    var (place, screen) = (camera.GlobalPosition, Board.GetViewport().GetVisibleRect().Size);
    middle = place - (view.Z * (place.Y / view.Z.Y));
    // What is far looks shorter than it is.
    return (middle, right * camera.Size * 0.5f * screen.X / Mathf.Max(1f, screen.Y), away * camera.Size * 0.5f / view.Z.Y);
  }
}
