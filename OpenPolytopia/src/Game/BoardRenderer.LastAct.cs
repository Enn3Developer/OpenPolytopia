namespace OpenPolytopia;

using System;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>How a player leaves the board, and how a match ends.</summary>
public partial class BoardRenderer {
  /// <summary>Seconds between a piece that falls and the next, and between the first and the last one.</summary>
  private const float NEXT_FALL = 0.11f, ALL_FALLS = 1.1f;
  /// <summary>Seconds that joy needs to get to the next tile, and to the last one.</summary>
  private const float NEXT_HOP = 0.09f, ALL_HOPS = 0.9f;
  /// <summary>Seconds from the first hop until everybody has seen enough.</summary>
  private const float PARTY = 2.9f;
  /// <summary>The cloth, and the edge of the tray.</summary>
  private const float CLOTH_TOP = -0.43f, TRAY_TOP = 0.155f, TRAY_WIDTH = 0.36f;
  private static readonly Color _birch = Color.FromHtml("#D9B98A");

  private LastAct? _act;
  private LastAct Act {
    get {
      if (_act == null || !IsInstanceValid(_act)) AddChild(_act = new LastAct { Name = "LastAct" });
      return _act;
    }
  }

  /// <summary>
  /// Takes a player off the board: the pieces that have just lost their owner fall one after the other, the closest to where it
  /// happened first, roll a little and are picked up.
  /// </summary>
  public void SayGoodbye(uint player, Vector2I from) {
    EnsureInitialized();
    var leaving = _fallen.Where(piece => piece.Value.Player == player).OrderBy(piece => (piece.Key - from).LengthSquared()).ToList();
    // Nobody can follow it at that speed.
    if (leaving.Count == 0 || Pace >= BLUR) return;
    Act.Pace = Pace;
    var step = Mathf.Min(NEXT_FALL, ALL_FALLS / leaving.Count);
    for (var i = 0; i < leaving.Count; i++) {
      var (pos, look) = leaving[i];
      var (piece, chance) = (new Node3D { Position = look.Place }, new Random((pos.X * 97) + pos.Y));
      piece.AddChild(Figurine(look).Pivot);
      var isLong = ModelLibrary.IsLongUnit(look.Type) || ModelLibrary.IsNavalUnit(look.Type);
      var roll = (isLong ? 0.22f : Mathf.Lerp(0.8f, 1.7f, chance.NextSingle())) * (chance.Next(2) == 0 ? 1f : -1f);
      var (shape, way) = (new Silhouette(_models, look.Type, look.Tribe, PIECE_SIZE), WayDown(look, pos, from, isLong, chance));
      // From a mountain or from the coast its head ends up lower than its foot.
      var drop = look.Place.Y - HeightOf(look.Place + (way * shape.Height * 0.8f));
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
    ArgumentNullException.ThrowIfNull(state);
    EnsureInitialized();
    var after = _act != null && IsInstanceValid(_act) ? _act.FallsFor : 0f;
    if (winner == 0) return after;
    PutDialsAway();

    bool HasWon(uint player) => player == winner || state.AreTeammates(player, winner);
    var happy = _pieces.Where(piece => HasWon(piece.Value.Look.Player)).ToList();
    var home = HomeOf(state, winner) ?? (happy.Count > 0 ? happy[0].Key : new Vector2I((int)state.WorldSize / 2, (int)state.WorldSize / 2));
    float Far(Vector2I pos) => ((Vector2)(pos - home)).Length();
    var step = Mathf.Min(NEXT_HOP, ALL_HOPS / Mathf.Max(1f, happy.Count > 0 ? happy.Max(piece => Far(piece.Key)) : 1f));
    foreach (var (pos, piece) in happy) {
      var floats = Glides(piece);
      Act.Cheer(() => _pieces.TryGetValue(pos, out var now) && IsInstanceValid(now.Figure) ? now.Figure : null, after + (step * Far(pos)), floats ? 0.35f : 1f, floats ? 0.24f : 0.13f);
    }
    IMatch match = state;
    foreach (var id in state.Players.Where(player => HasWon(player.PlayerId)).SelectMany(player => match.CityIdsOf((int)player.PlayerId)).ToList()) {
      if (match.FindCityPosition(id) is { } city && IsShown(state, city)) Act.After(after + (step * Far(city)), () => SpawnBurst(city, UiTheme.BrassLight, 14));
    }

    var color = TechCatalog.PlayerColor(winner);
    Act.After(after + 0.1f, () => Toss(color, color, color.Lightened(0.35f), UiTheme.BrassLight, UiTheme.Cream, _birch));
    return after + PARTY;
  }

  /// <summary>Somebody throws confetti over whatever can be seen of the table.</summary>
  private void Toss(params Color[] colors) =>
    Act.Rain(root => new Confetti(root, _models, LoadMaterial(SCENERY_MATERIAL), _room?.Direction ?? Vector3.Down, ViewOfTheTable(), HeightOf, colors));

  /// <summary>A new year is not of one player more than of another.</summary>
  private void TossForEverybody() => Toss(TechCatalog.PlayerColor(1), TechCatalog.PlayerColor(2), TechCatalog.PlayerColor(3), TechCatalog.PlayerColor(4), UiTheme.BrassLight, UiTheme.Cream);

  /// <summary>The capital of a player, or whatever city of theirs is known.</summary>
  internal static Vector2I? HomeOf(IMatch state, uint player) {
    Vector2I? home = null;
    foreach (var id in state.CityIdsOf((int)player)) {
      if (state.FindCityPosition(id) is not { } place) continue;
      if (state.FindCity(id) is { Capital: true }) return place;
      home ??= place;
    }
    return home;
  }

  /// <summary>What can be seen of the table now: its middle, and how far it goes to the right and up from there.</summary>
  private (Vector3 Middle, Vector3 Right, Vector3 Up) ViewOfTheTable() {
    var view = IsometricCamera.View;
    var (right, away) = (view.X, (view.Y with { Y = 0f }).Normalized());
    var middle = new Vector3(_renderedWorldSize * 0.5f, 0f, _renderedWorldSize * 0.5f);
    if (GetViewport()?.GetCamera3D() is not { Projection: Camera3D.ProjectionType.Orthogonal } camera) return (middle, right * 9f, away * 9f);
    var (place, screen) = (camera.GlobalPosition, GetViewport().GetVisibleRect().Size);
    middle = place - (view.Z * (place.Y / view.Z.Y));
    // What is far looks shorter than it is.
    return (middle, right * camera.Size * 0.5f * screen.X / Mathf.Max(1f, screen.Y), away * camera.Size * 0.5f / view.Z.Y);
  }

  /// <summary>How high whatever a chip falls on is: the board, the tray around it, the cloth.</summary>
  private float HeightOf(Vector3 place) {
    var tile = new Vector2I(Mathf.RoundToInt(place.X), Mathf.RoundToInt(place.Z));
    if (TryGetTileSurfaceY(tile, out var top)) return top;
    var (low, high) = (-0.5f - TRAY_WIDTH, _renderedWorldSize - 0.5f + TRAY_WIDTH);
    return place.X > low && place.X < high && place.Z > low && place.Z < high ? TRAY_TOP : CLOTH_TOP;
  }
}
