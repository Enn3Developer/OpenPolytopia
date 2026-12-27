namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Everything that moves for a moment: hops, blows, missiles, dust, pings and numbers.</summary>
public partial class BoardRenderer {
  private const float HOP_TIME = 0.17f;
  private const float HOP_HEIGHT = 0.24f;
  /// <summary>Further than to any of the tiles around.</summary>
  private const float OVER_A_FRIEND = 1.5f;
  /// <summary>How many times faster somebody walks who has an enemy waiting for them.</summary>
  private const float HURRY = 3f;

  private static readonly StringName _flash = "flash";
  internal static readonly Color DamageColor = Color.FromHtml("#FF6B5E");
  private static readonly Color _retaliationColor = Color.FromHtml("#FFB357");

  /// <summary>How many times faster than usual everything moves. When it is too fast to read, nothing is written.</summary>
  public float Pace { get; set; } = 1f;
  private const float BLUR = 8f;

  /// <summary>What goes on all over the board: nobody takes it away together with a piece.</summary>
  private readonly List<Tween> _running = [];

  private Tween Animate(Node node) {
    var tween = node.CreateTween();
    tween.SetSpeedScale(Pace);
    if (node == this) {
      _running.RemoveAll(old => !old.IsValid());
      _running.Add(tween);
    }
    return tween;
  }

  /// <summary>Takes away whatever is still in the air, with everything it was about to do: the board that is laid next is from another moment.</summary>
  public void Sweep() {
    EnsureInitialized();
    foreach (var tween in _running) tween.Kill();
    _running.Clear();
    foreach (var thing in _effectsRoot.GetChildren()) {
      if (thing is Label3D label) {
        ReleaseLabel(label);
        continue;
      }
      _effectsRoot.RemoveChild(thing);
      thing.QueueFree();
    }
  }

  // Moving ----------------------------------------------------------------------------------------------------

  /// <summary>A way that a piece is on: if it has to be replaced in the middle of it, the next one goes on from there.</summary>
  /// <param name="Stops">Where it comes down, both ends included.</param>
  /// <param name="Ways">Where it looks from each stop to the next one.</param>
  /// <param name="Yaw">Where it looked before.</param>
  /// <param name="Time">How long it takes.</param>
  private sealed record Journey(IReadOnlyList<Vector3> Stops, IReadOnlyList<float> Ways, float Yaw, float Time) {
    /// <summary>How much of the time has passed, and where that has taken it.</summary>
    public (float Time, Vector3 Place) Now { get; set; } = (0f, Stops[0]);
    /// <summary>How many times faster than usual.</summary>
    public float Haste { get; set; } = 1f;
    public Tween? Tween { get; set; }
  }

  public float AnimateTroopMove(Vector2I from, Vector2I to) => AnimateTroopMove([from, to]);

  /// <summary>Takes a piece along the way that it has already gone, tile by tile.</summary>
  /// <param name="path">The tiles of the way, both ends included.</param>
  /// <param name="body">Where all the parts of a centipede were, head first: each goes where the one in front of it was.</param>
  /// <returns>How long it takes at the usual pace, or 0 if there is nobody to be seen.</returns>
  public float AnimateTroopMove(IReadOnlyList<Vector2I> path, IReadOnlyList<Vector2I>? body = null) {
    ArgumentNullException.ThrowIfNull(path);
    EnsureInitialized();
    if (path.Count < 2) return 0f;
    var time = Walk(path);
    for (var i = 1; i < body?.Count; i++) Walk([body[i], body[i - 1]]);
    return time;
  }

  private float Walk(IReadOnlyList<Vector2I> path) {
    var (from, to) = (path[0], path[^1]);
    if ((!_pieces.TryGetValue(to, out var piece) && !_pieces.TryGetValue(from, out piece)) || !IsInstanceValid(piece.Root)) {
      LetWaterIn(to);
      return 0f;
    }

    var naval = ModelLibrary.IsNavalUnit(piece.Look.Type);
    // Whoever hasn't even got to where the way begins leaves from where they are.
    var start = _onTheWay.TryGetValue(from, out var journey) ? journey.Now.Place : StandingPlace(_lastState, from, naval);
    var (last, stops, ways) = (from, new List<Vector3> { start }, new List<float>());
    for (var i = 1; i < path.Count; i++) {
      // Whoever walks jumps over the friends on the way.
      if (path[i] != to && !Glides(piece) && _pieces.ContainsKey(path[i])) continue;
      stops.Add(path[i] == to ? StandingPlace(_lastState, to) : StandingPlace(_lastState, path[i], naval));
      ways.Add(YawTowards(Compass.Towards(last, path[i])));
      last = path[i];
    }
    var time = Travel(piece, stops, ways, _fallen.TryGetValue(from, out var left) && left.Player == piece.Look.Player ? left.Yaw : ways[0]);
    SetOut(piece, from);
    LetWaterIn(to, time);
    HoldFrost(to, time);
    return time;
  }

