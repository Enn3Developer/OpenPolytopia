namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common;
using Godot;

/// <summary>
/// All the music comes out of it, even if most people never notice. The record turns as long as something is playing, and with every new tune
/// somebody changes it. Whoever touches it gets to the shelf with the records.
/// </summary>
internal sealed partial class Gramophone : TableThing {
  /// <summary>Turns in a second, as it says on the label, and how long it takes to get there and to stop.</summary>
  private const float SPEED = 33.3f / 60f, SPIN_UP = 0.9f, SPIN_DOWN = 1.8f;
  /// <summary>How high a record goes when it's changed.</summary>
  private const float LIFT = 0.62f, CHANGE = 0.46f;
  private const int NOTES = 3;
  private const float NOTE_LIFE = 1.9f;
  /// <summary>Where the notes come out, and what color they have.</summary>
  private static readonly Vector3 _mouth = new(0f, 1.18f, 0.36f);
  private static readonly StringName _tint = "tint";
  private static readonly Color _brass = Color.FromHtml("#D9A441");

  private readonly Track _track = null!, _box = null!;
  private readonly Node3D _record = null!;
  private readonly List<(Node3D Node, Track Track)> _notes = [];
  private readonly Transform3D _plate;
  private float _speed, _angle, _hop, _flip;
  private bool _isListening;

  public event Action? Asked;

  public Gramophone() { }

  /// <param name="models">Where it comes from.</param>
  /// <param name="horn">The color that somebody has painted it.</param>
  public Gramophone(ModelLibrary models, Color horn) {
    var box = models["table/gramophone"];
    Add(box, horn);
    _plate = box.Sockets["record"];
    _record = Add(models["table/record"], _brass);
    for (var i = 0; i < NOTES; i++) {
      var note = models["tokens/note"].Place(_brass, castShadow: false);
      note.Visible = false;
      Whole.AddChild(note);
      _notes.Add((note, AddTrack()));
    }
    (_track, _box) = (AddTrack(), AddTrack());
    Lay();
  }

  private static bool IsPlaying => MusicPlayer.Instance is { Title.Length: > 0 };

  public override bool IsMoving => base.IsMoving || _speed > 0f || IsPlaying;

  public override void _EnterTree() {
    if (MusicPlayer.Instance is not { } band || _isListening) return;
    _isListening = true;
    band.TitleChanged += Change;
    if (!IsPlaying) return;
    // It has been going on for a while.
    (_speed, _angle) = (1f, Chance(0f, Mathf.Tau));
    Label();
  }

  public override void _ExitTree() {
    if (!_isListening || MusicPlayer.Instance is not { } band) return;
    _isListening = false;
    band.TitleChanged -= Change;
  }

  /// <summary>The label has the color of whoever the tune is about.</summary>
  private void Label() {
    var paint = MusicPlayer.Instance?.Now is { } record ? record.Paint : _brass;
    foreach (var child in _record.GetChildren()) (child as GeometryInstance3D)?.SetInstanceShaderParameter(_tint, paint);
    foreach (var (note, _) in _notes) foreach (var child in note.GetChildren()) (child as GeometryInstance3D)?.SetInstanceShaderParameter(_tint, paint);
  }

  /// <summary>Another record: the old one comes up, turns over on its way, and comes down as the new one.</summary>
  private void Change() {
    if (!IsPlaying || !IsVisibleInTree()) {
      if (IsPlaying) Label();
      Wake();
      return;
    }
    _track.Stop();
    (_hop, _flip) = (0f, 0f);
    _track.Then(CHANGE * 0.5f, t => (_hop, _flip) = (LIFT * (1f - ((1f - t) * (1f - t))), Mathf.Pi * t)).Then(Label);
    _track.Then(CHANGE * 0.5f, t => (_hop, _flip) = (LIFT * (1f - (t * t)), Mathf.Pi * (1f + t)), 0.25f).Then(() => (_hop, _flip) = (0f, 0f));
    for (var i = 0; i < NOTES; i++) Blow(i);
    Wake();
  }

  /// <summary>A note leaves the horn, swings up into the air and is gone.</summary>
  private void Blow(int which) {
    var (note, track) = _notes[which];
    track.Stop();
    note.Visible = false;
    var (side, sway) = ((which - 1) * 0.42f, Chance(0f, Mathf.Tau));
    track.Wait(CHANGE + (which * 0.34f)).Then(() => note.Visible = true).Then(NOTE_LIFE, t => {
      var size = 0.62f * Mathf.SmoothStep(0f, 0.18f, t) * (1f - Mathf.SmoothStep(0.62f, 1f, t));
      var place = _mouth + new Vector3((side * t) + (0.10f * Mathf.Sin(sway + (t * 7f))), 1.15f * t, 0.45f * Mathf.Sqrt(t));
      note.Transform = new Transform3D(new Basis(Vector3.Back, 0.35f * Mathf.Sin(sway + (t * 7f))).Scaled(Vector3.One * Mathf.Max(0.01f, size)), place);
    }).Then(() => note.Visible = false);
  }

  private void Lay() => _record.Transform = _plate * new Transform3D(new Basis(Vector3.Right, _flip) * new Basis(Vector3.Up, -_angle), new Vector3(0f, _hop, 0f));

  public override void Touch() {
    Asked?.Invoke();
    if (!_box.IsOver) return;
    SoundManager.Instance?.PlayCrank();
    Hop(_box, Whole, 0.05f, knock: 0f);
  }

  public override void Advance(float delta) {
    _speed = Mathf.MoveToward(_speed, IsPlaying && _track.IsOver ? 1f : 0f, delta / (IsPlaying ? SPIN_UP : SPIN_DOWN));
    _angle = Mathf.PosMod(_angle + (_speed * SPEED * Mathf.Tau * delta), Mathf.Tau);
    base.Advance(delta);
    Lay();
  }
}
