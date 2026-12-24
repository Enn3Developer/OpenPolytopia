namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// How a player leaves the board, and how a match ends: pieces that fall and are taken away, others that hop for joy, a few
/// chips of painted wood. It works out where everything is while there is something to see, and then it's gone.
/// </summary>
internal sealed partial class LastAct : Node3D {
  /// <summary>How long a piece lies there before somebody picks it up, and how long that takes.</summary>
  private const float LIES = 0.30f, TAKEN = 0.42f;
  /// <summary>The leaps of a happy piece, one after the other.</summary>
  private static readonly float[] _leaps = [0.42f, 0.30f, 0.15f];

  private sealed class Fallen(Node3D piece, Toppling fall, float start) {
    public Node3D Piece => piece;
    public Vector3 Place { get; } = piece.Position;
    public Toppling Fall => fall;
    public float Start => start;
    public int Knocks { get; set; }
  }

  private sealed class Happy(Func<Node3D?> figure, float start, float height, float sway) {
    public Func<Node3D?> Figure => figure;
    public float Start => start;
    public float Height => height;
    public float Sway => sway;
    public int Landed { get; set; }
  }

  private readonly List<Fallen> _fallen = [];
  private readonly List<Happy> _happy = [];
  private readonly List<(float Time, Action Do)> _later = [];
  private Confetti? _confetti;
  private Node3D? _chips;
  private float _time, _falling;

  /// <summary>How many times faster than usual pieces fall.</summary>
  public float Pace { get; set; } = 1f;
  public bool IsOver => _fallen.Count == 0 && _happy.Count == 0 && _later.Count == 0 && _confetti == null;
  /// <summary>Seconds until the last piece that is falling now is down.</summary>
  public float FallsFor {
    get {
      var last = 0f;
      foreach (var piece in _fallen) last = Mathf.Max(last, piece.Start + Toppling.HIT - _falling);
      return last / Pace;
    }
  }
  public int FallenCount => _fallen.Count;

  private static void Knock(float strength) => SoundManager.Instance?.PlayKnock(strength);

  /// <summary>Lets a piece fall after some seconds, and takes it away when it has stopped.</summary>
  public void Drop(Node3D piece, Toppling fall, float delay) {
    AddChild(piece);
    _fallen.Add(new Fallen(piece, fall, _falling + delay));
    SetProcess(true);
  }

  /// <summary>Lets a piece that is on the board hop. It's asked for again every time: somebody may have put another one there.</summary>
  /// <param name="figure">What hops, if it's still there.</param>
  /// <param name="delay">Seconds from now.</param>
  /// <param name="height">How much higher than the others.</param>
  /// <param name="sway">How much it leans to a side and to the other.</param>
  public void Cheer(Func<Node3D?> figure, float delay, float height, float sway) {
    _happy.Add(new Happy(figure, _time + delay, height, sway));
    SetProcess(true);
  }

  public void After(float delay, Action act) {
    _later.Add((_time + delay, act));
    SetProcess(true);
  }

  /// <summary>Throws the confetti. There is only one party at a time.</summary>
  public void Rain(Func<Node3D, Confetti> handful) {
    Sweep();
    AddChild(_chips = new Node3D());
    _confetti = handful(_chips);
    SetProcess(true);
  }

  private void Sweep() {
    _chips?.QueueFree();
    (_chips, _confetti) = (null, null);
  }

  /// <summary>Whatever was going on, it's over: everything is where it was.</summary>
  public void Clear() {
    foreach (var piece in _fallen) piece.Piece.QueueFree();
    foreach (var happy in _happy) Settle(happy);
    _fallen.Clear();
    _happy.Clear();
    _later.Clear();
    Sweep();
    SetProcess(false);
  }

  public override void _Ready() => SetProcess(!IsOver);
  public override void _Process(double delta) => Advance((float)Math.Min(delta, 0.1));

  public void Advance(float delta) {
    _time += delta;
    _falling += delta * Pace;
    for (var i = _fallen.Count - 1; i >= 0; i--) if (!Fall(_fallen[i])) _fallen.RemoveAt(i);
    for (var i = _happy.Count - 1; i >= 0; i--) if (!Hop(_happy[i])) _happy.RemoveAt(i);
    for (var i = _later.Count - 1; i >= 0; i--) {
      if (_later[i].Time > _time) continue;
      var act = _later[i].Do;
      _later.RemoveAt(i);
      act();
    }
    _confetti?.Advance(delta);
    if (_confetti is { IsOver: true }) Sweep();
    if (IsOver) SetProcess(false);
  }

  /// <summary>Returns false when there is nothing left of it.</summary>
  private bool Fall(Fallen piece) {
    var time = _falling - piece.Start;
    if (time <= 0f) return true;
    var taken = (time - Toppling.LENGTH - LIES) / TAKEN;
    if (taken >= 1f) {
      piece.Piece.QueueFree();
      return false;
    }
    var pose = taken > 0f ? piece.Fall.Taken(taken) : piece.Fall.At(time);
    piece.Piece.Transform = new Transform3D(pose.Basis, piece.Place + pose.Origin);
    // Once when it hits the board, and once more after the bounce. When it goes by too fast, nobody could listen to it.
    var knocks = time < Toppling.HIT ? 0 : time < Toppling.HIT + Toppling.BOUNCE ? 1 : 2;
    if (knocks > piece.Knocks && Pace <= 2f) Knock(knocks == 1 ? 0.60f : 0.20f);
    piece.Knocks = knocks;
    return true;
  }

  private bool Hop(Happy happy) {
    var time = _time - happy.Start;
    if (time <= 0f) return true;
    for (var i = 0; i < _leaps.Length; i++) {
      var height = _leaps[i] * happy.Height;
      var length = 0.738f * Mathf.Sqrt(_leaps[i]);
      if (time >= length) {
        time -= length;
        if (happy.Landed > i) continue;
        happy.Landed = i + 1;
        Knock(0.30f * Mathf.Pow(0.6f, i));
        continue;
      }
      if (happy.Figure() is not { } figure) return true;
      var t = time / length;
      figure.Position = new Vector3(0f, 4f * t * (1f - t) * height, 0f);
      figure.Rotation = new Vector3(0f, 0f, Mathf.Sin(t * Mathf.Pi) * happy.Sway * (i % 2 == 0 ? 1f : -1f));
      return true;
    }
    Settle(happy);
    return false;
  }

  private static void Settle(Happy happy) {
    if (happy.Figure() is { } figure) (figure.Position, figure.Rotation) = (Vector3.Zero, Vector3.Zero);
  }
}
