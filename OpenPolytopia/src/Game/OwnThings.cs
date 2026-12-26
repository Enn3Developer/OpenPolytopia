namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common;
using Godot;

/// <summary>
/// Where there is a table with a game on it there is a cat. It sleeps through all the wars of the world, and has something to say when
/// somebody touches it.
/// </summary>
internal sealed partial class SleepingCat : TableThing {
  /// <summary>Seconds from one breath to the next, and how much bigger it gets with each of them.</summary>
  private const float BREATH = 3.4f, SWELL = 0.020f;
  /// <summary>How far it lifts its head, how long that takes, and how long it stays awake.</summary>
  private const float LOOK = -26f, LIFT = 0.30f, AWAKE = 2.4f;
  /// <summary>How long its eyes are shut when it blinks.</summary>
  private const float BLINK = 0.11f;
  /// <summary>How far the tip of its tail goes to either side, in degrees. Any farther and it would be in the paws.</summary>
  private const float AWAY = -7f, CLOSE = 2f;
  /// <summary>It takes a heavy blow on the table to wake it up.</summary>
  private const float DISTURBING = 0.035f;

  private static readonly Vector3 _nape = new Vector3(1f, 0f, 1f).Normalized();

  private readonly Track _head = null!, _tail = null!;
  private readonly Node3D _body = null!, _asleep = null!, _awake = null!, _brush = null!;
  private readonly Transform3D _rest, _curl;
  private float _air = Chance(0f, BREATH), _next = Chance(4f, 9f);

  public SleepingCat() { }

  public SleepingCat(ModelLibrary models, Cat coat) {
    var (body, paint) = (models["table/cat"], ColorOf(coat));
    (_rest, _curl) = (body.Sockets["head"], body.Sockets["tail"]);
    _body = Add(body, paint);
    _asleep = Add(models["table/cat_head"], paint);
    _awake = Add(models["table/cat_head_awake"], paint);
    _brush = Add(models["table/cat_tail"], paint);
    (_asleep.Transform, _awake.Transform, _brush.Transform) = (_rest, _rest, _curl);
    _awake.Visible = false;
    Body = new Aabb(new Vector3(-0.72f, 0f, -0.66f), new Vector3(1.44f, 0.58f, 1.36f));
    (_head, _tail) = (AddTrack(), AddTrack());
  }

  public static Color ColorOf(Cat coat) => coat switch {
    Cat.Black => Color.FromHtml("#33323D"),
    Cat.White => Color.FromHtml("#F1ECE2"),
    Cat.Gray => Color.FromHtml("#8C93A0"),
    Cat.Brown => Color.FromHtml("#8A5E3F"),
    _ => Color.FromHtml("#D9843B"),
  };

  /// <summary>It never stops breathing.</summary>
  public override bool IsMoving => true;

  private void Open(bool eyes) => (_awake.Visible, _asleep.Visible) = (eyes, !eyes);

  private void Raise(float share) {
    var turn = _rest * new Transform3D(new Basis(_nape, Mathf.DegToRad(LOOK * share)), Vector3.Zero);
    (_asleep.Transform, _awake.Transform) = (turn, turn);
  }

  /// <summary>It looks up to see who it is. That's usually disappointing, and it goes back to sleep.</summary>
  public override void Touch() {
    if (!_head.IsOver) {
      // Again? The tail says it all.
      if (_tail.IsOver) Swish(0.9f, 2);
      return;
    }
    SoundManager.Instance?.PlayMew();
    WakeUp();
  }

  private void WakeUp() {
    _head.Then(() => Open(eyes: true)).Then(LIFT, t => Raise(Mathf.SmoothStep(0f, 1f, t)));
    var blink = Chance(0.6f, 1.2f);
    _head.Wait(blink).Then(() => Open(eyes: false)).Wait(BLINK).Then(() => Open(eyes: true)).Wait(AWAKE - blink).Then(() => Open(eyes: false));
    _head.Then(LIFT * 2.6f, t => Raise(1f - Mathf.SmoothStep(0f, 1f, t))).Then(() => SoundManager.Instance?.PlayPurr());
  }

  private void Swish(float time, int times) {
    for (var i = 0; i < times; i++) {
      _tail.Then(time * 0.34f, t => Curl(Mathf.Lerp(0f, AWAY, Mathf.SmoothStep(0f, 1f, t))));
      _tail.Then(time * 0.40f, t => Curl(Mathf.Lerp(AWAY, CLOSE, Mathf.SmoothStep(0f, 1f, t))));
      _tail.Then(time * 0.26f, t => Curl(Mathf.Lerp(CLOSE, 0f, Mathf.SmoothStep(0f, 1f, t))));
    }
  }

  private void Curl(float degrees) => _brush.Transform = _curl * new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(degrees)), Vector3.Zero);

  public override void Startle(float height) {
    if (height >= DISTURBING && _head.IsOver) WakeUp();
  }

  public override void Advance(float delta) {
    base.Advance(delta);
    _air = (_air + delta) % BREATH;
    // In, out, and a rest before the next one.
    var (t, lungs) = (_air / BREATH, 0f);
    if (t < 0.36f) lungs = Mathf.SmoothStep(0f, 1f, t / 0.36f);
    else if (t < 0.80f) lungs = 1f - Mathf.SmoothStep(0f, 1f, (t - 0.36f) / 0.44f);
    _body.Scale = new Vector3(1f + (SWELL * 0.25f * lungs), 1f + (SWELL * lungs), 1f + (SWELL * 0.25f * lungs));
    _next -= delta;
    if (_next > 0f) return;
    _next = Chance(6f, 15f);
    // It dreams of something.
    if (_tail.IsOver) Swish(Chance(1.0f, 1.5f), 1);
  }
}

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
