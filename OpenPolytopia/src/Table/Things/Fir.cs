namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>It shines when it's dark. A push, and the snow comes off its branches.</summary>
internal sealed partial class Fir : TableThing {
  private const int FLAKES = 12;
  private const float TALL = 1.9f, WIDE = 0.62f;
  /// <summary>What its lights do to the cloth around it, and to its own branches.</summary>
  private static readonly Vector3 _light = new(0.50f, 0.42f, 0.30f);
  private static readonly Color _glow = new(1f, 0.85f, 0.45f, 0.045f);

  private readonly RoomLight _room = null!;
  private readonly Node3D _branches = null!;
  private readonly Track _track = null!, _bells = null!;
  private readonly List<(Node3D Flake, Track Track)> _snow = [];

  public Fir() { }

  public Fir(ModelLibrary models, RoomLight room) {
    _room = room;
    _branches = Add(models["occasions/fir"]);
    AddLight(models["occasions/fir_lights"], material: "fairy_lights");
    (_track, _bells) = (AddTrack(), AddTrack());
    for (var i = 0; i < FLAKES; i++) {
      var flake = models["fx/confetti_a"].Place(Colors.White, castShadow: false);
      flake.Visible = false;
      AddChild(flake);
      _snow.Add((flake, AddTrack()));
    }
  }

  public override void _EnterTree() => _room.CandleChanged += Glow;

  public override void _Ready() {
    base._Ready();
    _room.PutLantern(Position, _light);
    Glow();
  }

  public override void _ExitTree() {
    _room.CandleChanged -= Glow;
    _room.PutLantern(Position, Vector3.Zero);
  }

  /// <summary>The candle lights itself when it gets dark, and that's the moment for the fir too.</summary>
  private void Glow() => Shine(_branches, RoomLight.IsDark ? _glow : Colors.Transparent);

  public override void Touch() {
    if (!_track.IsOver) return;
    SoundManager.Instance?.PlayRustle(1f);
    var (rest, axis) = (Whole.Transform, Near.Rotated(Vector3.Up, Chance(-0.7f, 0.7f)));
    _track.Then(1.5f, t => {
      var tired = Mathf.Exp(-3.6f * t) * (1f - t);
      Whole.Transform = new Transform3D(new Basis(axis, 0.10f * tired * Mathf.Sin(t * 27f)) * new Basis(Vector3.Up, 0.16f * tired * Mathf.Sin(t * 34f)) * rest.Basis, rest.Origin);
    });
    // Two baubles that touch, somewhere in there.
    if (_bells.IsOver) for (var i = 0; i < 4; i++) _bells.Wait(Chance(0.06f, 0.17f)).Then(() => SoundManager.Instance?.PlayGlass(Chance(0.15f, 0.40f), Chance(1.5f, 2.0f)));
    foreach (var (flake, track) in _snow) if (track.IsOver) Drop(flake, track);
  }

  /// <summary>A flake comes down swaying, lies on the cloth for a moment and melts.</summary>
  private static void Drop(Node3D flake, Track track) {
    var (height, angle, phase) = (Chance(0.45f, TALL), Chance(0f, Mathf.Tau), Chance(0f, Mathf.Tau));
    var way = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
    var from = (way * WIDE * (1.05f - (height / TALL * 0.8f))) + new Vector3(0f, height, 0f);
    var to = (from + (way * Chance(0.05f, 0.30f))) with { Y = 0.012f };
    track.Wait(Chance(0f, 0.35f)).Then(() => flake.Visible = true);
    track.Then(0.55f + (height * 0.45f), t => {
      flake.Position = from.Lerp(to, t) + (way.Cross(Vector3.Up) * 0.06f * Mathf.Sin(phase + (t * 9f)) * (1f - t));
      flake.Basis = new Basis(way, (1f - t) * Mathf.Sin(phase + (t * 11f))).Scaled(Vector3.One * 0.9f);
    });
    track.Wait(0.5f).Then(0.7f, t => flake.Scale = Vector3.One * Mathf.Max(0.01f, 0.9f * (1f - t))).Then(() => flake.Visible = false);
  }
}
