namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// What somebody left on the table, around the board. On some days of the year there is more than usual, see
/// <see cref="Occasions"/>.
/// </summary>
public partial class TableTop : Node3D {
  /// <summary>How much lower than the sea of the board the cloth is.</summary>
  private const float CLOTH = -0.44f;
  /// <summary>The top of the corners of the tray, and how far their middle is from the board.</summary>
  private const float CORNER_TOP = 0.150f, CORNER = 0.17f;
  /// <summary>Towards who sits at the table.</summary>
  private const float FRONT = 45f;

  private static readonly Color _red = Color.FromHtml("#C13A40"), _blue = Color.FromHtml("#3DA3BC"), _yellow = Color.FromHtml("#DBA63A"), _green = Color.FromHtml("#2F8957"),
    _purple = Color.FromHtml("#7A57A5"), _pink = Color.FromHtml("#E48A9B"), _mint = Color.FromHtml("#8ACBB0"), _sky = Color.FromHtml("#8AC3DD"), _orange = Color.FromHtml("#DF8338");

  /// <summary>
  /// What there is under the fir, in the order in which it comes: a box or a parcel, where from there, turned how much, how
  /// big, in which paper.
  /// </summary>
  private static readonly (bool IsBox, float X, float Z, float Yaw, float Size, Color Paper)[] _presents = [
    (true, -0.95f, 0.55f, 62f, 1.12f, _red), (false, 0.12f, 1.06f, 24f, 1f, default), (true, 0.98f, 0.42f, 30f, 1f, _green), (true, -0.68f, 1.30f, 12f, 0.86f, _blue), (false, -1.22f, -0.32f, 100f, 0.9f, default),
  ];

  private readonly ModelLibrary _models = null!;
  private readonly RoomLight _room = null!;
  private readonly List<TableThing> _things = [];
  private (uint WorldSize, Occasion Occasion, int Presents) _laid;
  private readonly SayingCard _saying = new();
  private float _span;
  private bool _isReading;
  private AlarmClock? _clock;
  private Timer? _midnight;
  private Notebook? _notebook;
  private CardDeck? _cards;
  /// <summary>What the player has chosen, and has been put on the table.</summary>
  private (TableLook Look, Color Paint)? _own;
  private TableThing? _drink, _plant, _cat, _gramophone;

  public TableTop() { }

  internal TableTop(ModelLibrary models, RoomLight room) {
    (_models, _room) = (models, room);
    AddChild(_saying);
  }

  /// <summary>Somebody has touched the notebook: they want to know what has happened, or have read enough.</summary>
  public event Action? NotebookTouched;
  /// <summary>Somebody has touched the old map.</summary>
  public event Action? MapTouched;
  /// <summary>Somebody has touched the gramophone, and wants to hear something else.</summary>
  public event Action? MusicTouched;
  /// <summary>The new year has just begun, and everybody at the table makes some noise.</summary>
  public event Action? YearBegan;

  /// <summary>Puts everything around a board, always at the same distance from the tray. Nothing happens if it's already there.</summary>
  public void Lay(uint worldSize) {
    var today = TableClock.Now;
    var now = (worldSize, Occasions.On(today), Occasions.Presents(today));
    if (now == _laid) return;
    (_laid, _span) = (now, worldSize * BoardSpace.TILE_SIZE);
    foreach (var thing in _things) {
      RemoveChild(thing);
      thing.QueueFree();
    }
    _things.Clear();
    (_clock, _notebook, _cards) = (null, null, null);
    (_own, _drink, _plant, _cat, _gramophone) = (null, null, null, null, null);

    LayUsualThings(now.Item2);
    if (now.Item2.HasFlag(Occasion.Winter)) LayWinter(now.Item3);
    if (now.Item2.HasFlag(Occasion.NewYear)) LayNewYear();
    if (now.Item2.HasFlag(Occasion.Halloween)) LayHalloween();
    if (now.Item2.HasFlag(Occasion.Spring)) LaySpring();
    LayOwnThings();
    _notebook?.Show(_isReading);
    WaitForMidnight();
  }

