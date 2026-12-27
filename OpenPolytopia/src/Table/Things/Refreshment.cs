namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common;
using Godot;

/// <summary>What there is instead of the mug, for who likes something else.</summary>
internal sealed partial class Refreshment : TableThing {
  private readonly Track _track = null!;
  private readonly List<(Wisp Steam, Track Track)> _steam = [];
  private readonly Drink _drink;
  private readonly float _foot;

  public Refreshment() { }

  public Refreshment(ModelLibrary models, Drink drink) {
    var model = models[FileOf(drink)];
    Add(model);
    (_drink, _track) = (drink, AddTrack());
    // Cups stand on a saucer, which is what gives way.
    _foot = drink switch { Drink.Tea => 0.36f, Drink.Espresso => 0.30f, Drink.Lemonade => 0.19f, _ => 0.27f };
    if (!model.Sockets.TryGetValue("steam", out var hot)) return;
    foreach (var (x, z) in ((float, float)[])[(-0.07f, 0.02f), (0.06f, -0.06f)]) _steam.Add((AddWisp(models["fx/wisp"], "steam", hot.Origin + new Vector3(x, 0f, z)), AddTrack()));
  }

  public static string FileOf(Drink drink) => drink switch {
    Drink.Tea => "table/cup_tea",
    Drink.Espresso => "table/cup_espresso",
    Drink.Lemonade => "table/glass_lemonade",
    Drink.Stein => "table/stein",
    _ => "table/mug",
  };

  public override void Touch() {
    if (!_track.IsOver) return;
    if (_drink is Drink.Lemonade or Drink.Stein) {
      // Wood on felt, with ice in it, or foam.
      if (_drink == Drink.Lemonade) SoundManager.Instance?.PlayTinkle(0.5f);
      Rock(_track, Whole, _foot, 7f);
      return;
    }
    SoundManager.Instance?.PlayClink(0.8f, 1.12f);
    Wobble(_track, Whole, Whole.Transform, _foot, 7f, 1.1f, 1.9f, loud => SoundManager.Instance?.PlayClink(loud * 0.28f, 1.05f), Chance(0f, Mathf.Tau));
    foreach (var (steam, track) in _steam) {
      if (track.IsOver) track.Wait(Chance(0f, 0.7f)).Then(Wisp.LIFE, steam.Show);
    }
  }
}
