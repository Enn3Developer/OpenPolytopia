namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>
/// How pieces get from one tile to the next: they hop, glide, crawl, or do whatever else the people of their edition do. The match knows long before
/// that they are there.
/// </summary>
internal sealed class Moves(BoardRenderer board) : BoardPart(board) {
  public const float HOP_TIME = 0.17f;
  public const float HOP_HEIGHT = 0.24f;

  /// <summary>Further than to any of the tiles around.</summary>
  private const float OVER_A_FRIEND = 1.5f;

  /// <summary>How many times faster somebody walks who has an enemy waiting for them.</summary>
  private const float HURRY = 3f;

  private const float TURN_TIME = 0.20f;

  /// <summary>How long a piece that sets out takes to come down to the height of its steps.</summary>
  private const float SETTING_OUT = 0.13f;

  /// <summary>Takes a piece along the way that it has already gone, tile by tile.</summary>
  /// <param name="path">The tiles of the way, both ends included.</param>
  /// <param name="body">Where all the parts of a centipede were, head first: each goes where the one in front of it was.</param>
  /// <returns>How long it takes at the usual pace, or 0 if there is nobody to be seen.</returns>
  public float March(IReadOnlyList<Vector2I> path, IReadOnlyList<Vector2I>? body = null) {
    if (path.Count < 2) return 0f;
    var time = Walk(path);
    for (var i = 1; i < body?.Count; i++) Walk([body[i], body[i - 1]]);
    return time;
  }

  private float Walk(IReadOnlyList<Vector2I> path) {
    var (from, to) = (path[0], path[^1]);
    if ((!Pieces.All.TryGetValue(to, out var piece) && !Pieces.All.TryGetValue(from, out piece)) || !IsInstanceValid(piece.Root)) {
      Tides.LetIn(to);
      return 0f;
    }

    var naval = ModelLibrary.IsNavalUnit(piece.Look.Type);
    // Whoever hasn't even got to where the way begins leaves from where they are.
    var start = Pieces.OnTheWay.TryGetValue(from, out var journey) ? journey.Now.Place : Sight.StandingPlace(State, from, naval);
    var (last, stops, ways) = (from, new List<Vector3> { start }, new List<float>());
    for (var i = 1; i < path.Count; i++) {
      // Whoever walks jumps over the friends on the way.
      if (path[i] != to && !Glides(piece) && Pieces.All.ContainsKey(path[i])) continue;
      stops.Add(path[i] == to ? Sight.StandingPlace(State, to) : Sight.StandingPlace(State, path[i], naval));
      ways.Add(YawTowards(Compass.Towards(last, path[i])));
      last = path[i];
    }
    var time = Travel(piece, stops, ways, Pieces.Fallen.TryGetValue(from, out var left) && left.Player == piece.Look.Player ? left.Yaw : ways[0]);
    SetOut(piece, from);
    Tides.LetIn(to, time);
    Frost.Hold(to, time);
    return time;
  }

  /// <summary>
  /// Land pieces hop from stop to stop, or whatever else the people of their edition do; the ones that swim or fly glide, centipedes crawl. All of them
  /// look where they go. Returns how long it takes.
  /// </summary>
  public float Travel(Piece piece, List<Vector3> stops, List<float> ways, float yaw) {
    var leaps = 0f;
    for (var i = 0; i < stops.Count - 1; i++) leaps += Mathf.Max(1f, stops[i].DistanceTo(stops[i + 1]) * 0.75f);
    var time = HOP_TIME * leaps * (Glides(piece) ? 1.35f : Crawls(piece) ? 2f : Gait.Of(piece.Look.Type, piece.Look.Edition).Over(leaps));
    Dials.ShowAtOnce(piece);
    Go(piece, new Journey(stops, ways, yaw, time));
    return time;
  }

  public static bool Glides(Piece piece) => ModelLibrary.IsNavalUnit(piece.Look.Type) || ModelLibrary.IsFlyingUnit(piece.Look.Type);
  private static bool Crawls(Piece piece) => piece.Look.Type is TroopType.Centipede or TroopType.Segment;

