namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>What has happened so far is written in there.</summary>
internal sealed partial class Notebook : TableThing {
  /// <summary>Where the cover turns, and how far: it lies on the cloth, and its spine is a little higher.</summary>
  private static readonly Vector3 _spine = new(-0.540f, 0.097f, 0f);
  private const float OPEN = 183.5f;

  private readonly Track _track = null!;
  private readonly Node3D _cover = null!;
  private readonly Aabb _shut;
  private float _angle;

  /// <summary>
  /// Tells that somebody wants to read it, or has read enough. Whoever answers yes will open and close it; otherwise it does it
  /// on its own.
  /// </summary>
  public Func<bool>? Asked { get; set; }
  public bool IsOpen { get; private set; }

  public Notebook() { }

  public Notebook(ModelLibrary models) {
    Add(models["table/notebook_pages"]);
    _cover = Add(models["table/notebook_cover"], place: _spine);
    (_track, _shut) = (AddTrack(), Body);
  }

  public override void Touch() {
    if (Asked?.Invoke() != true) Show(!IsOpen);
  }

  public void Show(bool open) {
    if (open == IsOpen) return;
    IsOpen = open;
    _track.Stop();
    SoundManager.Instance?.PlayRustle(0.9f);
    var (from, to) = (_angle, open ? OPEN : 0f);
    void Turn(float degrees) {
      _angle = degrees;
      _cover.Basis = new Basis(Vector3.Back, Mathf.DegToRad(degrees));
    }
    // A finger lifts it to the top, and it falls on the other side.
    _track.Then(0.24f, t => Turn(Mathf.Lerp(from, 92f, Mathf.Sin(t * Mathf.Pi * 0.5f)))).Then(0.24f, t => Turn(Mathf.Lerp(92f, to, t * t)), 0.55f);
    _track.Then(0.16f, t => Turn(to + ((open ? -5f : 5f) * Arc(t))), 0.15f);
    Body = open ? _shut.Merge(new Aabb(new Vector3(-1.62f, 0f, -0.39f), new Vector3(1f, 0.04f, 0.78f))) : _shut;
    Wake();
  }
}
