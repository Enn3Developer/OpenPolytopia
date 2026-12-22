namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;
using OpenPolytopia.Common;

/// <summary>Everything that moves for a moment: hops, blows, missiles, dust, pings and numbers.</summary>
public partial class BoardRenderer {
  private const float HOP_TIME = 0.17f;
  private const float HOP_HEIGHT = 0.24f;

  private static readonly StringName _flash = "flash";
  internal static readonly Color DamageColor = Color.FromHtml("#FF6B5E");
  private static readonly Color _retaliationColor = Color.FromHtml("#FFB357");

  // Moving ----------------------------------------------------------------------------------------------------

  public void AnimateTroopMove(Vector2I from, Vector2I to) {
    EnsureInitialized();
    if (!_pieces.TryGetValue(to, out var piece) && !_pieces.TryGetValue(from, out piece)) return;
    if (!IsInstanceValid(piece.Root)) return;
    Travel(piece, StandingPlace(_lastState, from, ModelLibrary.IsNavalUnit(piece.Look.Type)), StandingPlace(_lastState, to), Distance(from, to));
  }

  private static int Distance(Vector2I a, Vector2I b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

  /// <summary>Land pieces hop once per tile, the ones that swim or fly glide.</summary>
  private void Travel(Piece piece, Vector3 start, Vector3 end, int tiles) {
    var (root, figure) = (piece.Root, piece.Figure);
    var afloat = ModelLibrary.IsNavalUnit(piece.Look.Type) || ModelLibrary.IsFlyingUnit(piece.Look.Type);
    var hops = Math.Clamp(tiles, 1, 4);
    var lean = figure.Rotation;
    root.Position = start;

    var tween = root.CreateTween();
    tween.TweenMethod(Callable.From<float>(t => {
      var place = start.Lerp(end, t);
      var step = Mathf.PosMod(t * hops, 1f);
      if (t >= 1f) step = 0f;
      if (!afloat) {
        place.Y += 4f * step * (1f - step) * HOP_HEIGHT;
        figure.Rotation = lean + new Vector3(Mathf.Sin(step * Mathf.Tau) * 0.10f, 0f, 0f);
      }
      root.Position = place;
    }), 0f, 1f, HOP_TIME * hops * (afloat ? 1.25f : 1f)).SetTrans(Tween.TransitionType.Sine).SetEase(afloat ? Tween.EaseType.InOut : Tween.EaseType.Out);
    tween.TweenCallback(Callable.From(() => {
      figure.Rotation = lean;
      if (!afloat) Puff(end, 5, 0.55f);
      Squash(figure);
    }));
  }

  /// <summary>A piece put down with a little too much enthusiasm.</summary>
  private static void Squash(Node3D figure) {
    var rest = figure.Scale;
    var tween = figure.CreateTween();
    tween.TweenProperty(figure, "scale", rest * new Vector3(1.07f, 0.90f, 1.07f), 0.05f);
    tween.TweenProperty(figure, "scale", rest, 0.12f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
  }

  /// <summary>New pieces come down from above.</summary>
  private static void DropIn(Node3D figure) {
    var rest = figure.Scale;
    figure.Position = new Vector3(0f, 0.9f, 0f);
    figure.Scale = rest * 0.6f;
    var tween = figure.CreateTween().SetParallel();
    tween.TweenProperty(figure, "position", Vector3.Zero, 0.34f).SetTrans(Tween.TransitionType.Bounce).SetEase(Tween.EaseType.Out);
    tween.TweenProperty(figure, "scale", rest, 0.18f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
  }

  /// <summary>Unexplored tile picked up, turned over and taken away, uncovering what was below.</summary>
  private void FlipTile(Vector2I pos, int order) {
    var tile = _models[FogModel(HashTile(pos.X, pos.Y))].Place(_fogColor, castShadow: false);
    var start = TileOrigin(pos) + new Vector3(0f, LAND_TOP_Y + 0.02f, 0f);
    tile.Position = start;
    _effectsRoot.AddChild(tile);
    var tween = tile.CreateTween();
    tween.TweenInterval(order * 0.022f);
    tween.TweenMethod(Callable.From<float>(t => {
      var away = 1f - ((1f - t) * (1f - t));
      tile.Position = start + new Vector3(-0.10f * away, 0.75f * away, -0.10f * away);
      tile.Rotation = new Vector3(-Mathf.Pi * 0.85f * t, 0f, Mathf.Pi * 0.85f * t);
      tile.Scale = Vector3.One * Mathf.Max(0.001f, 1f - (t * t * t));
    }), 0f, 1f, 0.42f);
    tween.TweenCallback(Callable.From(tile.QueueFree));
  }

  // Fighting -------------------------------------------------------------------------------------------------------

  public void AnimateCombat(Vector2I from, Vector2I target, uint damageToDefender, uint damageToAttacker, bool defenderKilled) {
    EnsureInitialized();

    // The refresh already happened: whoever lost is gone, and the winner may stand on the tile it conquered.
    var advanced = defenderKilled && _fallen.ContainsKey(target) &&
      _fallen.TryGetValue(from, out var left) && _pieces.TryGetValue(target, out var winner) &&
      left.Player == winner.Look.Player && left.Type == winner.Look.Type;
    var attacker = _pieces.GetValueOrDefault(advanced ? target : from);
    var attackerDied = attacker == null && _fallen.ContainsKey(from);
    var striker = attacker?.Root ?? (attackerDied ? Ghost(from) : null);
    var victim = defenderKilled && _fallen.ContainsKey(target) ? Ghost(target) : null;

    var type = attacker?.Look.Type ?? (_fallen.TryGetValue(from, out var dead) ? dead.Type : TroopType.Warrior);
    var victimColor = TechCatalog.PlayerColor(
      _fallen.TryGetValue(target, out var lost) ? lost.Player : _pieces.TryGetValue(target, out var standing) ? standing.Look.Player : 0u);
    var start = advanced ? _fallen[from].Place : attacker?.Look.Place ?? StandingPlace(_lastState, from);
    var goal = victim?.Position ?? StandingPlace(_lastState, target);
    if (advanced && striker != null) striker.Position = start;

    var tween = CreateTween();
    if (Distance(from, target) > 1) {
      var missile = _models[MissileModel(type)].Place(TechCatalog.PlayerColor(attacker?.Look.Player ?? 0u), castShadow: true);
      Shoot(tween, missile, type, start + new Vector3(0f, 0.42f, 0f), goal + new Vector3(0f, 0.32f, 0f), Distance(from, target));
    }
    else if (striker != null) {
      var reach = start.Lerp(goal, 0.42f) + new Vector3(0f, 0.12f, 0f);
      tween.TweenProperty(striker, "position", reach, 0.10f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
    }

    tween.TweenCallback(Callable.From(() => {
      if (victim != null) Topple(victim, goal - start);
      else Hurt(target);
      Chips(goal + new Vector3(0f, 0.30f, 0f), victimColor, defenderKilled ? 12 : 5, 0.8f);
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
        if (IsInstanceValid(attacker!.Root)) Travel(attacker, striker.Position, attacker.Look.Place, 1);
      }));
    }
    else {
      tween.TweenProperty(striker, "position", start, 0.16f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
      if (damageToAttacker > 0) tween.TweenCallback(Callable.From(() => Hurt(from)));
    }
  }

  /// <summary>Knocks over a piece that something other than an attack took off the board.</summary>
  public void AnimateLoss(Vector2I tile) {
    EnsureInitialized();
    if (!_fallen.TryGetValue(tile, out var look)) return;
    Chips(look.Place + new Vector3(0f, 0.30f, 0f), TechCatalog.PlayerColor(look.Player), 10, 0.8f);
    Topple(Ghost(tile), Vector3.Right);
  }

  /// <summary>Copy of a piece that is no longer on the board.</summary>
  private Node3D Ghost(Vector2I pos) {
    var look = _fallen[pos];
    var ghost = new Node3D { Position = look.Place };
    ghost.AddChild(Figurine(look));
    _effectsRoot.AddChild(ghost);
    return ghost;
  }

  private static void Topple(Node3D piece, Vector3 push) {
    if (!IsInstanceValid(piece)) return;
    var away = new Vector3(push.X, 0f, push.Z).Normalized();
    if (away == Vector3.Zero) away = Vector3.Right;
    var axis = Vector3.Up.Cross(away).Normalized();
    var start = piece.Position;
    var tween = piece.CreateTween();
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
    var figure = piece.Figure;
    var meshes = new List<GeometryInstance3D>();
    CollectMeshes(figure, meshes);
    var rest = figure.Rotation;
    var tween = figure.CreateTween();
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
    missile.Position = start;
    _effectsRoot.AddChild(missile);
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

  private void Puff(Vector3 place, int count, float force) => Throw("fx/puff", place, count, force, [Colors.White], 0.42f, gravity: 0.2f, lift: 0.25f);

  private void Throw(string model, Vector3 place, int count, float force, Color[] colors, float size = 1f, float gravity = 2.7f, float lift = 1.45f) {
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

    var tween = root.CreateTween();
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
    var height = _lastState != null ? PieceTop(_lastState, tile) + 0.52f : 1.0f;
    var start = StandingPlace(_lastState, tile) + new Vector3(0f, height, 0f);
    var label = AcquireLabel(text, color.Lerp(UiTheme.Cream, 0.42f), 0.0085f);
    label.Position = start;
    label.Scale = Vector3.One * 0.4f;
    _effectsRoot.AddChild(label);

    var tween = CreateTween().SetParallel();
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

    var tween = root.CreateTween();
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