  /// <summary>Has a look at the clock and at the calendar: whoever plays until after midnight finds another table.</summary>
  public void Refresh() {
    if (_laid.WorldSize > 0) Lay(_laid.WorldSize);
    _clock?.Tell(TableClock.Now);
    WaitForMidnight();
  }

  /// <summary>Who has waited all year doesn't want to toast some seconds late.</summary>
  private void WaitForMidnight() {
    var now = TableClock.Now;
    var left = (now.Date.AddDays(1) - now).TotalSeconds;
    if (now is not { Month: 12, Day: 31 } || left > RoomLight.BETWEEN_GLANCES * 2.0 || _midnight != null) return;
    AddChild(_midnight = new Timer { OneShot = true, Autostart = true, WaitTime = Math.Max(0.1, left) });
    _midnight.Timeout += Toast;
  }

  /// <summary>The clock rings, the goblets touch and the meeples hop.</summary>
  private void Toast() {
    _midnight?.QueueFree();
    _midnight = null;
    if (!IsVisibleInTree()) return;
    _clock?.Tell(TableClock.Now);
    foreach (var thing in _things) if (thing is AlarmClock or Goblets or Meeples) thing.Poke();
    YearBegan?.Invoke();
  }

  // Hands on the table ------------------------------------------------------------------------------------------

  /// <summary>The first thing on a line that can be touched. Small ones are a little larger than they look.</summary>
  /// <param name="eye">Where the line starts.</param>
  /// <param name="way">Where it goes.</param>
  internal TableThing? ThingAt(Vector3 eye, Vector3 way) => Nearest(_things, eye, way);

  internal static TableThing? Nearest(IEnumerable<TableThing> things, Vector3 eye, Vector3 way) {
    const float finger = 0.06f;
    TableThing? found = null;
    var closest = float.MaxValue;
    foreach (var thing in things) {
      if (!thing.CanBeTouched) continue;
      var there = thing.GlobalTransform.AffineInverse();
      if (Reach(thing.Body.Grow(finger), there * eye, there.Basis * way) is { } distance && distance < closest) (found, closest) = (thing, distance);
    }
    return found;
  }

  /// <summary>How far along a line a box begins, if the line meets it at all.</summary>
  private static float? Reach(Aabb box, Vector3 eye, Vector3 way) {
    var (begin, end) = (0f, float.MaxValue);
    for (var axis = 0; axis < 3; axis++) {
      var (one, other) = ((box.Position[axis] - eye[axis]) / way[axis], (box.End[axis] - eye[axis]) / way[axis]);
      (begin, end) = (Mathf.Max(begin, Mathf.Min(one, other)), Mathf.Min(end, Mathf.Max(one, other)));
    }
    return begin <= end ? begin : null;
  }

  /// <summary>Touches whatever is on a line. Returns whether there was something.</summary>
  public bool Touch(Vector3 eye, Vector3 way) {
    if (ThingAt(eye, way) is not { } thing) return false;
    thing.Poke();
    return true;
  }

  /// <summary>Something heavy has fallen on the table: who is close feels it, and who is far away doesn't.</summary>
  /// <param name="place">Where.</param>
  /// <param name="strength">How hard, from 0 to 1.</param>
  internal void Shake(Vector3 place, float strength) {
    const float reach = 7f, highest = 0.06f;
    foreach (var thing in _things) {
      var near = 1f - (thing.GlobalPosition.DistanceTo(place) / reach);
      if (near > 0f) thing.Startle(highest * strength * near);
    }
  }

  private bool AskForNotebook() {
    NotebookTouched?.Invoke();
    return NotebookTouched != null;
  }

  /// <summary>Leaves the notebook open while somebody reads what is in it.</summary>
  public void ShowNotebook(bool open) {
    _isReading = open;
    _notebook?.Show(open);
  }

  private void Say(Color paint) {
    if (_cards == null || !IsVisibleInTree() || GetViewport().GetCamera3D() is not { } camera) return;
    _saying.Say(Sayings.Next(), paint, camera.UnprojectPosition(_cards.GlobalPosition));
  }

  public override void _EnterTree() {
    MySet.Changed += LayOwnThings;
    if (Settings.Instance is { } settings) settings.Changed += LayOwnThings;
  }

