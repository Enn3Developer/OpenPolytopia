namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using Godot;
using OpenPolytopia.Common;

/// <summary>One mesh inside a model file and its place relative to the origin of the model.</summary>
public readonly record struct ModelPart(Mesh Mesh, Transform3D Transform);

/// <summary>A model file from <c>assets/models</c>, ready to be placed on the board.</summary>
public sealed class PieceModel {
  private static readonly StringName _tint = "tint";
  private static readonly StringName _spent = "spent";
  private static readonly StringName _stand = "stand";

  public required string Name { get; init; }
  public required ModelPart[] Parts { get; init; }

  /// <summary>Empty nodes called <c>socket_something</c> inside the file: places where other models attach.</summary>
  public required IReadOnlyDictionary<string, Transform3D> Sockets { get; init; }

  /// <summary>What goes around it when it stands in the water: a mesh called <c>foam</c> inside the file.</summary>
  public PieceModel? Foam { get; init; }

  /// <summary>Highest point above the origin.</summary>
  public required float Height { get; init; }

  private float? _footprint;
  /// <summary>
  /// How wide it is where it touches the ground, or the water: the radius of a round stand, and something in between for what is
  /// longer than wide. What only hovers over it counts as a whole.
  /// </summary>
  public float Footprint => _footprint ??= Measure(FEET) is > SMALLEST_FOOT and var feet ? feet : Measure(float.PositiveInfinity) * HOVERING;

  private Aabb? _box;
  /// <summary>The box around all of it.</summary>
  public Aabb Box => _box ??= Parts.Select(part => part.Transform * part.Mesh.GetAabb()).Aggregate((one, other) => one.Merge(other));

  /// <summary>How low feet are, and how small: the tip of a tail that hangs down isn't one.</summary>
  private const float FEET = 0.075f, SMALLEST_FOOT = 0.05f, HOVERING = 0.75f;

  private float Measure(float below) {
    var (wide, length) = (0f, 0f);
    foreach (var part in Parts) {
      for (var surface = 0; surface < part.Mesh.GetSurfaceCount(); surface++) {
        foreach (var vertex in part.Mesh.SurfaceGetArrays(surface)[(int)Mesh.ArrayType.Vertex].AsVector3Array()) {
          var at = part.Transform * vertex;
          if (at.Y < below) (wide, length) = (Mathf.Max(wide, Mathf.Abs(at.X)), Mathf.Max(length, Mathf.Abs(at.Z)));
        }
      }
    }
    return Mathf.Sqrt(wide * length);
  }

  /// <summary>Creates a stand-alone copy, painted with the given player or biome color.</summary>
  /// <param name="tint">The paint.</param>
  /// <param name="spent">Whether it has nothing left to do in this turn.</param>
  /// <param name="material">Instead of the usual finish.</param>
  /// <param name="castShadow">Whether it casts a shadow.</param>
  /// <param name="stand">The wood that it stands on, if somebody has chosen another one.</param>
  public Node3D Place(Color tint, bool spent = false, Material? material = null, bool castShadow = true, Color? stand = null) {
    var root = new Node3D();
    foreach (var part in Parts) {
      var mesh = new MeshInstance3D {
        Mesh = part.Mesh,
        Transform = part.Transform,
        MaterialOverride = material,
        CastShadow = castShadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
      };
      mesh.SetInstanceShaderParameter(_tint, tint);
      if (spent) mesh.SetInstanceShaderParameter(_spent, 1f);
      if (stand is { } wood) mesh.SetInstanceShaderParameter(_stand, wood);
      root.AddChild(mesh);
    }
    return root;
  }
}

/// <summary>Loads models by name (<c>units/warrior</c>, <c>terrain/land_a</c>…) and keeps them at hand.</summary>
public sealed class ModelLibrary {
  private const string ROOT = "res://assets/models/";
  private const string SOCKET = "socket_";
  private const string FOAM = "foam";
  private const string UNITS = "units/";

  private static readonly Dictionary<TroopType, string> _unitFiles = Enum.GetValues<TroopType>().ToDictionary(t => t, t => "units/" + SnakeCase(t.ToString()));
  /// <summary>Which bodies a special edition has of its own: asked once for each.</summary>
  private static readonly Dictionary<(string Body, TribeType Tribe), string> _ownBodies = [];
  private static readonly Dictionary<TribeType, string> _tribeFiles = Enum.GetValues<TribeType>().ToDictionary(t => t, t => t.ToString().ToLowerInvariant());

