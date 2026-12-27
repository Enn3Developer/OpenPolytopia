namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using static BoardSpace;

/// <summary>Blows, missiles, and what they do. When a fight is told the board shows already how it has ended: whoever has lost comes back for it as a ghost.</summary>
internal sealed class Fights(BoardRenderer board) : BoardPart(board) {
  private static readonly StringName _flash = "flash";
  private static readonly Color _retaliationColor = Color.FromHtml("#FFB357");

  /// <summary>From the hand until the blow: how long the die falls, and how long one has to read it.</summary>
  private const float DIE_FALL = 0.42f, DIE_TIME = 0.68f;

  /// <summary>How much later everybody goes off than whoever has set them off.</summary>
  private const float NEXT_BANG = 0.13f;

  /// <summary>Everybody who takes part in a fight, as they are on the board after it.</summary>
  /// <param name="From">Where the blow comes from.</param>
  /// <param name="Target">Where it goes.</param>
  /// <param name="Attacker">Who has struck, if they are still there.</param>
  /// <param name="Striker">What moves on the board to strike: a piece, or the ghost of one.</param>
  /// <param name="Victim">The ghost of whoever has lost.</param>
  /// <param name="Advanced">Whether the winner has taken the place of the loser.</param>
  /// <param name="Start">Where the striker stands before it.</param>
  /// <param name="Goal">Where the other one does.</param>
  /// <param name="Paint">What chips off whoever is struck.</param>
  private sealed record Duel(Vector2I From, Vector2I Target, Piece? Attacker, Node3D? Striker, Node3D? Victim, bool Advanced, Vector3 Start, Vector3 Goal, Color Paint) {
    public int Range { get; } = Distance(From, Target);
  }