  public override void _ExitTree() {
    MySet.Changed -= LayOwnThings;
    if (Settings.Instance is { } settings) settings.Changed -= LayOwnThings;
  }

  public override void _Notification(int what) {
    if (what == NotificationVisibilityChanged && !IsVisibleInTree()) _saying?.Drop();
  }

  // The four sides of the tray, as they are seen from where the player sits. Things go some way along one, from its far
  // end to the near one, and some distance away from the board.

  private float Far => _span - (BoardSpace.TILE_SIZE * 0.5f);
  private Vector3 NearLeft(float along, float away) => new(_span * along, CLOTH, Far + away);
  private Vector3 NearRight(float along, float away) => new(Far + away, CLOTH, _span * along);
  private static readonly float _edge = -BoardSpace.TILE_SIZE * 0.5f;
  private Vector3 FarLeft(float along, float away) => new(_edge - away, CLOTH, _span * along);
  private Vector3 FarRight(float along, float away) => new(_span * along, CLOTH, _edge - away);

  private T Put<T>(T thing, Vector3 place, float yaw = FRONT, float size = 1f) where T : TableThing {
    thing.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)).Scaled(new Vector3(size, size, size)), place);
    _things.Add(thing);
    AddChild(thing, forceReadableName: true);
    return thing;
  }

  private void Put(string model, Vector3 place, float yaw = FRONT, float size = 1f, Color? tint = null, Push push = Push.Rocks, bool rustles = false, float foot = 0f) =>
    Put(new Trinket(_models[model], tint, push, rustles, foot) { Name = model.GetFile() }, place, yaw, size);

  private void LayUsualThings(Occasion occasion) {
    Put(new Savings(_models) { Name = "savings" }, NearRight(0.22f, 1.35f), 20f);
    var (one, other) = (Put(new Die(_models) { Name = "die" }, NearRight(0.52f, 1.05f)), Put(new Die(_models) { Name = "die" }, NearRight(0.60f, 1.62f)));
    (one.Twin, other.Twin) = (other, one);
    _cards = Put(new CardDeck(_models) { Name = "cards" }, NearRight(0.86f, 1.75f), -14f);
    _cards.CardRead += Say;
    _notebook = Put(new Notebook(_models) { Name = "notebook", Asked = AskForNotebook }, NearLeft(0.20f, 1.95f), 16f);
    Put(new Pencil(_models) { Name = "pencil" }, NearLeft(0.20f, 1.02f) + new Vector3(-0.7f, 0f, 0f), 80f);
    Put(MeeplesFor(occasion), NearLeft(0.70f, 1.15f), 0f);
    Put(new Coin(_models) { Name = "coin" }, NearLeft(0.86f, 1.35f), 0f);
    Put(new CompassThing(_models) { Name = "compass" }, FarLeft(0.72f, 1.50f), 60f);
    Put(new Scroll(_models) { Name = "scroll" }, FarRight(0.53f, 1.75f), 8f).Asked += () => MapTouched?.Invoke();
    Put(MeeplesFor(occasion), FarRight(0.86f, 1.25f), 140f);
    _room.Arrange(_span, Put(new Candle(_models, _room) { Name = "candle" }, NearLeft(0.55f, 2.00f), 150f).Position);
  }

  // What the player has chosen ------------------------------------------------------------------------------------------------

  /// <summary>How far from the corners of the board the things there are.</summary>
  private const float ASIDE = 1.55f;
  /// <summary>How high everything leaps when somebody pulls the cloth away.</summary>
  private const float TRICK = 0.07f;
  private static Vector3 TopCorner => new(_edge - ASIDE, CLOTH, _edge - ASIDE);
  private Vector3 LeftCorner => new(_edge - ASIDE, CLOTH, Far + ASIDE);
  private Vector3 RightCorner => new(Far + ASIDE, CLOTH, _edge - ASIDE);

  /// <summary>
  /// Puts on the table what the player likes to have there. Whatever is there already stays as it is; if somebody is watching, the rest
  /// arrives from above.
  /// </summary>
  internal void LayOwnThings() {
    if (_laid.WorldSize == 0) return;
    var (now, before) = ((Look: Settings.Instance?.Look ?? TableLook.Usual, Paint: MySet.Color), _own);
    if (now == before) return;
    _own = now;
    var isNew = before == null;
    T? Swap<T>(TableThing? old, T? thing, Vector3 place, float yaw = FRONT, float size = 1f) where T : TableThing {
      if (old != null) {
        _things.Remove(old);
        RemoveChild(old);
        old.QueueFree();
      }
      if (thing == null) return null;
      Put(thing, place, yaw, size);
      if (!isNew && IsVisibleInTree()) thing.Arrive();
      return thing;
    }
    // Somebody has pulled the cloth away from under everything, and very well.
    if (!isNew && IsVisibleInTree() && (before!.Value.Look.Cloth, before.Value.Look.Weave) != (now.Look.Cloth, now.Look.Weave)) foreach (var thing in _things) thing.Startle(TRICK);
    if (before?.Look.Drink != now.Look.Drink) _drink = Swap(_drink, DrinkFor(_models, now.Look.Drink, _laid.Occasion), FarLeft(0.30f, 1.80f), now.Look.Drink == Drink.Mug ? 200f : FRONT);
    if (before?.Look.Plant != now.Look.Plant || (before?.Paint != now.Paint && now.Look.Plant == Plant.Cactus)) _plant = Swap(_plant, PlantFor(_models, now.Look.Plant, now.Paint), RightCorner, FRONT + 20f, 1.12f);
    if (before?.Look.Cat != now.Look.Cat) _cat = Swap(_cat, CatFor(_models, now.Look.Cat), TopCorner, FRONT, 1.18f);
    if (before?.Paint == now.Paint) return;
    var gramophone = Swap((Gramophone?)_gramophone, new Gramophone(_models, now.Paint) { Name = "gramophone" }, LeftCorner, FRONT + 14f, 1.15f)!;
    gramophone.Asked += () => MusicTouched?.Invoke();
    _gramophone = gramophone;
  }

  internal static TableThing? DrinkFor(ModelLibrary models, Drink drink, Occasion occasion) => drink switch {
    Drink.Nothing => null,
    Drink.Mug => new Mug(models, occasion.HasFlag(Occasion.Winter) ? "occasions/winter_mug" : "table/mug", occasion.HasFlag(Occasion.Halloween) ? "occasions/witch_hat" : null) { Name = "mug" },
    _ => new Refreshment(models, drink) { Name = "drink" },
  };

  internal static TableThing? PlantFor(ModelLibrary models, Plant plant, Color pot) => plant switch {
    Plant.Cactus => new Trinket(models["table/cactus"], pot, foot: 0.24f) { Name = "cactus" },
    Plant.Bonsai => new Trinket(models["table/bonsai"], foot: 0.40f) { Name = "bonsai" },
    _ => null,
  };

  internal static TableThing? CatFor(ModelLibrary models, Cat cat) => cat == Cat.None ? null : new SleepingCat(models, cat) { Name = "cat" };

  private Meeples MeeplesFor(Occasion occasion) =>
    occasion.HasFlag(Occasion.NewYear) ? new Meeples(_models, "occasions/party_hat", _yellow, _purple, _green) { Name = "meeples" } :
    occasion.HasFlag(Occasion.Halloween) ? new Meeples(_models, "occasions/witch_hat") { Name = "meeples" } : new Meeples(_models) { Name = "meeples" };

  /// <summary>The same thing on every corner of the tray.</summary>
  private void DressCorners(string model, bool rustles) {
    var turn = 0;
    foreach (var x in (float[])[_edge - CORNER, Far + CORNER]) foreach (var z in (float[])[_edge - CORNER, Far + CORNER]) Put(model, new Vector3(x, CORNER_TOP, z), 20f + (turn++ * 77f), push: Push.Hops, rustles: rustles);
  }

  private void LayWinter(int presents) {
    var fir = FarRight(0.28f, 2.10f);
    Put(new Fir(_models, _room) { Name = "fir" }, fir);
    foreach (var (isBox, x, z, yaw, size, paper) in _presents[..presents]) {
      TableThing present = isBox ? new Present(_models, paper) { Name = "present" } : new Trinket(_models["occasions/parcel"], push: Push.Hops, rustles: true) { Name = "parcel" };
      Put(present, fir + new Vector3(x, 0f, z), yaw, size);
    }
    Put("occasions/gingerbread", NearLeft(0.66f, 2.60f), push: Push.Rattles, foot: 0.32f);
    Put("occasions/candy_cane", NearRight(0.71f, 1.30f), 100f, push: Push.Spins);
    DressCorners("occasions/holly", rustles: true);
  }

  private void LayNewYear() {
    _clock = Put(new AlarmClock(_models) { Name = "clock" }, FarRight(0.70f, 1.70f));
    Put(new Goblets(_models) { Name = "goblets" }, NearRight(0.38f, 1.90f));
    foreach (var (place, yaw, paint) in ((Vector3, float, Color)[])[(NearRight(0.10f, 1.70f), 70f, _red), (NearLeft(0.93f, 2.10f), 10f, _yellow), (FarLeft(0.52f, 1.50f), 140f, _blue)])
      Put("occasions/streamer", place, yaw, tint: paint, push: Push.Hops, rustles: true);
    foreach (var (place, yaw) in ((Vector3, float)[])[(FarRight(0.70f, 1.75f), 30f), (NearRight(0.38f, 1.90f), 110f), (NearLeft(0.72f, 2.10f), 200f)]) Put("occasions/scraps", place, yaw, push: Push.Stays);
  }

  private void LayHalloween() {
    Put(new Lantern(_models, _room) { Name = "pumpkin" }, FarRight(0.28f, 1.90f));
    Put("occasions/gourd", FarRight(0.28f, 1.55f) + new Vector3(1.02f, 0f, 0f), 60f);
    Put(new Lantern(_models, null) { Name = "small_pumpkin" }, NearLeft(0.66f, 2.60f), 38f, 0.62f);
    foreach (var (x, z, yaw, tint) in ((float, float, float, Color)[])[(0.62f, 0.10f, 30f, _purple), (0.40f, 0.52f, 100f, _orange), (0.86f, -0.32f, 160f, _green)]) Put("occasions/sweet", NearLeft(0.66f, 2.60f) + new Vector3(x, 0f, z), yaw, tint: tint, push: Push.Hops, rustles: true);
    foreach (var (x, z, yaw, tint) in ((float, float, float, Color)[])[(0f, 0f, 70f, _orange), (0.30f, 0.26f, 10f, _purple)]) Put("occasions/sweet", NearRight(0.38f, 1.60f) + new Vector3(x, 0f, z), yaw, tint: tint, push: Push.Hops, rustles: true);
    DressCorners("occasions/spider", rustles: false);
  }

  private void LaySpring() {
    Put("occasions/vase", FarRight(0.28f, 1.95f) + new Vector3(-0.2f, 0f, 0f), size: 1.2f, foot: 0.13f);
    Put("occasions/nest", FarRight(0.28f, 1.60f) + new Vector3(1.10f, 0f, 0f), 20f, 1.15f, push: Push.Hops, rustles: true);
    Put(new Chick(_models) { Name = "chick" }, NearLeft(0.64f, 2.70f), 52f, 1.15f);
    foreach (var (model, x, z, yaw, paint, roll) in ((string, float, float, float, Color, float)[])[
      ("egg_a", 0.66f, -0.18f, 70f, _sky, 0f), ("egg_b", 0.62f, 0.44f, 150f, _pink, 40f), ("egg_c", -0.62f, 0.16f, 15f, _mint, 90f),
    ]) Put(new PaintedEgg(_models["occasions/" + model], paint, roll) { Name = "egg" }, NearLeft(0.64f, 2.70f) + new Vector3(x, 0f, z), yaw);
    foreach (var (model, x, z, yaw, paint, roll) in ((string, float, float, float, Color, float)[])[("egg_b", 0f, 0f, 110f, _purple, 10f), ("egg_a", 0.44f, 0.40f, 20f, _yellow, 60f)])
      Put(new PaintedEgg(_models["occasions/" + model], paint, roll) { Name = "egg" }, NearRight(0.38f, 1.55f) + new Vector3(x, 0f, z), yaw);
    DressCorners("occasions/daisy", rustles: true);
  }
}