  private const string SCENERY = "res://assets/materials/paint_scenery.tres";
  private static readonly StringName _wood = "wood";

  private readonly Dictionary<string, PieceModel> _models = [];
  private readonly Dictionary<Color, Material> _woods = [];

  public PieceModel this[string name] {
    get {
      if (!_models.TryGetValue(name, out var model)) _models[name] = model = Load(name);
      return model;
    }
  }

  public void Clear() {
    _models.Clear();
    _woods.Clear();
  }

  /// <summary>The paint of the scenery for something with a rim of another wood. Null when it's walnut, like everything else.</summary>
  public Material? SceneryOf(Color? wood) {
    if (wood is not { } color) return null;
    if (_woods.TryGetValue(color, out var paint)) return paint;
    var (other, linear) = ((ShaderMaterial)GD.Load<ShaderMaterial>(SCENERY).Duplicate(), color.SrgbToLinear());
    other.SetShaderParameter(_wood, new Vector3(linear.R, linear.G, linear.B));
    return _woods[color] = other;
  }

  /// <summary>File name used by everything that comes in one version per tribe.</summary>
  public static string TribeFile(TribeType tribe) => _tribeFiles.GetValueOrDefault(tribe, "imperius");

  /// <summary>File of a building; the ones that come in several sizes or pieces have more than one.</summary>
  /// <param name="type">What it is.</param>
  /// <param name="level">How large a workshop is: there is a model for every level.</param>
  public static string BuildingFile(BuildingType type, int level = 1) => type switch {
    BuildingType.Temple => "buildings/field_temple",
    BuildingType.Sawmill or BuildingType.Windmill or BuildingType.Forge or BuildingType.Market or BuildingType.Sanctuary or BuildingType.Clathrus =>
      $"buildings/{SnakeCase(type.ToString())}_{ClampWork(level)}",
    BuildingType.IceBank => $"buildings/ice_bank_{Math.Clamp(level, 1, BANK_SIZES)}",
    _ => "buildings/" + SnakeCase(type.ToString()),
  };

  /// <summary>The largest workshops have work from all sides.</summary>
  public const int WORK_LEVELS = 8;
  /// <summary>How many sizes there are of an ice bank, and which one it has at a level.</summary>
  private const int BANK_SIZES = 5;
  public static int BankSize(int level) => level switch { < 2 => 1, < 4 => 2, < 7 => 3, < 11 => 4, _ => 5 };
  /// <summary>Temples are as large as they get after some years.</summary>
  public const int TEMPLE_LEVELS = 5;
  public static int ClampWork(int level) => Math.Clamp(level, 1, WORK_LEVELS);

  /// <summary>The sails that go on a hub, and how large they are: a large mill has sails of its own, and not only the same ones blown up.</summary>
  public static string SailsFor(string hub, int level) => hub == "sails" && level >= 5 ? "buildings/windmill_sails_big" : "buildings/windmill_sails";
  public static float SailSize(Transform3D hub) => hub.Basis.X.Length();

  public static string UnitFile(TroopType type, Edition edition = default) => BodyFile(_unitFiles.GetValueOrDefault(type, "units/warrior"), edition);

  /// <summary>
  /// A body the way an edition has it, for example <c>units/explorer</c>. A special one has bodies for everybody its tribe can have. Whoever has been
  /// talked into changing sides stays who they were, under another head.
  /// </summary>
  public static string BodyFile(string body, Edition edition) {
    if (!edition.IsSpecial) return body;
    if (_ownBodies.TryGetValue((body, edition.Tribe), out var file)) return file;
    file = body.Insert(UNITS.Length, edition.File + "/");
    return _ownBodies[(body, edition.Tribe)] = ResourceLoader.Exists($"{ROOT}{file}.glb") ? file : body;
  }

  /// <summary>Ships and sea creatures: they float on the water and leave a wake.</summary>
  public static bool IsNavalUnit(TroopType type) => type is
    TroopType.Raft or TroopType.Scout or TroopType.Rammer or TroopType.Bomber or TroopType.Juggernaut or TroopType.Dinghy or
    TroopType.Pirate or TroopType.Raychi or TroopType.Shark or TroopType.Jelly or TroopType.Puffer or TroopType.LivingIsland;

  public static bool IsFlyingUnit(TroopType type) =>
    type is TroopType.Phychi or TroopType.Moth or TroopType.BabyDragon or TroopType.FireDragon;