  /// <param name="from">Who strikes.</param>
  /// <param name="target">Who is struck.</param>
  /// <param name="damageToDefender">What it costs one of them.</param>
  /// <param name="damageToAttacker">And the other one.</param>
  /// <param name="defenderKilled">Whether that was the end.</param>
  /// <param name="roll">What it says on the die, 0 where nobody rolls one.</param>
  public void Strike(Vector2I from, Vector2I target, uint damageToDefender, uint damageToAttacker, bool defenderKilled, int roll = 0) {
    var (duel, late) = Cast(from, target, defenderKilled);
    var tween = Effects.Animate();
    // First the die, then the blow.
    if (roll > 0 && !Board.IsTooFast) {
      RollDie(duel, roll);
      late += DIE_TIME;
    }
    if (late > 0f) tween.TweenInterval(late);
    if (duel.Range > 1) Shoot(tween, duel);
    else if (duel.Striker != null) {
      var reach = duel.Start.Lerp(duel.Goal, 0.42f) + new Vector3(0f, 0.12f, 0f);
      tween.TweenProperty(duel.Striker, "position", reach, 0.10f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
    }
    tween.TweenCallback(Callable.From(() => {
      Land(duel, defenderKilled);
      if (roll == House.MISS) Effects.Write(target, "Whiff!", Colors.White);
      if (damageToDefender > 0) Effects.Write(target, defenderKilled ? $"-{damageToDefender}!" : $"-{damageToDefender}", Effects.DAMAGE);
      if (damageToAttacker > 0) Effects.Write(from, $"-{damageToAttacker}", _retaliationColor);
    }));
    if (duel.Striker != null) ComeBack(tween, duel, duel.Striker, isHurt: damageToAttacker > 0);
  }

  /// <summary>
  /// Finds out who stands where. The board has been refreshed already: whoever lost is gone, and the winner may stand on the tile it conquered, as
  /// something else if it has left its ship for that.
  /// </summary>
  /// <returns>The two of them, and how much later the fight begins because somebody is still on the way.</returns>
  private (Duel Duel, float Late) Cast(Vector2I from, Vector2I target, bool defenderKilled) {
    var hasFallen = defenderKilled && Pieces.Fallen.ContainsKey(target);
    var advanced = hasFallen && Pieces.Fallen.TryGetValue(from, out var left) && Pieces.All.TryGetValue(target, out var winner) && left.Player == winner.Look.Player;
    var attacker = Pieces.All.GetValueOrDefault(advanced ? target : from);
    // Both sides look each other in the eye.
    var striker = attacker?.Root ?? (Pieces.Fallen.ContainsKey(from) ? Ghost(from, YawTowards(Compass.Towards(from, target))) : null);
    var victim = hasFallen ? Ghost(target, YawTowards(Compass.Towards(target, from))) : null;
    var start = advanced ? Pieces.Fallen[from].Place : attacker?.Look.Place ?? Sight.StandingPlace(State, from);
    // Whoever has been sent into a fight before getting anywhere gets there first.
    var late = attacker == null ? 0f : Moves.Hurry(attacker, advanced ? Pieces.OnTheWay.GetValueOrDefault(from) : attacker.Journey);
    if (advanced && late == 0f) {
      Moves.Turn(attacker!, Pieces.Fallen[from].Yaw);
      striker!.Position = start;
    }
    var struck = Pieces.Fallen.TryGetValue(target, out var lost) ? lost.Player : Pieces.All.TryGetValue(target, out var standing) ? standing.Look.Player : 0u;
    return (new Duel(from, target, attacker, striker, victim, advanced, start, victim?.Position ?? Sight.StandingPlace(State, target), Board.ColorOf(struck)), late);
  }

  /// <summary>The blow gets there. Whoever aims at the ground only gets it wet.</summary>
  private void Land(Duel duel, bool defenderKilled) {
    if (!duel.Advanced) Tides.LetIn(duel.Target);
    if (duel.Victim != null) Topple(duel.Victim, duel.Goal - duel.Start);
    else Hurt(duel.Target);
    if (duel.Victim == null && !Pieces.All.ContainsKey(duel.Target)) Effects.Splash(duel.Goal + new Vector3(0f, 0.08f, 0f), 12, 1.1f);
    else Effects.Chips(duel.Goal + new Vector3(0f, 0.30f, 0f), duel.Paint, defenderKilled ? 12 : 5, 0.8f);
  }

  /// <summary>What becomes of whoever has struck: they fall, they take the place of the loser, or they go back to their own.</summary>
  private void ComeBack(Tween tween, Duel duel, Node3D striker, bool isHurt) {
    if (duel.Attacker is not { } attacker) {
      tween.TweenInterval(0.08f);
      tween.TweenCallback(Callable.From(() => Topple(striker, duel.Start - duel.Goal)));
    }
    else if (duel.Advanced) {
      var strike = YawTowards(Compass.Towards(duel.From, duel.Target));
      tween.TweenInterval(0.10f);
      tween.TweenCallback(Callable.From(() => Tides.LetIn(duel.Target, IsInstanceValid(attacker.Root) ? Moves.Travel(attacker, [striker.Position, attacker.Look.Place], [strike], strike) : 0f)));
    }
    else {
      tween.TweenProperty(striker, "position", duel.Start, 0.16f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
      if (isHurt) tween.TweenCallback(Callable.From(() => Hurt(duel.From)));
    }
  }

  /// <summary>Throws a die between two pieces, on the side of whoever is looking, and leaves it there until somebody has read it.</summary>
  private void RollDie(Duel duel, int pips) {
    var aside = (duel.Goal - duel.Start).Cross(Vector3.Up).Normalized();
    if (aside.X + aside.Z < 0f) aside = -aside;
    var place = duel.Start.Lerp(duel.Goal, 0.5f) + (aside * 0.85f);
    var up = pips switch { 1 => new Basis(Vector3.Right, -Mathf.Pi * 0.5f), 2 => new Basis(Vector3.Right, Mathf.Pi), 3 => new Basis(Vector3.Back, Mathf.Pi * 0.5f), 4 => new Basis(Vector3.Back, -Mathf.Pi * 0.5f), 6 => new Basis(Vector3.Right, Mathf.Pi * 0.5f), _ => Basis.Identity };
    var die = Models["table/die"].Place(Colors.White, castShadow: true);
    var (turned, rest) = (new Basis(Vector3.Up, 0.5f) * up, place + new Vector3(0f, DieThrow.HALF * 1.05f, 0f));
    Effects.Root.AddChild(die);
    void Fly(float t) {
      // It falls, bounces once, and turns until it lies still.
      var height = t < 0.62f ? 1.5f * (1f - Mathf.Pow(t / 0.62f, 2f)) : 0.32f * Mathf.Sin((t - 0.62f) / 0.38f * Mathf.Pi);
      var left = Mathf.Pow(1f - t, 1.6f);
      die.Transform = new Transform3D(new Basis(new Vector3(0.8f, 0.2f, -0.6f).Normalized(), left * 13f) * turned * Basis.FromScale(Vector3.One * 1.05f), rest + new Vector3(0.55f * left, height, -0.55f * left));
    }
    Fly(0f);
    var tween = Effects.Animate(die);
    tween.TweenMethod(Callable.From<float>(Fly), 0f, 1f, DIE_FALL);
    tween.TweenCallback(Callable.From(() => Board.Make(Noise.Knock, 0.55f)));
    tween.TweenInterval(DIE_TIME - DIE_FALL + 0.45f);
    tween.TweenProperty(die, "scale", Vector3.One * 0.01f, 0.16f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
    tween.TweenCallback(Callable.From(die.QueueFree));
  }

  /// <summary>Pieces go off, one after the other. The first one has already fallen in front of everybody.</summary>
  /// <param name="tiles">Where, in that order.</param>
  /// <param name="roll">Whether there was a die to wait for.</param>
  public void GoOff(IReadOnlyList<Vector2I> tiles, int roll = 0) {
    if (Board.IsTooFast) return;
    for (var i = 0; i < tiles.Count; i++) {
      var tile = tiles[i];
      var isKnown = Pieces.Fallen.TryGetValue(tile, out var look);
      var color = isKnown ? Board.ColorOf(look.Player) : Colors.White;
      var ghost = i > 0 && isKnown ? Ghost(tile, look.Yaw) : null;
      var place = Sight.StandingPlace(State, tile) + new Vector3(0f, 0.35f, 0f);
      var tween = Effects.Animate();
      tween.TweenInterval((roll > 0 ? DIE_TIME : 0f) + 0.16f + (i * NEXT_BANG));
      tween.TweenCallback(Callable.From(() => {
        if (ghost != null && IsInstanceValid(ghost)) ghost.QueueFree();
        Effects.Chips(place, color, 14, 1.5f);
        Effects.Throw("fx/star", place, 9, 1.7f, [Colors.White]);
        Board.Make(Noise.Bang);
      }));
    }
  }

  /// <summary>Knocks over a piece that something other than an attack took off the board.</summary>
  public void Lose(Vector2I tile) {
    if (!Pieces.Fallen.TryGetValue(tile, out var look)) return;
    Effects.Chips(look.Place + new Vector3(0f, 0.30f, 0f), Board.ColorOf(look.Player), 10, 0.8f);
    Topple(Ghost(tile, look.Yaw), Vector3.Right);
  }

  /// <summary>Copy of a piece that is no longer on the board, looking a certain way.</summary>
  private Node3D Ghost(Vector2I pos, float yaw) {
    var look = Pieces.Fallen[pos] with { Yaw = yaw };
    var ghost = new Node3D { Position = look.Place };
    ghost.AddChild(Figurines.Figurine(look).Pivot);
    Effects.Root.AddChild(ghost);
    return ghost;
  }

  private void Topple(Node3D piece, Vector3 push) {
    if (!IsInstanceValid(piece)) return;
    var away = new Vector3(push.X, 0f, push.Z).Normalized();
    if (away == Vector3.Zero) away = Vector3.Right;
    var axis = Vector3.Up.Cross(away).Normalized();
    var start = piece.Position;
    var tween = Effects.Animate(piece);
    tween.TweenMethod(Callable.From<float>(t => {
      piece.Basis = new Basis(axis, Mathf.Min(t * 1.9f, 1.52f));
      piece.Position = start + (away * 0.16f * t) + new Vector3(0f, Mathf.Sin(Mathf.Min(t * 2f, 1f) * Mathf.Pi) * 0.10f, 0f);
    }), 0f, 1f, 0.30f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    tween.TweenInterval(0.12f);
    tween.TweenProperty(piece, "scale", Vector3.One * 0.01f, 0.18f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
    tween.TweenCallback(Callable.From(piece.QueueFree));
  }

  private void Hurt(Vector2I tile) {
    if (!Pieces.All.TryGetValue(tile, out var piece) || !IsInstanceValid(piece.Figure)) return;
    if (piece.Dial is { Waits: true }) Dials.Settle(piece, now: true);
    var figure = piece.Figure;
    var meshes = new List<GeometryInstance3D>();
    figure.CollectMeshes(meshes);
    var rest = figure.Rotation;
    var tween = Effects.Animate(figure);
    tween.TweenMethod(Callable.From<float>(t => {
      figure.Rotation = rest + new Vector3(Mathf.Sin(t * 19f) * 0.16f * (1f - t), 0f, Mathf.Cos(t * 16f) * 0.12f * (1f - t));
      foreach (var mesh in meshes) mesh.SetInstanceShaderParameter(_flash, new Color(1f, 1f, 1f, Mathf.Max(0f, 0.75f - (t * 2.4f))));
    }), 0f, 1f, 0.30f);
    tween.TweenCallback(Callable.From(() => figure.Rotation = rest));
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

  /// <summary>Something flies from one to the other, in an arc.</summary>
  private void Shoot(Tween tween, Duel duel) {
    var type = duel.Attacker?.Look.Type ?? (Pieces.Fallen.TryGetValue(duel.From, out var dead) ? dead.Type : TroopType.Warrior);
    var missile = Models[MissileModel(type)].Place(Board.ColorOf(duel.Attacker?.Look.Player ?? 0u), castShadow: true);
    var (start, goal) = (duel.Start + new Vector3(0f, 0.42f, 0f), duel.Goal + new Vector3(0f, 0.32f, 0f));
    var arc = 0.40f + (duel.Range * 0.16f);
    var tumbles = type is TroopType.Catapult or TroopType.IceFortress or TroopType.Puffer or TroopType.FireDragon;
    (missile.Position, missile.Visible) = (start, false);
    Effects.Root.AddChild(missile);
    tween.TweenCallback(Callable.From(missile.Show));
    tween.TweenMethod(Callable.From<float>(t => {
      missile.Position = start.Lerp(goal, t) + new Vector3(0f, 4f * t * (1f - t) * arc, 0f);
      if (tumbles) missile.Rotation = new Vector3(t * 9f, t * 4f, 0f);
      else Aim(missile, goal - start + new Vector3(0f, 4f * (1f - (2f * t)) * arc, 0f));
    }), 0f, 1f, 0.14f + (duel.Range * 0.05f));
    tween.TweenCallback(Callable.From(missile.QueueFree));
  }

  private static void Aim(Node3D node, Vector3 direction) {
    if (direction.LengthSquared() < 0.000001f) return;
    var up = Mathf.Abs(direction.Normalized().Y) > 0.98f ? Vector3.Forward : Vector3.Up;
    node.Basis = Basis.LookingAt(direction, up, useModelFront: true);
  }
}
