namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>There is still something hot in it.</summary>
internal sealed partial class Mug : TableThing {
  private const float FOOT = 0.30f, RIM = 0.52f;

  private readonly Track _track = null!;
  private readonly List<(Wisp Steam, Track Track)> _steam = [];

  public Mug() { }

  /// <param name="models">Where it comes from.</param>
  /// <param name="model">The mug as it is today.</param>
  /// <param name="lid">What somebody has put on it to keep it warm.</param>
  public Mug(ModelLibrary models, string model, string? lid = null) {
    Add(models[model]);
    if (lid != null) {
      var hat = Add(models[lid], place: new Vector3(0f, 0.575f, 0f), yaw: 70f);
      hat.Basis = hat.Basis.Scaled(Vector3.One * 2.6f) * new Basis(Vector3.Right, 0.10f);
    }
    _track = AddTrack();
    foreach (var (x, z) in ((float, float)[])[(-0.10f, 0.02f), (0.08f, 0.09f), (0.04f, -0.10f)]) _steam.Add((AddWisp(models["fx/wisp"], "steam", new Vector3(x, lid == null ? RIM : RIM + 0.10f, z)), AddTrack()));
  }

  public override void Touch() {
    if (!_track.IsOver) return;
    SoundManager.Instance?.PlayClink(0.9f);
    Wobble(_track, Whole, Whole.Transform, FOOT, 9f, 1.1f, 1.7f, loud => SoundManager.Instance?.PlayClink(loud * 0.30f, 0.9f), Chance(0f, Mathf.Tau));
    foreach (var (steam, track) in _steam) {
      if (track.IsOver) track.Wait(Chance(0f, 0.7f)).Then(Wisp.LIFE, steam.Show);
    }
  }
}