  /// <summary>Units that enemies can't see from afar.</summary>
  public static bool IsStealthyUnit(TroopType type) => type is TroopType.Cloak or TroopType.Dinghy or TroopType.Scuba;

  /// <summary>Pieces that are longer than wide look better from the side than from the front.</summary>
  public static bool IsLongUnit(TroopType type) => type is not (TroopType.Jelly or TroopType.Puffer) && (IsNavalUnit(type) || type is
    TroopType.Rider or TroopType.Knight or TroopType.Catapult or TroopType.BattleSled or TroopType.IceFortress or
    TroopType.Hexapod or TroopType.Doomux or TroopType.Centipede or TroopType.Polytaur or TroopType.Exida or
    TroopType.Kiton or TroopType.Larva or TroopType.BabyDragon or TroopType.FireDragon);

  /// <summary>Builds the complete figurine: the body of the unit wearing the head of its tribe.</summary>
  public Node3D PlaceUnit(TroopType type, Edition edition, Color color, bool spent = false, Material? material = null, Color? stand = null) =>
    PlaceFigure(UnitFile(type), edition, color, spent, material, stand);

  /// <summary>The same for a body that belongs to no unit, for example <c>units/explorer</c>.</summary>
  public Node3D PlaceFigure(string name, Edition edition, Color color, bool spent = false, Material? material = null, Color? stand = null) {
    var body = this[BodyFile(name, edition)];
    var figure = body.Place(color, spent, material, stand: stand);
    if (body.Sockets.TryGetValue("head", out var neck)) {
      var head = this["heads/" + edition.File].Place(color, spent, material);
      head.Transform = neck;
      figure.AddChild(head);
    }
    return figure;
  }

  /// <summary>How big whatever goes around a piece has to be, compared with a warrior: what lies around it must neither cut it nor be somewhere else.</summary>
  public float RingSize(TroopType type, Edition edition = default) => Mathf.Clamp(this[UnitFile(type, edition)].Footprint / this[UnitFile(TroopType.Warrior)].Footprint, SMALLEST_RING, BIGGEST_RING);

  private const float SMALLEST_RING = 0.92f, BIGGEST_RING = 1.55f;

  /// <summary>Height of the complete figurine above its stand.</summary>
  public float UnitHeight(TroopType type, Edition edition) {
    var body = this[UnitFile(type, edition)];
    if (!body.Sockets.TryGetValue("head", out var neck)) return body.Height;
    return Mathf.Max(body.Height, neck.Origin.Y + (this["heads/" + edition.File].Height * neck.Basis.Scale.Y));
  }

  private static PieceModel Load(string name) {
    var path = ROOT + name + ".glb";
    var (parts, foam) = (new List<ModelPart>(), new List<ModelPart>());
    var sockets = new Dictionary<string, Transform3D>();
    if (ResourceLoader.Load<PackedScene>(path) is { } scene) {
      var root = scene.Instantiate<Node>();
      Collect(root, Transform3D.Identity);
      root.Free();
    }
    else {
      GD.PushError($"Model not found: {path}");
    }

    var height = 0f;
    foreach (var part in parts) height = Mathf.Max(height, (part.Transform * part.Mesh.GetAabb()).End.Y);
    return new PieceModel {
      Name = name, Parts = [.. parts], Sockets = sockets, Height = height,
      Foam = foam.Count == 0 ? null : new PieceModel { Name = name + "/" + FOAM, Parts = [.. foam], Sockets = new Dictionary<string, Transform3D>(), Height = 0f },
    };

    void Collect(Node node, Transform3D parent) {
      var at = node is Node3D spatial ? parent * spatial.Transform : parent;
      var nodeName = node.Name.ToString();
      if (node is MeshInstance3D { Mesh: { } mesh }) (nodeName == FOAM ? foam : parts).Add(new ModelPart(mesh, at));
      if (nodeName.StartsWith(SOCKET, StringComparison.Ordinal)) sockets[nodeName[SOCKET.Length..]] = at;
      foreach (var child in node.GetChildren()) Collect(child, at);
    }
  }

  internal static string SnakeCase(string name) {
    var text = new StringBuilder();
    foreach (var c in name) {
      if (char.IsUpper(c) && text.Length > 0) text.Append('_');
      text.Append(char.ToLowerInvariant(c));
    }
    return text.ToString();
  }
}