  /// <summary>Sends a piece on its way, or goes on with it from where it is.</summary>
  public void Go(Piece piece, Journey journey) {
    var (root, pivot, figure) = (piece.Root, piece.Pivot, piece.Figure);
    var (stops, ways, yaw, steps, end) = (journey.Stops, journey.Ways, journey.Yaw, journey.Ways.Count, journey.Stops[^1]);
    var (glides, crawls, gait) = (Glides(piece), Crawls(piece), Gait.Of(piece.Look.Type, piece.Look.Edition));
    var isSteady = !glides && !crawls && !gait.Floats;
    float WayAfter(float passed) => steps * (isSteady ? passed / journey.Time : 0.5f - (0.5f * Mathf.Cos(Mathf.Pi * passed / journey.Time)));
    var foot = gait.Foot(WayAfter(journey.Now.Time), steps);
    // The tile that it leaves may be shaking.
    root.Basis = Basis.Identity;
    foreach (var before in (Journey?[])[piece.Journey, journey]) before?.Tween?.Kill();
    piece.Journey = journey;
    if (piece.Foam is { } foam) foam.Visible = false;
    if (piece.Cover is { } cover) cover.Visible = false;

    void Pass(float passed) {
      var t = WayAfter(passed);
      var i = Math.Min((int)t, steps - 1);
      var step = t - i;
      var pose = gait.At(t, steps);
      var place = glides || (gait.Floats && !crawls)
        ? stops[i].CubicInterpolate(stops[i + 1], stops[Math.Max(0, i - 1)], stops[Math.Min(steps, i + 2)], step)
        : stops[i].Lerp(stops[i + 1], crawls ? step : pose.Along);
      if (crawls) figure.Rotation = new Vector3(0f, Mathf.Sin(step * Mathf.Tau) * 0.12f, 0f);
      else if (!glides) {
        // The longer the leap, the higher; and over a friend everybody has to jump. Whoever floats stays as high as they are.
        var far = stops[i].DistanceTo(stops[i + 1]);
        var leap = Mathf.Max(1f, far * 0.75f);
        place.Y += Mathf.Max(pose.Height * (gait.Floats ? 1f : leap), far > OVER_A_FRIEND ? 4f * step * (1f - step) * leap : 0f) * HOP_HEIGHT;
        figure.Rotation = pose.Turn;
        if (gait.Spring > 0f) figure.Scale = pose.Shape * PIECE_SIZE;
        if (gait.IsHeavy && gait.Foot(t, steps) is var now && now != foot) {
          foot = now;
          Effects.Puff(stops[i].Lerp(stops[i + 1], pose.Along), 3, 0.45f);
        }
      }
      root.Position = place;
      pivot.Rotation = new Vector3(0f, Mathf.LerpAngle(i == 0 ? yaw : ways[i - 1], ways[i], Mathf.Min(1f, step * 2.5f)), 0f);
      journey.Now = (passed, place);
    }

    Pass(journey.Now.Time);
    var tween = journey.Tween = Effects.Animate(root);
    tween.SetSpeedScale(Board.Pace * journey.Haste);
    tween.TweenMethod(Callable.From<float>(Pass), journey.Now.Time, journey.Time, journey.Time - journey.Now.Time);
    tween.TweenCallback(Callable.From(() => {
      figure.Rotation = Vector3.Zero;
      if (gait.Spring > 0f && !glides && !crawls) figure.Scale = Vector3.One * PIECE_SIZE;
      piece.Journey = null;
      // Whoever goes on from here in a moment doesn't settle down.
      if (end.IsEqualApprox(piece.Look.Place)) {
        if (piece.Foam is { } ring) ring.Visible = true;
        Unfold(piece);
      }
      Turn(piece, ways[^1]);
      if (!crawls) {
        if (piece.Look.Wades) Effects.Splash(end, 6, 0.6f);
        else if (!glides && !gait.Floats) Effects.Puff(end, gait.IsHeavy ? 8 : 5, gait.IsHeavy ? 0.75f : 0.55f);
        if (glides || !gait.Floats) Squash(figure);
      }
    }));
  }

  /// <summary>Somebody who is still on the way has something to do when they get there. Returns how much longer it takes them.</summary>
  public float Hurry(Piece piece, Journey? journey) {
    if (journey == null) return 0f;
    journey.Haste = HURRY;
    Go(piece, journey);
    return (journey.Time - journey.Now.Time) / HURRY;
  }

