// cspell:ignore Slerp
namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>A box with a lid. It keeps its secret until the day comes; then there is a piece of somebody in it.</summary>
internal sealed partial class Present : TableThing {
  /// <summary>How high the box is without its lid, and the straw in it.</summary>
  private const float TALL = 0.40f, STRAW = 0.27f, SIZE = 0.80f;
  private static readonly string[] _pieces = ["fox", "rabbit", "duck", "cat", "bear", "turtle"];
  private static int _next;

  private readonly Track _track = null!, _lidTrack = null!;
  private readonly Node3D _lid = null!;
  private readonly PieceModel _surprise = null!;
  private readonly Color _paper;
  private Node3D? _piece;

  public bool IsOpen => _piece != null;

  public Present() { }

  public Present(ModelLibrary models, Color paper) {
    Add(models["occasions/gift"], paper);
    _lid = Add(models["occasions/gift_lid"], paper, new Vector3(0f, TALL, 0f));
    (_track, _lidTrack, _paper) = (AddTrack(), AddTrack(), paper);
    _surprise = models["tokens/" + _pieces[_next++ % _pieces.Length]];
  }

  public override void Touch() {
    if (IsMoving) return;
    if (_piece != null) Hop(_track, _piece, 0.30f, 360f, 0.3f);
    else if (Occasions.CanOpenPresents(TableClock.Now)) Open();
    else Shake();
  }

  /// <summary>Not yet. But there is something in it.</summary>
  private void Shake() {
    var (rest, lid, right, near) = (Whole.Transform, _lid.Transform, Right, Near);
    for (var i = 0; i < 3; i++) {
      var (way, height) = (i % 2 == 0 ? 1f : -1f, 0.13f * (1f - (i * 0.25f)));
      _track.Then(TimeOf(height), t => Whole.Transform = new Transform3D(new Basis(near, way * 0.13f * Mathf.Sin(t * Mathf.Pi)) * rest.Basis, rest.Origin + (right * way * 0.035f * Mathf.Sin(t * Mathf.Pi)) + new Vector3(0f, height * Arc(t), 0f)), 0.5f - (i * 0.1f));
      // The lid comes down a little later than the box.
      _lidTrack.Then(TimeOf(height), t => _lid.Transform = lid.Translated(new Vector3(0f, 0.07f * Arc(Mathf.Max(0f, (t - 0.4f) / 0.6f)), 0f)));
    }
    _track.Then(() => Whole.Transform = rest);
  }

  private void Open() {
    SoundManager.Instance?.PlayRustle(1f);
    var (rest, right, near) = (_lid.Transform, Right, Near);
    // The lid flies off and leans on the back of the box.
    var end = new Transform3D(new Basis(right, Mathf.DegToRad(-68f)) * rest.Basis, (near * -0.42f) + new Vector3(0f, 0.375f, 0f));
    var (from, to) = (rest.Basis.GetRotationQuaternion(), end.Basis.GetRotationQuaternion());
    _lidTrack.Then(TimeOf(0.8f), t => _lid.Transform = new Transform3D(new Basis(from.Slerp(to, Mathf.SmoothStep(0f, 1f, t))), rest.Origin.Lerp(end.Origin, t) + new Vector3(0f, 0.8f * Arc(t), 0f)), 0.7f);

    var piece = _piece = _surprise.Place(_paper.Lightened(0.35f));
    Whole.AddChild(piece);
    var place = new Vector3(0f, STRAW + (0.2f * SIZE), 0f);
    var turn = new Basis(right, Vector3.Up, near);
    piece.Transform = new Transform3D(turn.Scaled(Vector3.One * 0.01f), place with { Y = 0.1f });
    // Up over the rim, once around, and down on the straw.
    _track.Wait(0.12f).Then(TimeOf(0.75f), t => {
      var size = SIZE * Mathf.SmoothStep(0f, 0.3f, t);
      piece.Transform = new Transform3D((new Basis(Vector3.Up, Mathf.Tau * t) * turn).Scaled(Vector3.One * Mathf.Max(0.01f, size)), new Vector3(0f, Mathf.Lerp(0.1f, place.Y, t) + (0.75f * Arc(t)), 0f));
    }, 0.4f);
    Hop(_track, piece, 0.07f, knock: 0.15f, from: new Transform3D(turn.Scaled(Vector3.One * SIZE), place));
  }
}
