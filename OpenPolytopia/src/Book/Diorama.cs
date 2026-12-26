namespace OpenPolytopia;

using System;
using Common;
using Godot;

/// <summary>
/// A few tiles cut out of a board to be photographed for the rulebook, with the same pieces and the same paint as the real
/// one. The map is written with a letter for each tile: the first row is the farthest, the last letter of the last one the
/// closest.
/// </summary>
internal sealed class Diorama {
  private const float LAND = BoardRenderer.LAND_TOP_Y, WATER = BoardRenderer.WATER_TOP_Y, OCEAN = BoardRenderer.OCEAN_TOP_Y;
  private const float LEDGE = 0.13f, PLAZA = 0.020f, FARM = 0.030f, RAIL = 0.468f;
  private const float PIECE = 0.88f, HERO = 1.02f;

  private static readonly Vector2I[] _sides = [new(0, 1), new(1, 0), new(0, -1), new(-1, 0)];
  private static readonly Vector2I[] _around = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(-1, 1), new(1, -1), new(-1, -1)];
  private static readonly Vector3[] _grove = [new(-0.26f, 1.00f, -0.24f), new(0.20f, 1.06f, -0.29f), new(-0.29f, 0.90f, 0.20f), new(0.17f, 0.96f, 0.14f)];
  /// <summary>Trees that leave the front of the tile to somebody else, and the only two that stay next to a building.</summary>
  private static readonly Vector3[] _backGrove = [new(-0.32f, 0.94f, -0.32f), new(0.08f, 1.00f, -0.36f), new(-0.36f, 0.92f, 0.08f), new(0.36f, 0.66f, -0.24f), new(-0.24f, 0.64f, 0.36f)];
  private static readonly Vector3[] _lots = [new(0.17f, 0.92f, -0.31f), new(-0.31f, 0.92f, 0.17f), new(0.36f, 0.78f, -0.10f), new(-0.10f, 0.78f, 0.36f)];

  private readonly ModelLibrary _models;
  private readonly Node3D _root = new();
  private readonly ModelBatcher _scenery;
  private readonly string[] _map;
  private readonly Func<Vector2I, TribeType> _biome;
  private readonly Color _color;

  /// <param name="models">Where the pieces are.</param>
  /// <param name="biome">Whose land each tile is.</param>
  /// <param name="color">Color of who owns the things on it.</param>
  /// <param name="map">
  /// Space for no tile, <c>.</c> field, <c>f</c> forest, <c>b</c> forest with room in front of the trees, <c>t</c> forest with
  /// room for a building, <c>m</c> mountain, <c>w</c> flooded field, <c>k</c> flooded forest, <c>~</c> water, <c>i</c> ice,
  /// <c>o</c> ocean, <c>?</c> covered.
  /// </param>
  public Diorama(ModelLibrary models, Func<Vector2I, TribeType> biome, Color color, params string[] map) {
    (_models, _biome, _color, _map) = (models, biome, color, map);
    _scenery = new ModelBatcher(_root, GD.Load<Material>("res://assets/materials/paint_scenery.tres"), IsometricCamera.View, new Vector3(-0.3f, -0.8f, -0.5f));
    _scenery.Begin();
    for (var y = 0; y < map.Length; y++) {
      for (var x = 0; x < map[y].Length; x++) LayTile(new Vector2I(x, y));
    }
  }

  public Diorama(ModelLibrary models, TribeType biome, Color color, params string[] map) : this(models, _ => biome, color, map) { }

  /// <summary>Everything together, ready for its picture.</summary>
  public Node3D Finish() {
    // More than enough: nothing here is ever out of the picture.
    _scenery.Commit(new Aabb(new Vector3(-4f, -2f, -4f), new Vector3(16f, 8f, 16f)));
    return _root;
  }

  // Tiles ----------------------------------------------------------------------------------------------------------------

  private char At(Vector2I at) => at.Y < 0 || at.Y >= _map.Length || at.X < 0 || at.X >= _map[at.Y].Length ? ' ' : _map[at.Y][at.X];
  private bool IsSea(Vector2I at) => At(at) is '~' or 'i' or 'o';
  private bool IsLand(Vector2I at) => At(at) is '.' or 'f' or 'b' or 't' or 'm';
  private bool IsWet(Vector2I at) => At(at) is 'w' or 'k';
  private float TopOf(Vector2I at) => At(at) switch { '~' or 'i' or 'w' or 'k' => WATER, 'o' => OCEAN, _ => LAND };
  private Vector3 Top(Vector2I at) => new(at.X, TopOf(at), at.Y);
  private static float Chance(Vector2I at, int salt) => ((Mathf.Sin((at.X * 12.9898f) + (at.Y * 78.233f) + (salt * 37.719f)) * 43758.547f) % 1f + 1f) % 1f;

  private void LayTile(Vector2I at) {
    var ground = GD.Load<Material>("res://assets/materials/paint_ground.tres");
    switch (At(at)) {
      case ' ': return;
      case '?':
        Lay("terrain/fog_" + "abc"[(at.X + (2 * at.Y)) % 3], Top(at), tint: Color.FromHtml("#4A6A80"), material: ground);
        return;
      case '~' or 'i' or 'o':
        LaySea(at);
        if (At(at) == 'i') Lay("terrain/ice", Top(at), at.X * 90f);
        return;
    }
    var biome = _biome(at);
    var color = ((at.X + at.Y) & 1) == 0 ? TechCatalog.BiomeGroundColor(biome).Darkened(0.045f) : TechCatalog.BiomeGroundColor(biome);
    if (IsWet(at)) LayFlood(at, color);
    else Lay("terrain/land_" + "abc"[(at.X + at.Y) % 3], Top(at), at.X * 90f, tint: color, material: ground);
    if (!IsWet(at)) LayBeaches(at, TechCatalog.BiomeShoreColor(biome), ground);
    var file = ModelLibrary.TribeFile(biome);
    if (At(at) == 'm') Lay($"mountains/{file}_a", Top(at), size: 0.95f);
    var trees = At(at) switch { 'f' or 'k' => _grove, 'b' => _backGrove, 't' => _backGrove[..2], _ => [] };
    for (var i = 0; i < trees.Length; i++)
      Stand($"trees/{file}{(i % 3 == 2 ? "_b" : "_a")}", at, new Vector3(trees[i].X, 0f, trees[i].Z), Chance(at, i) * 360f, trees[i].Y * (0.94f + (0.14f * Chance(at, i + 7))));
  }

  private void LayFlood(Vector2I at, Color color) {
    var (dry, sea) = (0, 0);
    for (var i = 0; i < _around.Length; i++) {
      if (IsLand(at + _around[i])) dry |= 1 << i;
      else if (IsSea(at + _around[i])) sea |= 1 << i;
    }
    _scenery.Add(_models["terrain/water"], new Transform3D(Basis.Identity, Top(at)), BoardRenderer.Shallows(color, dry, sea), shadow: false, GD.Load<Material>("res://assets/materials/flood.tres"));
  }

  private void LaySea(Vector2I at) {
    var (coast, shelf) = (0, 0);
    for (var i = 0; i < _around.Length; i++) {
      if (IsLand(at + _around[i])) coast |= 1 << i;
      else if ((IsSea(at + _around[i]) || IsWet(at + _around[i])) && (At(at + _around[i]) == 'o') != (At(at) == 'o')) shelf |= 1 << i;
    }
    _scenery.Add(_models["terrain/water"], new Transform3D(Basis.Identity, Top(at)), new Color(coast / 255f, At(at) == 'o' ? 1f : 0f, At(at) == 'i' ? 1f : 0f, shelf / 255f), shadow: false, GD.Load<Material>("res://assets/materials/water.tres"));
  }

  private void LayBeaches(Vector2I at, Color sand, Material ground) {
    for (var i = 0; i < _sides.Length; i++) {
      var (dir, side) = (_sides[i], _sides[(i + 1) % _sides.Length]);
      if (!IsSea(at + dir) && !IsWet(at + dir)) continue;
      Lay("terrain/shore", new Vector3(at.X, TopOf(at + dir), at.Y), i * 90f, tint: sand, material: ground);
      if ((IsSea(at + side) || IsWet(at + side)) && (IsSea(at + dir + side) || IsWet(at + dir + side))) Lay("terrain/shore_corner", new Vector3(at.X, TopOf(at + dir + side), at.Y), i * 90f, tint: sand, material: ground);
    }
  }

  // Things on them -----------------------------------------------------------------------------------------------------------

  private void Lay(string model, Vector3 place, float yaw = 0f, float size = 1f, Color? tint = null, Material? material = null) {
    var piece = _models[model];
    var basis = new Basis(Vector3.Up, Mathf.DegToRad(yaw)).Scaled(new Vector3(size, size, size));
    _scenery.Add(piece, new Transform3D(basis, place), ModelBatcher.Dye(tint ?? _color, 0.05f + (0.9f * Chance(new Vector2I((int)(place.X * 10f), (int)(place.Z * 10f)), model.Length))), shadow: material == null, material);
  }

  /// <summary>What stands on flooded land stands in the water, with foam around it.</summary>
  private void Stand(string model, Vector2I at, Vector3 spot, float yaw, float size, Color? tint = null) {
    var place = Top(at) + spot - new Vector3(0f, IsWet(at) ? BoardRenderer.WADE * size : 0f, 0f);
    Lay(model, place, yaw, size, tint);
    if (!IsWet(at) || _models[model].Foam is not { } foam) return;
    _scenery.Add(foam, new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(yaw)).Scaled(new Vector3(size, size, size)), place), ModelBatcher.Dye(Colors.White, 0.5f), shadow: false);
  }

  /// <summary>Puts a model on a tile.</summary>
  public Diorama Put(string model, int x, int y, float dx = 0f, float dz = 0f, float yaw = 0f, float size = 0.96f, float up = 0f, Color? tint = null) {
    var at = new Vector2I(x, y);
    Stand(model.Replace("*", ModelLibrary.TribeFile(_biome(at)), StringComparison.Ordinal), at, new Vector3(dx, up, dz), yaw, size, tint);
    return this;
  }

  /// <summary>Blows a bubble around whoever is on a tile.</summary>
  public Diorama Bubble(int x, int y) {
    var bubble = _models["fx/bubble"].Place(_color, material: GD.Load<Material>("res://assets/materials/bubble.tres"), castShadow: false);
    bubble.Position = Top(new Vector2I(x, y));
    _root.AddChild(bubble);
    return this;
  }

  public Diorama Farm(int x, int y) {
    Put("buildings/farm", x, y, size: 1f);
    foreach (var (dx, dz) in ((float, float)[])[(0.21f, -0.21f), (-0.21f, 0.21f), (0.21f, 0.21f), (-0.17f, -0.17f)]) Put("crops/*", x, y, dx, dz, size: 1.05f, up: FARM);
    return this;
  }

  /// <summary>A building that gets larger with what there is to do, or with the years.</summary>
  public Diorama Work(BuildingType type, int x, int y, int level = 3, float dx = 0f, float dz = 0f, float up = 0f, float size = 0.96f) {
    var model = ModelLibrary.BuildingFile(type, level);
    Put(model, x, y, dx, dz, size: size, up: up);
    foreach (var (name, hub) in _models[model].Sockets) {
      if (name.StartsWith("sails", StringComparison.Ordinal))
        Put(ModelLibrary.SailsFor(name, level), x, y, dx + (hub.Origin.X * size), dz + (hub.Origin.Z * size), 45f, size * ModelLibrary.SailSize(hub), up + (hub.Origin.Y * size));
    }
    return this;
  }

  /// <summary>The light of the corner, with a floor in every color.</summary>
  public Diorama Lighthouse(int x, int y, params Color[] finders) {
    var at = new Vector2I(x, y);
    var ground = IsSea(at) ? "terrain/lighthouse_rock" : "terrain/lighthouse_green";
    Lay(ground, Top(at), tint: TechCatalog.BiomeGroundColor(_biome(at)));
    var foot = Top(at) + _models[ground].Sockets["tower"].Origin;
    void Add(string part, Color color) {
      Lay("buildings/lighthouse_" + part, foot, tint: color);
      if (_models["buildings/lighthouse_" + part].Sockets.TryGetValue("next", out var next)) foot += next.Origin;
    }
    Add("foot", UiTheme.Cream);
    foreach (var color in finders) Add("floor", color);
    Add("top", UiTheme.Cream);
    return this;
  }

  public Diorama Ore(int x, int y) => Put("ore/*", x, y, 0.14f, 0.14f, 45f, 1.15f, LEDGE);
  public Diorama Mine(int x, int y) => Put("buildings/mine", x, y, 0.06f, 0.06f, size: 1f);

  /// <summary>Where a unit, or a temple, stands on a mountain, and how thick the ice is.</summary>
  public const float ON_LEDGE = LEDGE, ON_ICE = 0.036f, ON_DECK = 0.166f;

  public Diorama City(int x, int y, int level, bool capital = false, bool wall = false, Color? tint = null) {
    Put("cities/plaza", x, y, size: 1f, tint: tint);
    Put("cities/*_hall", x, y, -0.17f, -0.17f, size: Mathf.Min(0.90f + (level * 0.045f), 1.16f), up: PLAZA, tint: tint);
    for (var i = 0; i < Math.Min(level, _lots.Length); i++) Put("cities/*_house", x, y, _lots[i].X, _lots[i].Z, size: _lots[i].Y, up: PLAZA, tint: tint);
    if (wall) Put("cities/wall", x, y, size: 1f, tint: tint);
    if (!capital) return this;
    Put("cities/capital_pole", x, y, Crests.BESIDE_THE_HALL.X, Crests.BESIDE_THE_HALL.Z, size: 1f, up: PLAZA, tint: tint);
    var place = new Transform3D(Basis.Identity, Top(new Vector2I(x, y)) + Crests.BESIDE_THE_HALL + new Vector3(0f, PLAZA, 0f)) * Crests.On(_models["cities/capital_pole"].Sockets["crest"]);
    // The reader's own crest is over their own capital.
    var kit = tint == null ? MySet.Kit : default;
    foreach (var (model, paint) in Crests.PartsOf(kit, tint ?? _color)) _scenery.Add(_models[model], place, ModelBatcher.Dye(paint, 0.5f), material: _models.SceneryOf(Crests.StandOf(kit)));
    return this;
  }

  /// <summary>A road, or a bridge, from the middle of a tile towards its neighbors.</summary>
  public Diorama Road(int x, int y, params (int X, int Y)[] towards) => Road(new Vector2I(x, y), isPaved: false, towards);

  /// <summary>One that carries the goods of a city to the capital.</summary>
  public Diorama Highway(int x, int y, params (int X, int Y)[] towards) => Road(new Vector2I(x, y), isPaved: true, towards);

  private Diorama Road(Vector2I at, bool isPaved, (int X, int Y)[] towards) {
    var (arm, hub) = IsSea(at) ? ("terrain/way_bridge", "terrain/way_bridge_hub") : ("terrain/way_arm", "terrain/way_hub");
    var (finish, ground) = (isPaved ? "_paved" : "", TechCatalog.BiomeGroundColor(_biome(at)));
    Lay(hub + finish, Top(at), tint: ground);
    foreach (var (dx, dy) in towards) Lay((dx != 0 && dy != 0 ? arm + "_diagonal" : arm) + finish, Top(at), Mathf.RadToDeg(Mathf.Atan2(dx, dy)), tint: ground);
    return this;
  }

  /// <summary>The rail and the posts around the land of somebody.</summary>
  public Diorama Border(Color? tint = null, params (int X, int Y)[] land) {
    bool Mine(Vector2I at) => Array.IndexOf(land, (at.X, at.Y)) >= 0;
    foreach (var (x, y) in land) {
      var at = new Vector2I(x, y);
      for (var i = 0; i < _sides.Length; i++) {
        var (dir, side) = (_sides[i], _sides[(i + 1) % _sides.Length]);
        var (edge, next) = (!Mine(at + dir), !Mine(at + side));
        if (edge) Lay(IsSea(at) ? "terrain/border_buoys" : "terrain/border", Top(at), i * 90f, tint: tint);
        if ((edge && next) || (!edge && !next && !Mine(at + dir + side)))
          Lay(IsSea(at) ? "terrain/border_buoy" : "terrain/border_post", Top(at) + new Vector3((dir.X + side.X) * RAIL, 0f, (dir.Y + side.Y) * RAIL), tint: tint);
      }
    }
    return this;
  }

  /// <summary>A piece, turned like on a real board: 0 looks at the bottom left of the picture, 90 at the bottom right.</summary>
  public Diorama Unit(TroopType type, int x, int y, float yaw, TribeType? tribe = null, Color? tint = null, float dx = 0f, float dz = 0f, float up = 0f, float size = PIECE) =>
    Stand(_models.PlaceUnit(type, tribe ?? _biome(new Vector2I(x, y)), tint ?? _color), x, y, yaw, dx, dz, up, size);

  /// <summary>The piece that the picture is about: all of them are about as tall, as if the camera had gone closer to the small ones.</summary>
  public Diorama Hero(TroopType type, int x, int y, float yaw, float dx = 0f, float dz = 0f, float up = 0f) {
    var tribe = _biome(new Vector2I(x, y));
    return Unit(type, x, y, yaw, tribe, dx: dx, dz: dz, up: up, size: Mathf.Clamp(HERO / _models.UnitHeight(type, tribe), PIECE, PIECE * 1.6f));
  }

  /// <summary>Somebody who is no unit, as the explorer.</summary>
  public Diorama Figure(string model, int x, int y, float yaw, TribeType? tribe = null, float dx = 0f, float dz = 0f, float up = 0f) =>
    Stand(_models.PlaceFigure(model, tribe ?? _biome(new Vector2I(x, y)), _color), x, y, yaw, dx, dz, up, PIECE);

  private Diorama Stand(Node3D figure, int x, int y, float yaw, float dx, float dz, float up, float size) {
    figure.Position = Top(new Vector2I(x, y)) + new Vector3(dx, up, dz);
    figure.RotationDegrees = new Vector3(0f, yaw, 0f);
    figure.Scale = new Vector3(size, size, size);
    _root.AddChild(figure);
    return this;
  }

  /// <summary>What is left of a unit that stands there, of all the health that it could have.</summary>
  public Diorama Dial(TroopType type, int x, int y, uint health, uint of, float dx = 0f, float dz = 0f) {
    var band = BoardRenderer.MakeDial(_models, type, of, (float)health / of).Node;
    band.Position = Top(new Vector2I(x, y)) + new Vector3(dx, 0f, dz);
    _root.AddChild(band);
    return this;
  }

  /// <summary>One of the signs that the board puts on the ground: where to go, who to attack.</summary>
  public Diorama Mark(string marker, int x, int y, Color color) {
    var mark = _models["markers/" + marker].Place(color, material: GD.Load<Material>("res://assets/materials/marker_still.tres"), castShadow: false);
    mark.Position = Top(new Vector2I(x, y)) + new Vector3(0f, 0.012f, 0f);
    _root.AddChild(mark);
    return this;
  }
}