  /// <summary>Shoves a piece aside: it goes without turning, whichever way it was looking.</summary>
  public void Push(Vector2I from, Vector2I to) {
    // Whoever has taken its place wasn't there before, however much they look alike.
    if (Pieces.All.TryGetValue(from, out var newcomer)) Dials.ShowAtOnce(newcomer);
    if (!Pieces.All.TryGetValue(to, out var piece) || !IsInstanceValid(piece.Root)) return;
    var (root, figure, end) = (piece.Root, piece.Figure, piece.Look.Place);
    var start = Pieces.Fallen.TryGetValue(from, out var left) ? left.Place : Sight.StandingPlace(State, from);
    var lean = piece.Pivot.Basis.Inverse() * Vector3.Up.Cross(end - start).Normalized() * -0.28f;
    root.Position = start;
    var tween = Effects.Animate(root);
    tween.TweenMethod(Callable.From<float>(t => {
      root.Position = start.Lerp(end, t) + new Vector3(0f, 4f * t * (1f - t) * HOP_HEIGHT * 0.35f, 0f);
      figure.Rotation = lean * Mathf.Sin(t * Mathf.Pi);
    }), 0f, 1f, HOP_TIME * 1.6f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    tween.TweenCallback(Callable.From(() => {
      figure.Rotation = Vector3.Zero;
      Effects.Puff(end, 4, 0.5f);
    }));
  }

  /// <summary>Turns a piece from where it looked to where it looks now, the shorter way round.</summary>
  public void Turn(Piece piece, float from) => Turn(piece, from, piece.Look.Yaw);

  public void Turn(Piece piece, float from, float to) {
    var pivot = piece.Pivot;
    if (Mathf.Abs(Mathf.AngleDifference(from, to)) < 0.01f) return;
    pivot.Rotation = new Vector3(0f, from, 0f);
    Effects.Animate(pivot).TweenMethod(Callable.From<float>(t => pivot.Rotation = new Vector3(0f, Mathf.LerpAngle(from, to, t), 0f)), 0f, 1f, TURN_TIME)
      .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
  }

  public void Raise(Piece piece, float height, float time = 0.14f, Tween.TransitionType way = Tween.TransitionType.Back) {
    if (!IsInstanceValid(piece.Figure) || Mathf.IsEqualApprox(piece.Figure.Position.Y, height)) return;
    var tween = Effects.Animate(piece.Figure).SetParallel();
    tween.TweenProperty(piece.Figure, "position:y", height, time).SetTrans(way).SetEase(Tween.EaseType.Out);
    if (piece.Dial is { } dial) tween.TweenProperty(dial.Node, "position:y", height, time).SetTrans(way).SetEase(Tween.EaseType.Out);
  }

  /// <summary>Puts a new figurine as high as the one that it takes the place of.</summary>
  public static void Hold(Piece piece, float height) {
    foreach (var part in (Node3D?[])[piece.Figure, piece.Dial?.Node]) if (part != null) part.Position = part.Position with { Y = height };
  }

  /// <summary>Whoever was up in the hand comes down with the first step.</summary>
  private void SetOut(Piece piece, Vector2I from) {
    if (!Pieces.Heights.TryGetValue(from, out var height) || height < 0.01f) return;
    Hold(piece, height);
    Raise(piece, 0f, SETTING_OUT, Tween.TransitionType.Sine);
  }

  /// <summary>A piece put down with a little too much enthusiasm.</summary>
  private void Squash(Node3D figure) {
    var rest = figure.Scale;
    var tween = Effects.Animate(figure);
    tween.TweenProperty(figure, "scale", rest * new Vector3(1.07f, 0.90f, 1.07f), 0.05f);
    tween.TweenProperty(figure, "scale", rest, 0.12f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
  }

  /// <summary>New pieces come down from above.</summary>
  public void DropIn(Piece piece) {
    var figure = piece.Figure;
    if (piece.Cover is { } cover) {
      cover.Visible = false;
      var after = Effects.Animate(figure);
      after.TweenInterval(0.26f);
      after.TweenCallback(Callable.From(() => Unfold(piece)));
    }
    foreach (var part in (Node3D?[])[figure, piece.Dial?.Node]) {
      if (part == null) continue;
      var rest = part.Scale;
      part.Position = new Vector3(0f, 0.9f, 0f);
      part.Scale = rest * 0.6f;
      var tween = Effects.Animate(figure).SetParallel();
      tween.TweenProperty(part, "position", Vector3.Zero, 0.34f).SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
      tween.TweenProperty(part, "scale", rest, 0.18f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
    }
  }

  /// <summary>Shields and walls come up around a piece that has got to its place.</summary>
  private void Unfold(Piece piece) {
    if (piece.Cover is not { } cover || !IsInstanceValid(cover)) return;
    var rest = cover.Scale;
    (cover.Visible, cover.Scale) = (true, rest * 0.3f);
    Effects.Animate(cover).TweenProperty(cover, "scale", rest, 0.22f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
  }
}
