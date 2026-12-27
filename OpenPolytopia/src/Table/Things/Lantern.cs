namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>There is a light in it, day and night, until somebody puts it out.</summary>
internal sealed partial class Lantern : TableThing {
  /// <summary>How far in front of it the light falls on the cloth.</summary>
  private const float SPILL = 0.75f;
  private static readonly Vector3 _glow = new(0.62f, 0.40f, 0.25f);

  private readonly RoomLight? _room;
  private readonly Node3D _light = null!;
  private readonly Track _track = null!, _smoking = null!;
  private readonly Wisp _smoke = null!;

  public Lantern() { }

  /// <param name="models">Where it comes from.</param>
  /// <param name="room">The room that it lights, if it's large enough for that.</param>
  public Lantern(ModelLibrary models, RoomLight? room) {
    _room = room;
    Add(models["occasions/pumpkin"]);
    _light = AddLight(models["occasions/pumpkin_light"]);
    _smoke = AddWisp(models["fx/wisp"], "smoke", new Vector3(0f, 0.55f, 0.52f));
    (_track, _smoking) = (AddTrack(), AddTrack());
  }

  public override void _Ready() {
    base._Ready();
    Spill(_light.Visible);
  }

  public override void _ExitTree() => Spill(false);

  private void Spill(bool burns) => _room?.PutLantern(Transform * new Vector3(0f, 0f, SPILL), burns ? _glow : Vector3.Zero);

  public override void Touch() {
    if (!_track.IsOver) return;
    var burns = _light.Visible;
    Rock(_track, Whole, 0.30f, 6f);
    _smoking.Stop();
    _smoke.Show(0f);
    if (burns) {
      SoundManager.Instance?.PlayBreath();
      _smoking.Wait(0.1f).Then(Wisp.LIFE, _smoke.Show);
    }
    else SoundManager.Instance?.PlayMatch();
    _light.Visible = !burns;
    Spill(!burns);
  }
}
