namespace OpenPolytopia;

using Godot;

/// <summary>
/// Where there is a table with a game on it there is a cat. It sleeps through all the wars of the world, and purrs when somebody touches it.
/// </summary>
internal sealed partial class SleepingCat : TableThing {
  /// <summary>Seconds from one breath to the next, and how much bigger it gets with each of them.</summary>
  private const float BREATH = 3.4f, SWELL = 0.020f;
  /// <summary>How far it turns its head and how high it lifts it, how long that takes, and how long it stays awake.</summary>
  private const float LOOK = 26.8f, RISE = 0.04f, LIFT = 0.30f, AWAKE = 2.4f;
  /// <summary>How long its eyes are shut when it blinks.</summary>
  private const float BLINK = 0.11f;
  /// <summary>How far the tip of its tail goes to either side, in degrees. Any farther and it would be in the paws.</summary>
  private const float AWAY = -7f, CLOSE = 2f;
  /// <summary>It takes a heavy blow on the table to wake it up.</summary>
  private const float DISTURBING = 0.035f;

  /// <summary>What the head turns around, from where it lies on the paws to where it looks at whoever is in front of the table.</summary>
  private static readonly Vector3 _nape = new Vector3(-0.71f, 0.557f, 0.431f).Normalized();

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
    Body = new Aabb(new Vector3(-0.78f, 0f, -0.47f), new Vector3(1.48f, 0.62f, 1.08f));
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
    var turn = _rest * new Transform3D(new Basis(_nape, Mathf.DegToRad(LOOK * share)), Vector3.Up * RISE * share);
    (_asleep.Transform, _awake.Transform) = (turn, turn);
  }

  /// <summary>It looks up to see who it is. That's usually disappointing, and it goes back to sleep.</summary>
  public override void Touch() {
    if (!_head.IsOver) {
      // Again? The tail says it all.
      if (_tail.IsOver) Swish(0.9f, 2);
      return;
    }
    SoundManager.Instance?.PlayPurr();
    WakeUp();
  }

  private void WakeUp() {
    _head.Then(() => Open(eyes: true)).Then(LIFT, t => Raise(Mathf.SmoothStep(0f, 1f, t)));
    var blink = Chance(0.6f, 1.2f);
    _head.Wait(blink).Then(() => Open(eyes: false)).Wait(BLINK).Then(() => Open(eyes: true)).Wait(AWAKE - blink).Then(() => Open(eyes: false));
    _head.Then(LIFT * 2.6f, t => Raise(1f - Mathf.SmoothStep(0f, 1f, t)));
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