/// <summary>
/// Draws many copies of the same models with a single <see cref="MultiMesh"/> each. Only the copies that are on screen, or
/// that cast their shadow there, are handed to the graphics card: on a big board most of them are somewhere else.
/// </summary>
/// <param name="root">Where the copies go.</param>
/// <param name="paint">What they are painted with, unless they ask for something else.</param>
/// <param name="view">Which way the camera is turned.</param>
/// <param name="light">Which way the light that casts the shadows goes.</param>
internal sealed class ModelBatcher(Node3D root, Material paint, Basis view, Vector3 light) {
  private const int FLOATS = 16;
  private const int FIRST_CAPACITY = 24;
  /// <summary>Lower than anything a shadow can fall on.</summary>
  private const float FLOOR = -0.5f;
  /// <summary>Wind and wheels take the copies a little out of their place.</summary>
  internal const float SWAY = 0.08f;
  /// <summary>Room left around the screen, compared with its height: the camera can move that far before anything has to be picked again.</summary>
  private const float MARGIN = 0.12f;
  /// <summary>How much more than needed can be kept while the camera gets closer.</summary>
  private const float WASTE = 1.7f;

  private readonly record struct Extent(float Left, float Bottom, float Right, float Top);

  private sealed class Batch {
    public required MultiMeshInstance3D Node { get; init; }
    public required MultiMesh Pieces { get; init; }
    /// <summary>The middle of the mesh, and how far from there its farthest corner is.</summary>
    public required Vector3 Middle { get; init; }
    public required float Radius { get; init; }
    public float[] Data = new float[FIRST_CAPACITY * FLOATS];
    /// <summary>The part of the screen that each copy takes up, shadow included.</summary>
    public Extent[] Places = new Extent[FIRST_CAPACITY];
    public int Count;
    /// <summary>What the graphics card has now.</summary>
    public float[] Shown = [];
    public int ShownCount;
    public Aabb Bounds;
  }

  private readonly Dictionary<(Mesh Mesh, Material Material, bool Shadow), Batch> _batches = [];
  /// <summary>How far across the screen a shadow falls from every unit of height.</summary>
  private Vector2 _fall = OnScreen(view, light / -light.Y);
  private float[] _picked = [];
  private Rect2? _area;
  private Aabb _bounds;

  /// <summary>Every single copy that there is, whether it's on screen or not.</summary>
  internal IEnumerable<(Mesh Mesh, Material Material, bool HasShadow, float[] Data)> Copies => _batches.SelectMany(batch =>
    Enumerable.Range(0, batch.Value.Count).Select(copy => (batch.Key.Mesh, batch.Key.Material, batch.Key.Shadow, batch.Value.Data[(copy * FLOATS)..((copy + 1) * FLOATS)])));

  /// <summary>A point of the board in the plane of the camera, where up is up on the screen.</summary>
  public static Vector2 OnScreen(Basis view, Vector3 place) => new(view.X.Dot(place), view.Y.Dot(place));

  /// <summary>Which way the light goes from now on. It counts for what is added after this.</summary>
  public void TurnLight(Vector3 light) => _fall = OnScreen(view, light / -light.Y);

  public void Begin() {
    foreach (var batch in _batches.Values) batch.Count = 0;
  }

  /// <summary>Custom data for the paint shader: linear tint plus a seed (0-1] that varies grain and shade.</summary>
  public static Color Dye(Color tint, float seed) {
    var linear = tint.SrgbToLinear();
    return new Color(linear.R, linear.G, linear.B, Mathf.Max(seed, 0.001f));
  }