  private static int Distance(Vector2I a, Vector2I b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

  private static bool Glides(Piece piece) => ModelLibrary.IsNavalUnit(piece.Look.Type) || ModelLibrary.IsFlyingUnit(piece.Look.Type);

  /// <summary>
  /// Land pieces hop from stop to stop, or whatever else the people of their edition do; the ones that swim or fly glide, centipedes crawl. All of them
  /// look where they go. Returns how long it takes.
  /// </summary>
  private float Travel(Piece piece, List<Vector3> stops, List<float> ways, float yaw) {
    var leaps = 0f;
    for (var i = 0; i < stops.Count - 1; i++) leaps += Mathf.Max(1f, stops[i].DistanceTo(stops[i + 1]) * 0.75f);
    var time = HOP_TIME * leaps * (Glides(piece) ? 1.35f : Crawls(piece) ? 2f : Gait.Of(piece.Look.Type, piece.Look.Edition).Over(leaps));
    ShowAtOnce(piece);
    Go(piece, new Journey(stops, ways, yaw, time));
    return time;
  }

  private static bool Crawls(Piece piece) => piece.Look.Type is TroopType.Centipede or TroopType.Segment;

  /// <summary>Sends a piece on its way, or goes on with it from where it is.</summary>
  private void Go(Piece piece, Journey journey) {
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
          Puff(stops[i].Lerp(stops[i + 1], pose.Along), 3, 0.45f);
        }
      }
      root.Position = place;
      pivot.Rotation = new Vector3(0f, Mathf.LerpAngle(i == 0 ? yaw : ways[i - 1], ways[i], Mathf.Min(1f, step * 2.5f)), 0f);
      journey.Now = (passed, place);
    }

    Pass(journey.Now.Time);
    var tween = journey.Tween = Animate(root);
    tween.SetSpeedScale(Pace * journey.Haste);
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
        if (piece.Look.Wades) Splash(end, 6, 0.6f);
        else if (!glides && !gait.Floats) Puff(end, gait.IsHeavy ? 8 : 5, gait.IsHeavy ? 0.75f : 0.55f);
        if (glides || !gait.Floats) Squash(figure);
      }
    }));
  }

  /// <summary>Somebody who is still on the way has something to do when they get there. Returns how much longer it takes them.</summary>
  private float Hurry(Piece piece, Journey? journey) {
    if (journey == null) return 0f;
    journey.Haste = HURRY;
    Go(piece, journey);
    return (journey.Time - journey.Now.Time) / HURRY;
  }

  /// <summary>Shoves a piece aside: it goes without turning, whichever way it was looking.</summary>
  public void AnimatePush(Vector2I from, Vector2I to) {
    EnsureInitialized();
    // Whoever has taken its place wasn't there before, however much they look alike.
    if (_pieces.TryGetValue(from, out var newcomer)) ShowAtOnce(newcomer);
    if (!_pieces.TryGetValue(to, out var piece) || !IsInstanceValid(piece.Root)) return;
    var (root, figure, end) = (piece.Root, piece.Figure, piece.Look.Place);
    var start = _fallen.TryGetValue(from, out var left) ? left.Place : StandingPlace(_lastState, from);
    var lean = piece.Pivot.Basis.Inverse() * Vector3.Up.Cross(end - start).Normalized() * -0.28f;
    root.Position = start;
    var tween = Animate(root);
    tween.TweenMethod(Callable.From<float>(t => {
      root.Position = start.Lerp(end, t) + new Vector3(0f, 4f * t * (1f - t) * HOP_HEIGHT * 0.35f, 0f);
      figure.Rotation = lean * Mathf.Sin(t * Mathf.Pi);
    }), 0f, 1f, HOP_TIME * 1.6f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    tween.TweenCallback(Callable.From(() => {
      figure.Rotation = Vector3.Zero;
      Puff(end, 4, 0.5f);
    }));
  }

  /// <summary>A piece put down with a little too much enthusiasm.</summary>
  private void Squash(Node3D figure) {
    var rest = figure.Scale;
    var tween = Animate(figure);
    tween.TweenProperty(figure, "scale", rest * new Vector3(1.07f, 0.90f, 1.07f), 0.05f);
    tween.TweenProperty(figure, "scale", rest, 0.12f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
  }

  /// <summary>New pieces come down from above.</summary>
  private void DropIn(Piece piece) {
    var figure = piece.Figure;
    if (piece.Cover is { } cover) {
      cover.Visible = false;
      var after = Animate(figure);
      after.TweenInterval(0.26f);
      after.TweenCallback(Callable.From(() => Unfold(piece)));
    }
    foreach (var part in (Node3D?[])[figure, piece.Dial?.Node]) {
      if (part == null) continue;
      var rest = part.Scale;
      part.Position = new Vector3(0f, 0.9f, 0f);
      part.Scale = rest * 0.6f;
      var tween = Animate(figure).SetParallel();
      tween.TweenProperty(part, "position", Vector3.Zero, 0.34f).SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
      tween.TweenProperty(part, "scale", rest, 0.18f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
    }
  }

  /// <summary>Shields and walls come up around a piece that has got to its place.</summary>
  private void Unfold(Piece piece) {
    if (piece.Cover is not { } cover || !IsInstanceValid(cover)) return;
    var rest = cover.Scale;
    (cover.Visible, cover.Scale) = (true, rest * 0.3f);
    Animate(cover).TweenProperty(cover, "scale", rest, 0.22f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
  }

  // Fighting -------------------------------------------------------------------------------------------------------

  /// <param name="from">Who strikes.</param>
  /// <param name="target">Who is struck.</param>
  /// <param name="damageToDefender">What it costs one of them.</param>
  /// <param name="damageToAttacker">And the other one.</param>
  /// <param name="defenderKilled">Whether that was the end.</param>
  /// <param name="roll">What it says on the die, 0 where nobody rolls one.</param>
  public void AnimateCombat(Vector2I from, Vector2I target, uint damageToDefender, uint damageToAttacker, bool defenderKilled, int roll = 0) {
    EnsureInitialized();

    // The refresh already happened: whoever lost is gone, and the winner may stand on the tile it conquered, as something else if it has
    // left its ship for that.
    var advanced = defenderKilled && _fallen.ContainsKey(target) &&
      _fallen.TryGetValue(from, out var left) && _pieces.TryGetValue(target, out var winner) && left.Player == winner.Look.Player;
    var attacker = _pieces.GetValueOrDefault(advanced ? target : from);
    var attackerDied = attacker == null && _fallen.ContainsKey(from);
    // Both sides look each other in the eye.
    var (strike, answer) = (YawTowards(Compass.Towards(from, target)), YawTowards(Compass.Towards(target, from)));
    var striker = attacker?.Root ?? (attackerDied ? Ghost(from, strike) : null);
    var victim = defenderKilled && _fallen.ContainsKey(target) ? Ghost(target, answer) : null;
    // Whoever has been sent into a fight before getting anywhere gets there first.
    var late = attacker == null ? 0f : Hurry(attacker, advanced ? _onTheWay.GetValueOrDefault(from) : attacker.Journey);
    if (advanced && late == 0f) Turn(attacker!, _fallen[from].Yaw);

    var type = attacker?.Look.Type ?? (_fallen.TryGetValue(from, out var dead) ? dead.Type : TroopType.Warrior);
    var victimColor = ColorOf(
      _fallen.TryGetValue(target, out var lost) ? lost.Player : _pieces.TryGetValue(target, out var standing) ? standing.Look.Player : 0u);
    var start = advanced ? _fallen[from].Place : attacker?.Look.Place ?? StandingPlace(_lastState, from);
    var goal = victim?.Position ?? StandingPlace(_lastState, target);
    if (advanced && late == 0f && striker != null) striker.Position = start;

    var tween = Animate(this);
    // First the die, then the blow.
    if (roll > 0 && Pace < BLUR) {
      // Next to the two of them, on the side of whoever is looking.
      var aside = (goal - start).Cross(Vector3.Up).Normalized();
      if (aside.X + aside.Z < 0f) aside = -aside;
      RollDie(start.Lerp(goal, 0.5f) + (aside * 0.85f), roll);
      late += DIE_TIME;
    }
    if (late > 0f) tween.TweenInterval(late);
    if (Distance(from, target) > 1) {
      var missile = _models[MissileModel(type)].Place(ColorOf(attacker?.Look.Player ?? 0u), castShadow: true);
      Shoot(tween, missile, type, start + new Vector3(0f, 0.42f, 0f), goal + new Vector3(0f, 0.32f, 0f), Distance(from, target));
    }
    else if (striker != null) {
      var reach = start.Lerp(goal, 0.42f) + new Vector3(0f, 0.12f, 0f);
      tween.TweenProperty(striker, "position", reach, 0.10f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
    }

    tween.TweenCallback(Callable.From(() => {
      if (!advanced) LetWaterIn(target);
      if (victim != null) Topple(victim, goal - start);
      else Hurt(target);
      // Whoever aims at the ground only gets it wet.
      if (victim == null && !_pieces.ContainsKey(target)) Splash(goal + new Vector3(0f, 0.08f, 0f), 12, 1.1f);
      else Chips(goal + new Vector3(0f, 0.30f, 0f), victimColor, defenderKilled ? 12 : 5, 0.8f);
      if (roll == House.MISS) SpawnFloatingText(target, "Whiff!", Colors.White);
      if (damageToDefender > 0) SpawnFloatingText(target, defenderKilled ? $"-{damageToDefender}!" : $"-{damageToDefender}", DamageColor);
      if (damageToAttacker > 0) SpawnFloatingText(from, $"-{damageToAttacker}", _retaliationColor);
    }));

    if (striker == null) return;
    if (attackerDied) {
      tween.TweenInterval(0.08f);
      tween.TweenCallback(Callable.From(() => Topple(striker, start - goal)));
    }
    else if (advanced) {
      tween.TweenInterval(0.10f);
      tween.TweenCallback(Callable.From(() => {
        LetWaterIn(target, IsInstanceValid(attacker!.Root) ? Travel(attacker, [striker.Position, attacker.Look.Place], [strike], strike) : 0f);
      }));
    }
    else {
      tween.TweenProperty(striker, "position", start, 0.16f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
      if (damageToAttacker > 0) tween.TweenCallback(Callable.From(() => Hurt(from)));
    }
  }

  /// <summary>From the hand until the blow: how long the die falls, and how long one has to read it.</summary>
  private const float DIE_FALL = 0.42f, DIE_TIME = 0.68f;
  /// <summary>How much later everybody goes off than whoever has set them off.</summary>
  private const float NEXT_BANG = 0.13f;

  /// <summary>A piece has gone off.</summary>
  public event Action? OnBang;

  /// <summary>Throws a die between two pieces, and leaves it there until somebody has read it.</summary>
  private void RollDie(Vector3 place, int pips) {
    var up = pips switch { 1 => new Basis(Vector3.Right, -Mathf.Pi * 0.5f), 2 => new Basis(Vector3.Right, Mathf.Pi), 3 => new Basis(Vector3.Back, Mathf.Pi * 0.5f), 4 => new Basis(Vector3.Back, -Mathf.Pi * 0.5f), 6 => new Basis(Vector3.Right, Mathf.Pi * 0.5f), _ => Basis.Identity };
    var die = _models["table/die"].Place(Colors.White, castShadow: true);
    var (turned, rest) = (new Basis(Vector3.Up, 0.5f) * up, place + new Vector3(0f, DieThrow.HALF * 1.05f, 0f));
    _effectsRoot.AddChild(die);
    void Fly(float t) {
      // It falls, bounces once, and turns until it lies still.
      var height = t < 0.62f ? 1.5f * (1f - Mathf.Pow(t / 0.62f, 2f)) : 0.32f * Mathf.Sin((t - 0.62f) / 0.38f * Mathf.Pi);
      var left = Mathf.Pow(1f - t, 1.6f);
      die.Transform = new Transform3D(new Basis(new Vector3(0.8f, 0.2f, -0.6f).Normalized(), left * 13f) * turned * Basis.FromScale(Vector3.One * 1.05f), rest + new Vector3(0.55f * left, height, -0.55f * left));
    }
    Fly(0f);
    var tween = Animate(die);
    tween.TweenMethod(Callable.From<float>(Fly), 0f, 1f, DIE_FALL);
    tween.TweenCallback(Callable.From(() => OnKnock?.Invoke(0.55f)));
    tween.TweenInterval(DIE_TIME - DIE_FALL + 0.45f);
    tween.TweenProperty(die, "scale", Vector3.One * 0.01f, 0.16f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
    tween.TweenCallback(Callable.From(die.QueueFree));
  }

  /// <summary>Pieces go off, one after the other. The first one has already fallen in front of everybody.</summary>
  /// <param name="tiles">Where, in that order.</param>
  /// <param name="roll">Whether there was a die to wait for.</param>
  public void GoOff(IReadOnlyList<Vector2I> tiles, int roll = 0) {
    ArgumentNullException.ThrowIfNull(tiles);
    EnsureInitialized();
    if (Pace >= BLUR) return;
    for (var i = 0; i < tiles.Count; i++) {
      var tile = tiles[i];
      var isKnown = _fallen.TryGetValue(tile, out var look);
      var color = isKnown ? ColorOf(look.Player) : Colors.White;
      var ghost = i > 0 && isKnown ? Ghost(tile, look.Yaw) : null;
      var place = StandingPlace(_lastState, tile) + new Vector3(0f, 0.35f, 0f);
      var tween = Animate(this);
      tween.TweenInterval((roll > 0 ? DIE_TIME : 0f) + 0.16f + (i * NEXT_BANG));
      tween.TweenCallback(Callable.From(() => {
        if (ghost != null && IsInstanceValid(ghost)) ghost.QueueFree();
        Chips(place, color, 14, 1.5f);
        Throw("fx/star", place, 9, 1.7f, [Colors.White]);
        OnBang?.Invoke();
      }));
    }
  }

  /// <summary>Knocks over a piece that something other than an attack took off the board.</summary>
  public void AnimateLoss(Vector2I tile) {
    EnsureInitialized();
    if (!_fallen.TryGetValue(tile, out var look)) return;
    Chips(look.Place + new Vector3(0f, 0.30f, 0f), ColorOf(look.Player), 10, 0.8f);
    Topple(Ghost(tile, look.Yaw), Vector3.Right);
  }

  /// <summary>Copy of a piece that is no longer on the board, looking a certain way.</summary>
  private Node3D Ghost(Vector2I pos, float yaw) {
    var look = _fallen[pos] with { Yaw = yaw };
    var ghost = new Node3D { Position = look.Place };
    ghost.AddChild(Figurine(look).Pivot);
    _effectsRoot.AddChild(ghost);
    return ghost;
  }

  private void Topple(Node3D piece, Vector3 push) {
    if (!IsInstanceValid(piece)) return;
    var away = new Vector3(push.X, 0f, push.Z).Normalized();
    if (away == Vector3.Zero) away = Vector3.Right;
    var axis = Vector3.Up.Cross(away).Normalized();
    var start = piece.Position;
    var tween = Animate(piece);
    tween.TweenMethod(Callable.From<float>(t => {
      piece.Basis = new Basis(axis, Mathf.Min(t * 1.9f, 1.52f));
      piece.Position = start + (away * 0.16f * t) + new Vector3(0f, Mathf.Sin(Mathf.Min(t * 2f, 1f) * Mathf.Pi) * 0.10f, 0f);
    }), 0f, 1f, 0.30f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    tween.TweenInterval(0.12f);
    tween.TweenProperty(piece, "scale", Vector3.One * 0.01f, 0.18f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
    tween.TweenCallback(Callable.From(piece.QueueFree));
  }

  private void Hurt(Vector2I tile) {
    if (!_pieces.TryGetValue(tile, out var piece) || !IsInstanceValid(piece.Figure)) return;
    if (piece.Dial is { Waits: true }) Settle(piece, now: true);
    var figure = piece.Figure;
    var meshes = new List<GeometryInstance3D>();
    CollectMeshes(figure, meshes);
    var rest = figure.Rotation;
    var tween = Animate(figure);
    tween.TweenMethod(Callable.From<float>(t => {
      figure.Rotation = rest + new Vector3(Mathf.Sin(t * 19f) * 0.16f * (1f - t), 0f, Mathf.Cos(t * 16f) * 0.12f * (1f - t));
      foreach (var mesh in meshes) mesh.SetInstanceShaderParameter(_flash, new Color(1f, 1f, 1f, Mathf.Max(0f, 0.75f - (t * 2.4f))));
    }), 0f, 1f, 0.30f);
    tween.TweenCallback(Callable.From(() => figure.Rotation = rest));
  }

  private static void CollectMeshes(Node node, List<GeometryInstance3D> meshes) {
    if (node is GeometryInstance3D mesh) meshes.Add(mesh);
    foreach (var child in node.GetChildren()) CollectMeshes(child, meshes);
  }

  private static string MissileModel(TroopType type) => type switch {
    TroopType.Archer or TroopType.MermaidArcher => "fx/arrow",
    TroopType.IceArcher => "fx/ice_arrow",
    TroopType.Tridention => "fx/trident",
    TroopType.IceFortress => "fx/ice_ball",
    TroopType.Catapult => "fx/boulder",
    TroopType.Bomber or TroopType.Juggernaut => "fx/cannonball",
    TroopType.MindBender or TroopType.Mooni => "fx/spell",
    TroopType.Shaman or TroopType.Raychi or TroopType.Phychi or TroopType.Exida => "fx/venom",
    TroopType.FireDragon => "fx/fireball",
    TroopType.Puffer => "fx/water_ball",
    _ => "fx/bolt",
  };

  private void Shoot(Tween tween, Node3D missile, TroopType type, Vector3 start, Vector3 goal, int distance) {
    var arc = 0.40f + (distance * 0.16f);
    var tumbles = type is TroopType.Catapult or TroopType.IceFortress or TroopType.Puffer or TroopType.FireDragon;
    (missile.Position, missile.Visible) = (start, false);
    _effectsRoot.AddChild(missile);
    tween.TweenCallback(Callable.From(missile.Show));
    tween.TweenMethod(Callable.From<float>(t => {
      missile.Position = start.Lerp(goal, t) + new Vector3(0f, 4f * t * (1f - t) * arc, 0f);
      if (tumbles) missile.Rotation = new Vector3(t * 9f, t * 4f, 0f);
      else Aim(missile, goal - start + new Vector3(0f, 4f * (1f - (2f * t)) * arc, 0f));
    }), 0f, 1f, 0.14f + (distance * 0.05f));
    tween.TweenCallback(Callable.From(missile.QueueFree));
  }

  private static void Aim(Node3D node, Vector3 direction) {
    if (direction.LengthSquared() < 0.000001f) return;
    var up = Mathf.Abs(direction.Normalized().Y) > 0.98f ? Vector3.Forward : Vector3.Up;
    node.Basis = Basis.LookingAt(direction, up, useModelFront: true);
  }

  // Small stuff flying around -----------------------------------------------------------------------------------------

  /// <summary>Golden bursts throw stars, the others chips of painted wood.</summary>
  public void SpawnBurst(Vector2I tile, Color color, int count = 8) {
    EnsureInitialized();
    var golden = color is { R: > 0.9f, G: > 0.7f, B: < 0.55f };
    var place = StandingPlace(_lastState, tile) + new Vector3(0f, golden ? 0.55f : 0.28f, 0f);
    if (golden) Throw("fx/star", place, Math.Clamp(count, 1, 24), 1.15f, [Colors.White]);
    else Chips(place, color, Math.Clamp(count, 1, 24), 1f);
  }

  private void Chips(Vector3 place, Color color, int count, float force) =>
    Throw("fx/chip", place, count, force, [color, color.Lightened(0.35f), Color.FromHtml("#D9B98A")]);

  private void Splash(Vector3 place, int count, float force) => Throw("fx/drop", place, count, force, [Colors.White], 1.1f, gravity: 3.0f, lift: 1.6f);

  /// <summary>How long a unit is in the air before it comes down on the ice, and how much later each sheet breaks than the one before it.</summary>
  private const float STOMP = 0.30f, NEXT_SHEET = 0.065f;

  /// <summary>Some ice, and what stands on it.</summary>
  public readonly record struct Sheet(Vector2I Tile, string? Building, Color Color, Vector3 Spot, float Size);

  /// <summary>Remembers what there is on some ice that is about to break: as soon as the news are told it's gone, but it can't be seen yet that it is.</summary>
  /// <param name="state">The match, before the news.</param>
  /// <param name="tile">Where the ice is.</param>
  public Sheet SheetAt(ClientGameState state, Vector2I tile) {
    ArgumentNullException.ThrowIfNull(state);
    var level = LevelAt(state, tile);
    var building = Construction.TypeAt(state, tile) switch {
      BuildingType.IceTemple => $"{ModelLibrary.BuildingFile(BuildingType.IceTemple)}_{Math.Clamp(level, 1, ModelLibrary.TEMPLE_LEVELS)}",
      BuildingType.IceBank => ModelLibrary.BuildingFile(BuildingType.IceBank, level),
      BuildingType.Outpost => ModelLibrary.BuildingFile(BuildingType.Outpost),
      _ => null,
    };
    var site = SiteAt(state, tile);
    return new Sheet(tile, building, state.ColorOf((uint)state.Grid[tile].Owner), BuildingSpot(site), BuildingSize(site));
  }

  /// <summary>
  /// The ice around a unit gives way: the unit jumps, and from where it comes down the cracks run around it on both sides, beginning in front of
  /// its eyes.
  /// </summary>
  /// <param name="ice">What was there, see <see cref="SheetAt"/>.</param>
  /// <param name="unit">Who breaks it. Without anybody it gives way by itself.</param>
  public void BreakIce(IEnumerable<Sheet> ice, Vector2I? unit = null) {
    ArgumentNullException.ThrowIfNull(ice);
    EnsureInitialized();
    if (Pace >= BLUR || _lastState is not { } state) return;
    var (piece, center) = (unit is { } who && _pieces.TryGetValue(who, out var found) ? found : null, unit ?? default);
    // How far around the unit it is, in tiles: 0 in front of it, 4 behind its back.
    float Around(Vector2I tile) => piece == null || tile == center ? 0f : Mathf.Abs(Mathf.Wrap(YawTowards(tile - center) - piece.Look.Yaw, -Mathf.Pi, Mathf.Pi)) / (Mathf.Pi * 0.25f);
    var sheets = ice.Where(sheet => IsShown(state, sheet.Tile)).Select(sheet => (Sheet: sheet, Turn: Around(sheet.Tile))).OrderBy(sheet => sheet.Turn).ToList();
    if (sheets.Count == 0) return;
    if (piece != null) Stomp(piece);
    var start = piece == null ? 0f : STOMP;
    for (var i = 0; i < sheets.Count; i++) BreakSheet(state, sheets[i].Sheet, start + (sheets[i].Turn * NEXT_SHEET), isAlone: sheets.Count < 4, isHeard: i == 0 || i == sheets.Count - 1);
    var landing = Animate(this);
    landing.TweenInterval(start + 0.001f);
    landing.TweenCallback(Callable.From(() => OnCrack?.Invoke()));
  }

  /// <summary>A piece bends its knees, jumps, and comes down as hard as it can.</summary>
  private void Stomp(Piece piece) {
    const float crouch = 0.08f, length = 0.62f, height = 0.30f;
    var pivot = piece.Pivot;
    if (!IsInstanceValid(pivot)) return;
    Animate(pivot).TweenMethod(Callable.From<float>(t => {
      var (up, tall) = (0f, 1f);
      if (t < crouch) tall = 1f - (0.18f * Mathf.Sin(t / crouch * Mathf.Pi * 0.5f));
      else if (t < STOMP) {
        var part = (t - crouch) / (STOMP - crouch);
        (up, tall) = (4f * height * part * (1f - part), 1f + (0.12f * Mathf.Sin(part * Mathf.Pi)));
      }
      else if (t < length) tall = 1f - (0.24f * Mathf.Cos((t - STOMP) * 22f) * Mathf.Exp((STOMP - t) * 12f));
      (pivot.Position, pivot.Scale) = (new Vector3(0f, up, 0f), new Vector3(1f / Mathf.Sqrt(tall), tall, 1f / Mathf.Sqrt(tall)));
    }), 0f, length, length);
  }

  /// <summary>One sheet of ice cracks into floes that drift apart, tip over one after the other, and are gone.</summary>
  /// <param name="state">The match.</param>
  /// <param name="sheet">Where it was, and what was on it.</param>
  /// <param name="wait">How long it still holds.</param>
  /// <param name="isAlone">Whether there are no more than a few of them: then there is room for more splinters.</param>
  /// <param name="isHeard">Whether it can be heard when it goes under: not all of them can.</param>
  private void BreakSheet(ClientGameState state, Sheet sheet, float wait, bool isAlone, bool isHeard) {
    // Exactly where the sheet was, and turned the same way.
    var site = SiteAt(state, sheet.Tile);
    var (place, hash) = (site.Top, HashTile(sheet.Tile.X, sheet.Tile.Y));
    if (sheet.Building is { } building) GoDown(_models[building].Place(sheet.Color), place + sheet.Spot, sheet.Size, Chance(hash, 80) * Mathf.Tau, wait);
    var root = new Node3D { Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(site.Hash % 4 * 90f)), place) };
    _effectsRoot.AddChild(root);
    // Until it's its turn it's as whole as ever.
    var whole = _models[ICE].Place(Colors.White);
    root.AddChild(whole);
    var floes = new (Node3D Node, Vector3 Heart, Vector3 Axis, float Late, float Tip)[FLOES];
    for (var i = 0; i < FLOES; i++) {
      var model = _models[$"{ICE}_floe_{i + 1}"];
      var node = model.Place(Colors.White);
      node.Visible = false;
      root.AddChild(node);
      var heart = model.Sockets.TryGetValue("heart", out var socket) ? socket.Origin : Vector3.Zero;
      // Whatever is on the outside goes down first.
      var way = (heart with { Y = 0f }).IsZeroApprox() ? Vector3.Right : (heart with { Y = 0f }).Normalized();
      floes[i] = (node, heart, Vector3.Up.Cross(way), 0.10f + (0.22f * Chance(hash, 60 + i)), 0.55f + (0.45f * Chance(hash, 70 + i)));
    }
    var tween = Animate(root);
    if (wait > 0f) tween.TweenInterval(wait);
    tween.TweenCallback(Callable.From(() => {
      whole.Visible = false;
      foreach (var floe in floes) floe.Node.Visible = true;
      Throw("fx/flake", place + new Vector3(0f, 0.08f, 0f), isAlone ? 9 : 5, 0.85f, [Colors.White], 1.0f, gravity: 2.0f, lift: 1.5f);
    }));
    tween.TweenMethod(Callable.From<float>(t => {
      foreach (var (node, heart, axis, late, tip) in floes) {
        // A jolt, and then each of them for itself.
        var jolt = 0.035f * Mathf.Sin(Mathf.Min(t / 0.14f, 1f) * Mathf.Pi);
        var since = Mathf.Max(0f, t - late);
        var (drift, bob) = (0.13f * (1f - Mathf.Exp(-3.2f * since)), 0.016f * Mathf.Sin(since * 13f) * Mathf.Exp(-3f * since));
        var sink = 0.62f * since * since;
        var turn = new Basis(axis, tip * Mathf.SmoothStep(0.05f, 0.75f, since));
        node.Transform = new Transform3D(turn, heart - (turn * heart) + ((heart with { Y = 0f }).Normalized() * drift) + new Vector3(0f, jolt + bob - sink, 0f));
      }
    }), 0f, 1.05f, 1.05f);
    tween.TweenCallback(Callable.From(root.QueueFree));
    var splash = Animate(root);
    splash.TweenInterval(wait + 0.30f);
    splash.TweenCallback(Callable.From(() => {
      Splash(place + new Vector3(0f, 0.04f, 0f), isAlone ? 12 : 7, 0.95f);
      if (isHeard) OnPlunge?.Invoke();
    }));
  }
  private const int FLOES = 5;

  /// <summary>What stood on the ice leans over, and goes under with it.</summary>
  private void GoDown(Node3D building, Vector3 place, float size, float way, float wait) {
    building.Transform = new Transform3D(Basis.FromScale(Vector3.One * size), place);
    _effectsRoot.AddChild(building);
    var axis = new Vector3(Mathf.Cos(way), 0f, Mathf.Sin(way));
    var tween = Animate(building);
    if (wait > 0f) tween.TweenInterval(wait);
    tween.TweenMethod(Callable.From<float>(t => {
      var (shiver, since) = (0.035f * Mathf.Sin(t * 44f) * Mathf.Exp(-9f * t), Mathf.Max(0f, t - 0.14f));
      building.Transform = new Transform3D(new Basis(axis, shiver + (0.75f * Mathf.SmoothStep(0f, 1.1f, since))).Scaled(Vector3.One * size), place + new Vector3(0f, -0.95f * since * since, 0f));
    }), 0f, 1.15f, 1.15f);
    tween.TweenCallback(Callable.From(building.QueueFree));
  }

  /// <summary>Somebody comes down on the ice, and it cracks.</summary>
  public event Action? OnCrack;

  /// <summary>Something heavy has gone into the water.</summary>
  public event Action? OnPlunge;

  /// <summary>Something new comes out of the ground: a forest, or a field.</summary>
  public void Sprout(Vector2I tile) {
    if (_lastState is { } state && state.IsInside(tile)) StartWork(state, tile, new Work(_clock, Job.Plant));
  }

  /// <summary>Something has been cut down, torn down, or taken away.</summary>
  public void TearDown(Vector2I tile) {
    EnsureInitialized();
    var place = StandingPlace(_lastState, tile) with { X = tile.X, Z = tile.Y } + new Vector3(0f, 0.08f, 0f);
    Throw("fx/shaving", place, 12, 0.95f, [Colors.White], 1.25f, gravity: 2.4f, lift: 1.7f);
    Throw("fx/dust", place, 10, 0.85f, [Colors.White], 0.70f, gravity: 0.35f, lift: 0.30f);
  }

  /// <summary>Drops all over a tile, when water comes or goes.</summary>
  public void SpawnSplash(Vector2I tile, int count = 12) {
    EnsureInitialized();
    Splash(StandingPlace(_lastState, tile) + new Vector3(0f, 0.06f, 0f), count, 1.1f);
  }

  private void Puff(Vector3 place, int count, float force) => Throw("fx/puff", place, count, force, [Colors.White], 0.42f, gravity: 0.2f, lift: 0.25f);

  private void Throw(string model, Vector3 place, int count, float force, Color[] colors, float size = 1f, float gravity = 2.7f, float lift = 1.45f) {
    if (Pace >= BLUR) return;
    var root = new Node3D { Position = place };
    _effectsRoot.AddChild(root);
    var bits = new (Node3D Node, Vector3 Speed, Vector3 Spin)[count];
    for (var i = 0; i < count; i++) {
      var hash = HashTile(i * 13, (int)(place.X * 31f) + (int)(place.Z * 17f) + i);
      var angle = (Mathf.Tau * i / count) + (Chance(hash, 1) * 0.5f);
      var push = force * (0.55f + (0.6f * Chance(hash, 2)));
      var node = _models[model].Place(colors[i % colors.Length], castShadow: false);
      root.AddChild(node);
      bits[i] = (node, new Vector3(Mathf.Cos(angle) * push, lift * force * (0.8f + (0.5f * Chance(hash, 3))), Mathf.Sin(angle) * push), new Vector3(9f * (Chance(hash, 4) - 0.5f), 9f * (Chance(hash, 5) - 0.5f), 0f));
    }

    var tween = Animate(root);
    tween.TweenMethod(Callable.From<float>(t => {
      var scale = Vector3.One * Mathf.Max(0.001f, size * (1f - (t * t)));
      foreach (var (node, speed, spin) in bits) {
        node.Position = (speed * t) + new Vector3(0f, -gravity * t * t, 0f);
        node.Rotation = spin * t;
        node.Scale = scale;
      }
    }), 0f, 1f, 0.52f);
    tween.TweenCallback(Callable.From(root.QueueFree));
  }

  public void SpawnFloatingText(Vector2I tile, string text, Color color) {
    EnsureInitialized();
    if (Pace >= BLUR) return;
    var height = _lastState != null ? PieceTop(_lastState, tile) + 0.52f : 1.0f;
    var start = StandingPlace(_lastState, tile) + new Vector3(0f, height, 0f);
    var label = AcquireLabel(text, color.Lerp(UiTheme.Cream, 0.42f), 0.0085f);
    label.Position = start;
    label.Scale = Vector3.One * 0.4f;
    _effectsRoot.AddChild(label);

    var tween = Animate(this).SetParallel();
    tween.TweenProperty(label, "scale", Vector3.One, 0.16f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    tween.TweenProperty(label, "position", start + new Vector3(0f, 0.72f, 0f), 1.05f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
    tween.TweenProperty(label, "modulate:a", 0f, 0.35f).SetDelay(0.70f);
    tween.TweenProperty(label, "outline_modulate:a", 0f, 0.35f).SetDelay(0.70f);
    tween.Chain().TweenCallback(Callable.From(() => ReleaseLabel(label)));
  }

  /// <summary>A pin stuck in the map by a team mate; ping kind 1 is a warning.</summary>
  public void SpawnMapPing(Vector2I tile, Color color, uint pingKind) {
    EnsureInitialized();
    TryGetTileSurfaceY(tile, out var topY);
    var root = new Node3D { Position = TileOrigin(tile) + new Vector3(0f, topY, 0f) };
    _effectsRoot.AddChild(root);

    var pin = _models[pingKind == 1 ? "markers/pin_alert" : "markers/pin"].Place(color, material: MarkerMaterial("still"));
    pin.Scale = Vector3.One * 1.35f;
    root.AddChild(pin);
    var waves = new Node3D[2];
    for (var i = 0; i < waves.Length; i++) {
      waves[i] = _models["markers/ring"].Place(color, material: MarkerMaterial("still"), castShadow: false);
      root.AddChild(waves[i]);
    }

    var tween = Animate(root);
    tween.TweenMethod(Callable.From<float>(seconds => {
      var fall = Mathf.Clamp(seconds / 0.22f, 0f, 1f);
      var leave = Mathf.Clamp((2.6f - seconds) / 0.25f, 0.001f, 1f);
      var bounce = seconds < 0.22f ? 0f : Mathf.Abs(Mathf.Sin((seconds - 0.22f) * 6f)) * 0.20f * Mathf.Exp(-(seconds - 0.22f) * 1.1f);
      pin.Position = new Vector3(0f, (1.8f * (1f - (fall * fall))) + bounce, 0f);
      pin.Scale = Vector3.One * 1.35f * leave;
      for (var i = 0; i < waves.Length; i++) {
        var wave = Mathf.PosMod(((seconds - 0.22f) * 0.85f) + (i * 0.5f), 1f);
        var size = seconds < 0.22f ? 0.001f : Mathf.Lerp(0.25f, 2.0f, wave) * leave;
        waves[i].Scale = new Vector3(size, Mathf.Max(0.001f, 1f - wave), size);
      }
    }), 0f, 2.6f, 2.6f);
    tween.TweenCallback(Callable.From(root.QueueFree));
  }
}
