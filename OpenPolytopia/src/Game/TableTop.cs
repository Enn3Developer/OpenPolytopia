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
  private float _span;
  private AlarmClock? _clock;

  public TableTop() { }

  internal TableTop(ModelLibrary models, RoomLight room) {
    (_models, _room) = (models, room);
    SetProcess(false);
  }

  /// <summary>Puts everything around a board, always at the same distance from the tray. Nothing happens if it's already there.</summary>
  public void Lay(uint worldSize) {
    var today = TableClock.Now;
    var now = (worldSize, Occasions.On(today), Occasions.Presents(today));
    if (now == _laid) return;
    (_laid, _span) = (now, worldSize * BoardRenderer.TILE_SIZE);
    foreach (var thing in _things) {
      RemoveChild(thing);
      thing.QueueFree();
    }
    _things.Clear();
    _clock = null;

    LayUsualThings(now.Item2);
    if (now.Item2.HasFlag(Occasion.Winter)) LayWinter(now.Item3);
    if (now.Item2.HasFlag(Occasion.NewYear)) LayNewYear();
    if (now.Item2.HasFlag(Occasion.Halloween)) LayHalloween();
    if (now.Item2.HasFlag(Occasion.Spring)) LaySpring();
  }

  /// <summary>Has a look at the clock and at the calendar: whoever plays until after midnight finds another table.</summary>
  public void Refresh() {
    if (_laid.WorldSize > 0) Lay(_laid.WorldSize);
    _clock?.Tell(TableClock.Now);
  }

  // The four sides of the tray, as they are seen from where the player sits. Things go some way along one, from its far
  // end to the near one, and some distance away from the board.

  private float Far => _span - (BoardRenderer.TILE_SIZE * 0.5f);
  private Vector3 NearLeft(float along, float away) => new(_span * along, CLOTH, Far + away);
  private Vector3 NearRight(float along, float away) => new(Far + away, CLOTH, _span * along);
  private static readonly float _edge = -BoardRenderer.TILE_SIZE * 0.5f;
  private Vector3 FarLeft(float along, float away) => new(_edge - away, CLOTH, _span * along);
  private Vector3 FarRight(float along, float away) => new(_span * along, CLOTH, _edge - away);

  private T Put<T>(T thing, Vector3 place, float yaw = FRONT, float size = 1f) where T : TableThing {
    thing.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)).Scaled(new Vector3(size, size, size)), place);
    _things.Add(thing);
    AddChild(thing, forceReadableName: true);
    return thing;
  }

  private Trinket Put(string model, Vector3 place, float yaw = FRONT, float size = 1f, Color? tint = null) => Put(new Trinket(_models[model], tint) { Name = model.GetFile() }, place, yaw, size);

  private void LayUsualThings(Occasion occasion) {
    Put("table/coins", NearRight(0.22f, 1.35f), 20f);
    Put("table/die", NearRight(0.52f, 1.05f), 34f);
    Put("table/die", NearRight(0.60f, 1.62f), 71f);
    Put("table/cards", NearRight(0.86f, 1.75f), -14f);
    Put("table/notebook", NearLeft(0.20f, 1.95f), 16f);
    Put("table/pencil", NearLeft(0.20f, 1.02f) + new Vector3(-0.7f, 0f, 0f), 80f);
    Put(MeeplesFor(occasion), NearLeft(0.70f, 1.15f), 0f);
    Put("table/coin", NearLeft(0.86f, 1.35f), 0f);
    Put(occasion.HasFlag(Occasion.Winter) ? "occasions/winter_mug" : "table/mug", FarLeft(0.30f, 1.80f), 200f);
    Put("table/compass", FarLeft(0.72f, 1.50f), 60f);
    Put("table/scroll", FarRight(0.53f, 1.75f), 8f);
    Put(MeeplesFor(occasion), FarRight(0.86f, 1.25f), 140f);
    _room.Arrange(_span, Put(new Candle(_models, _room) { Name = "candle" }, NearLeft(0.55f, 2.00f), 150f).Position);
  }

  private Meeples MeeplesFor(Occasion occasion) =>
    occasion.HasFlag(Occasion.NewYear) ? new Meeples(_models, "occasions/party_hat", _yellow, _purple, _green) { Name = "meeples" } :
    occasion.HasFlag(Occasion.Halloween) ? new Meeples(_models, "occasions/witch_hat") { Name = "meeples" } : new Meeples(_models) { Name = "meeples" };

  /// <summary>The same thing on every corner of the tray.</summary>
  private void DressCorners(string model) {
    var turn = 0;
    foreach (var x in (float[])[_edge - CORNER, Far + CORNER]) foreach (var z in (float[])[_edge - CORNER, Far + CORNER]) Put(model, new Vector3(x, CORNER_TOP, z), 20f + (turn++ * 77f));
  }

  private void LayWinter(int presents) {
    var fir = FarRight(0.28f, 2.10f);
    Put("occasions/fir", fir);
    foreach (var (isBox, x, z, yaw, size, paper) in _presents[..presents]) {
      TableThing present = isBox ? new Present(_models, paper) { Name = "present" } : new Trinket(_models["occasions/parcel"]) { Name = "parcel" };
      Put(present, fir + new Vector3(x, 0f, z), yaw, size);
    }
    Put("occasions/gingerbread", NearLeft(0.66f, 2.60f));
    Put("occasions/candy_cane", NearRight(0.71f, 1.30f), 100f);
    DressCorners("occasions/holly");
  }

  private void LayNewYear() {
    _clock = Put(new AlarmClock(_models) { Name = "clock" }, FarRight(0.70f, 1.70f));
    Put("occasions/goblets", NearRight(0.38f, 1.90f));
    Put("occasions/streamer", NearRight(0.10f, 1.70f), 70f, tint: _red);
    Put("occasions/streamer", NearLeft(0.93f, 2.10f), 10f, tint: _yellow);
    Put("occasions/streamer", FarLeft(0.52f, 1.50f), 140f, tint: _blue);
    Put("occasions/scraps", FarRight(0.70f, 1.75f), 30f);
    Put("occasions/scraps", NearRight(0.38f, 1.90f), 110f);
    Put("occasions/scraps", NearLeft(0.72f, 2.10f), 200f);
  }

  private void LayHalloween() {
    Put(new Lantern(_models, _room) { Name = "pumpkin" }, FarRight(0.28f, 1.90f));
    Put("occasions/gourd", FarRight(0.28f, 1.55f) + new Vector3(1.02f, 0f, 0f), 60f);
    Put(new Lantern(_models, null) { Name = "small_pumpkin" }, NearLeft(0.66f, 2.60f), 38f, 0.62f);
    foreach (var (x, z, yaw, tint) in ((float, float, float, Color)[])[(0.62f, 0.10f, 30f, _purple), (0.40f, 0.52f, 100f, _orange), (0.86f, -0.32f, 160f, _green)]) Put("occasions/sweet", NearLeft(0.66f, 2.60f) + new Vector3(x, 0f, z), yaw, tint: tint);
    foreach (var (x, z, yaw, tint) in ((float, float, float, Color)[])[(0f, 0f, 70f, _orange), (0.30f, 0.26f, 10f, _purple)]) Put("occasions/sweet", NearRight(0.38f, 1.60f) + new Vector3(x, 0f, z), yaw, tint: tint);
    DressCorners("occasions/spider");
  }

  private void LaySpring() {
    Put("occasions/vase", FarRight(0.28f, 1.95f) + new Vector3(-0.2f, 0f, 0f), size: 1.2f);
    Put("occasions/nest", FarRight(0.28f, 1.60f) + new Vector3(1.10f, 0f, 0f), 20f, 1.15f);
    Put("occasions/chick", NearLeft(0.64f, 2.70f), 52f, 1.15f);
    foreach (var (model, x, z, yaw, paint, roll) in ((string, float, float, float, Color, float)[])[
      ("egg_a", 0.66f, -0.18f, 70f, _sky, 0f), ("egg_b", 0.62f, 0.44f, 150f, _pink, 40f), ("egg_c", -0.62f, 0.16f, 15f, _mint, 90f),
    ]) Put(new PaintedEgg(_models["occasions/" + model], paint, roll) { Name = "egg" }, NearLeft(0.64f, 2.70f) + new Vector3(x, 0f, z), yaw);
    foreach (var (model, x, z, yaw, paint, roll) in ((string, float, float, float, Color, float)[])[("egg_b", 0f, 0f, 110f, _purple, 10f), ("egg_a", 0.44f, 0.40f, 20f, _yellow, 60f)])
      Put(new PaintedEgg(_models["occasions/" + model], paint, roll) { Name = "egg" }, NearRight(0.38f, 1.55f) + new Vector3(x, 0f, z), yaw);
    DressCorners("occasions/daisy");
  }
}
