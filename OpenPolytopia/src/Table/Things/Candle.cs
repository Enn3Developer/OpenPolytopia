namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>It burns when it's dark, unless somebody has blown it out.</summary>
internal sealed partial class Candle : TableThing {
  /// <summary>Where the flame starts.</summary>
  private static readonly Vector3 _wick = new(0.018f, 0.955f, 0.006f);
  /// <summary>The flame shines through the wax and on the brass below it.</summary>
  private static readonly Color _glow = new(1f, 0.66f, 0.30f, 0.30f);

  private readonly RoomLight _room = null!;
  private readonly Node3D _stick = null!, _flame = null!;
  private readonly Wisp _smoke = null!;
  private readonly Track _fire = null!, _smoking = null!;
  private bool _burns;

  public Candle() { }

  public Candle(ModelLibrary models, RoomLight room) {
    _room = room;
    _stick = Add(models["table/candle"]);
    _flame = AddLight(models["table/flame"], _wick);
    _smoke = AddWisp(models["fx/wisp"], "smoke", _wick + new Vector3(0f, 0.03f, 0f));
    (_fire, _smoking) = (AddTrack(), AddTrack());
    _burns = RoomLight.IsCandleLit;
    Glow(_burns ? 1f : 0f);
  }

  public override void _EnterTree() => _room.CandleChanged += Burn;
  public override void _ExitTree() => _room.CandleChanged -= Burn;

  private void Glow(float flame) {
    _flame.Visible = flame > 0f;
    _flame.Scale = new Vector3(0.5f + (0.5f * flame), Mathf.Max(0.01f, flame), 0.5f + (0.5f * flame));
    Shine(_stick, RoomLight.IsDark ? _glow with { A = _glow.A * Mathf.Min(1f, flame) } : Colors.Transparent);
  }

  private void Burn() {
    if (RoomLight.IsCandleLit == _burns) {
      Glow(_burns ? 1f : 0f);
      return;
    }
    _burns = !_burns;
    foreach (var track in (Track[])[_fire, _smoking]) track.Stop();
    _smoke.Show(0f);
    if (_burns) {
      // It takes, flares up, and calms down.
      _fire.Then(0.16f, t => Glow(1.35f * t)).Then(0.30f, t => Glow(Mathf.Lerp(1.35f, 1f, Mathf.SmoothStep(0f, 1f, t))));
      SoundManager.Instance?.PlayMatch();
    }
    else {
      SoundManager.Instance?.PlayBreath();
      _fire.Then(0.14f, t => Glow(1f - t));
      _smoking.Wait(0.10f).Then(Wisp.LIFE, _smoke.Show);
    }
    Wake();
  }

  public override void Touch() => _room.TouchCandle();
}