  /// <param name="model">What to copy.</param>
  /// <param name="at">Where.</param>
  /// <param name="custom">See <see cref="Dye"/>.</param>
  /// <param name="shadow">Whether it casts a shadow.</param>
  /// <param name="material">Instead of the usual paint.</param>
  /// <param name="roam">How far from its place its material can take it.</param>
  // Called thousands of times whenever anything changes: worth compiling well from the first time.
  [MethodImpl(MethodImplOptions.AggressiveOptimization)]
  public void Add(PieceModel model, Transform3D at, Color custom, bool shadow = true, Material? material = null, float roam = SWAY) {
    material ??= paint;
    foreach (var part in model.Parts) {
      var key = (part.Mesh, material, shadow);
      if (!_batches.TryGetValue(key, out var batch)) _batches[key] = batch = CreateBatch(part.Mesh, material, shadow);

      if (batch.Count == batch.Places.Length) {
        Array.Resize(ref batch.Places, batch.Count * 2);
        Array.Resize(ref batch.Data, batch.Data.Length * 2);
      }
      var place = at * part.Transform;
      var (x, y, z, o) = (place.Basis.X, place.Basis.Y, place.Basis.Z, place.Origin);
      var row = batch.Data.AsSpan(batch.Count * FLOATS, FLOATS);
      (row[0], row[1], row[2], row[3]) = (x.X, y.X, z.X, o.X);
      (row[4], row[5], row[6], row[7]) = (x.Y, y.Y, z.Y, o.Y);
      (row[8], row[9], row[10], row[11]) = (x.Z, y.Z, z.Z, o.Z);
      (row[12], row[13], row[14], row[15]) = (custom.R, custom.G, custom.B, custom.A);

      var size = Mathf.Sqrt(Mathf.Max(x.LengthSquared(), Mathf.Max(y.LengthSquared(), z.LengthSquared())));
      var (middle, radius) = (place * batch.Middle, (batch.Radius * size) + roam);
      var (across, up) = (view.X.Dot(middle), view.Y.Dot(middle));
      var drop = shadow ? _fall * (middle.Y + radius - FLOOR) : Vector2.Zero;
      batch.Places[batch.Count++] = new Extent(
        across - radius + Mathf.Min(drop.X, 0f), up - radius + Mathf.Min(drop.Y, 0f), across + radius + Mathf.Max(drop.X, 0f), up + radius + Mathf.Max(drop.Y, 0f));
    }
  }

  /// <param name="bounds">Everything that has been added is in there.</param>
  public void Commit(Aabb bounds) {
    _bounds = bounds;
    foreach (var batch in _batches.Values) Show(batch);
  }

  /// <summary>Tells which part of the plane of the camera is on screen; null for all of it.</summary>
  public void ShowOnly(Rect2? screen) {
    if (screen is { } seen) {
      var wanted = seen.Grow(seen.Size.Y * MARGIN);
      if (_area is { } area && area.Encloses(seen) && area.Area < wanted.Area * WASTE) return;
      _area = wanted;
    }
    else if (_area == null) {
      return;
    }
    else {
      _area = null;
    }
    foreach (var batch in _batches.Values) Show(batch);
  }

  /// <summary>Hands over the copies that can be seen, unless they are the ones that the graphics card already has.</summary>
  private void Show(Batch batch) {
    var picked = Pick(batch);
    var count = picked.Length / FLOATS;
    if (count == batch.ShownCount && picked.SequenceEqual(batch.Shown.AsSpan(0, picked.Length))) return;

    if (count > 0) {
      if (batch.Shown.Length != batch.Data.Length) {
        batch.Shown = new float[batch.Data.Length];
        batch.Pieces.InstanceCount = batch.Data.Length / FLOATS;
      }
      picked.CopyTo(batch.Shown);
      // Without this, the engine would go through all the copies to find out where they are.
      if (batch.Bounds != _bounds) batch.Pieces.CustomAabb = batch.Bounds = _bounds;
      batch.Pieces.Buffer = batch.Shown;
    }
    if (count != batch.ShownCount) batch.Pieces.VisibleInstanceCount = count;
    if (count > 0 != batch.ShownCount > 0) batch.Node.Visible = count > 0;
    batch.ShownCount = count;
  }

  [MethodImpl(MethodImplOptions.AggressiveOptimization)]
  private ReadOnlySpan<float> Pick(Batch batch) {
    var data = batch.Data.AsSpan(0, batch.Count * FLOATS);
    if (_area is not { } area) return data;
    if (_picked.Length < data.Length) _picked = new float[batch.Data.Length];
    var (low, high, length) = (area.Position, area.End, 0);
    for (var i = 0; i < batch.Count; i++) {
      ref readonly var place = ref batch.Places[i];
      if (place.Left > high.X || place.Right < low.X || place.Bottom > high.Y || place.Top < low.Y) continue;
      data.Slice(i * FLOATS, FLOATS).CopyTo(_picked.AsSpan(length, FLOATS));
      length += FLOATS;
    }
    return _picked.AsSpan(0, length);
  }

  private Batch CreateBatch(Mesh mesh, Material material, bool shadow) {
    var node = new MultiMeshInstance3D {
      Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh },
      MaterialOverride = material,
      CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
      Visible = false,
    };
    root.AddChild(node);
    var box = mesh.GetAabb();
    return new Batch { Node = node, Pieces = node.Multimesh, Middle = box.GetCenter(), Radius = box.Size.Length() * 0.5f };
  }
}
