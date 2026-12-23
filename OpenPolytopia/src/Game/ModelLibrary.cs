namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using OpenPolytopia.Common;

/// <summary>One mesh inside a model file and its place relative to the origin of the model.</summary>
public readonly record struct ModelPart(Mesh Mesh, Transform3D Transform);

/// <summary>A model file from <c>assets/models</c>, ready to be placed on the board.</summary>
public sealed class PieceModel {
  private static readonly StringName _tint = "tint";
  private static readonly StringName _spent = "spent";

  public required string Name { get; init; }
  public required ModelPart[] Parts { get; init; }

  /// <summary>Empty nodes called <c>socket_something</c> inside the file: places where other models attach.</summary>
  public required IReadOnlyDictionary<string, Transform3D> Sockets { get; init; }

  /// <summary>Highest point above the origin.</summary>
  public required float Height { get; init; }

  /// <summary>Creates a stand-alone copy, painted with the given player or biome color.</summary>
  public Node3D Place(Color tint, bool spent = false, Material? material = null, bool castShadow = true) {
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
      root.AddChild(mesh);
    }
    return root;
  }
}

/// <summary>Loads models by name (<c>units/warrior</c>, <c>terrain/land_a</c>…) and keeps them at hand.</summary>
public sealed class ModelLibrary {
  private const string ROOT = "res://assets/models/";
  private const string SOCKET = "socket_";

  private static readonly Dictionary<TroopType, string> _unitFiles = Enum.GetValues<TroopType>().ToDictionary(t => t, t => "units/" + SnakeCase(t.ToString()));
  private static readonly Dictionary<TribeType, string> _tribeFiles = Enum.GetValues<TribeType>().ToDictionary(t => t, t => t.ToString().ToLowerInvariant());

  private readonly Dictionary<string, PieceModel> _models = [];

  public PieceModel this[string name] {
    get {
      if (!_models.TryGetValue(name, out var model)) _models[name] = model = Load(name);
      return model;
    }
  }

  public void Clear() => _models.Clear();

  /// <summary>File name used by everything that comes in one version per tribe.</summary>
  public static string TribeFile(TribeType tribe) => _tribeFiles.GetValueOrDefault(tribe, "imperius");

  public static string UnitFile(TroopType type) => _unitFiles.GetValueOrDefault(type, "units/warrior");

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
  public Node3D PlaceUnit(TroopType type, TribeType tribe, Color color, bool spent = false, Material? material = null) =>
    PlaceFigure(UnitFile(type), tribe, color, spent, material);

  /// <summary>The same for a body that belongs to no unit, for example <c>units/explorer</c>.</summary>
  public Node3D PlaceFigure(string name, TribeType tribe, Color color, bool spent = false, Material? material = null) {
    var body = this[name];
    var figure = body.Place(color, spent, material);
    if (body.Sockets.TryGetValue("head", out var neck)) {
      var head = this["heads/" + TribeFile(tribe)].Place(color, spent, material);
      head.Transform = neck;
      figure.AddChild(head);
    }
    return figure;
  }

  /// <summary>Height of the complete figurine above its stand.</summary>
  public float UnitHeight(TroopType type, TribeType tribe) {
    var body = this[UnitFile(type)];
    if (!body.Sockets.TryGetValue("head", out var neck)) return body.Height;
    return Mathf.Max(body.Height, neck.Origin.Y + (this["heads/" + TribeFile(tribe)].Height * neck.Basis.Scale.Y));
  }

  private static PieceModel Load(string name) {
    var path = ROOT + name + ".glb";
    var parts = new List<ModelPart>();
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
    return new PieceModel { Name = name, Parts = [.. parts], Sockets = sockets, Height = height };

    void Collect(Node node, Transform3D parent) {
      var at = node is Node3D spatial ? parent * spatial.Transform : parent;
      if (node is MeshInstance3D { Mesh: { } mesh }) parts.Add(new ModelPart(mesh, at));
      var nodeName = node.Name.ToString();
      if (nodeName.StartsWith(SOCKET, StringComparison.Ordinal)) sockets[nodeName[SOCKET.Length..]] = at;
      foreach (var child in node.GetChildren()) Collect(child, at);
    }
  }

  private static string SnakeCase(string name) {
    var text = new StringBuilder();
    foreach (var c in name) {
      if (char.IsUpper(c) && text.Length > 0) text.Append('_');
      text.Append(char.ToLowerInvariant(c));
    }
    return text.ToString();
  }
}

/// <summary>Draws many copies of the same models with a single <see cref="MultiMesh"/> each.</summary>
internal sealed class ModelBatcher(Node3D root) {
  private const int FLOATS = 16;
  private const int FIRST_CAPACITY = 24;

  private sealed class Batch {
    public required MultiMeshInstance3D Node { get; init; }
    public float[] Data = new float[FIRST_CAPACITY * FLOATS];
    public int Count;
  }

  private readonly Dictionary<(Mesh Mesh, Material? Material, bool Shadow), Batch> _batches = [];

  public void Begin() {
    foreach (var batch in _batches.Values) batch.Count = 0;
  }

  /// <summary>Custom data for the paint shader: linear tint plus a seed (0-1] that varies grain and shade.</summary>
  public static Color Dye(Color tint, float seed) {
    var linear = tint.SrgbToLinear();
    return new Color(linear.R, linear.G, linear.B, Mathf.Max(seed, 0.001f));
  }

  public void Add(PieceModel model, Transform3D at, Color custom, bool shadow = true, Material? material = null) {
    foreach (var part in model.Parts) {
      var key = (part.Mesh, material, shadow);
      if (!_batches.TryGetValue(key, out var batch)) _batches[key] = batch = CreateBatch(part.Mesh, material, shadow);

      var start = batch.Count * FLOATS;
      if (start + FLOATS > batch.Data.Length) Array.Resize(ref batch.Data, batch.Data.Length * 2);
      var place = at * part.Transform;
      var (x, y, z, o) = (place.Basis.X, place.Basis.Y, place.Basis.Z, place.Origin);
      var row = batch.Data.AsSpan(start, FLOATS);
      (row[0], row[1], row[2], row[3]) = (x.X, y.X, z.X, o.X);
      (row[4], row[5], row[6], row[7]) = (x.Y, y.Y, z.Y, o.Y);
      (row[8], row[9], row[10], row[11]) = (x.Z, y.Z, z.Z, o.Z);
      (row[12], row[13], row[14], row[15]) = (custom.R, custom.G, custom.B, custom.A);
      batch.Count++;
    }
  }

  public void Commit(Aabb bounds) {
    foreach (var batch in _batches.Values) {
      var pieces = batch.Node.Multimesh;
      batch.Node.Visible = batch.Count > 0;
      if (batch.Count > 0) {
        var capacity = batch.Data.Length / FLOATS;
        if (pieces.InstanceCount != capacity) pieces.InstanceCount = capacity;
        pieces.Buffer = batch.Data;
        batch.Node.CustomAabb = bounds;
      }
      pieces.VisibleInstanceCount = batch.Count;
    }
  }

  private Batch CreateBatch(Mesh mesh, Material? material, bool shadow) {
    var node = new MultiMeshInstance3D {
      Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh },
      MaterialOverride = material,
      CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
    };
    root.AddChild(node);
    return new Batch { Node = node };
  }
}
