namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;

/// <summary>Loads models by name (<c>units/warrior</c>, <c>terrain/land_a</c>…), keeps them at hand, and puts together what consists of more than one.</summary>
public sealed class ModelLibrary {
  private const string SOCKET = "socket_", FOAM = "foam", HEAD = "head", SAILS = "sails";
  private const string SCENERY = "res://assets/materials/paint_scenery.tres";
  private const float SMALLEST_RING = 0.92f, BIGGEST_RING = 1.55f;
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

  // Figures ----------------------------------------------------------------------------------------------------------------------------

  /// <summary>Builds the complete figurine: the body of the unit wearing the head of its tribe.</summary>
  public Node3D PlaceUnit(TroopType type, Edition edition, Color color, bool spent = false, Material? material = null, Color? stand = null) =>
    PlaceFigure(ModelFiles.OfUnit(type), edition, color, spent, material, stand);

  /// <summary>The same for a body that belongs to no unit, for example <c>units/explorer</c>.</summary>
  public Node3D PlaceFigure(string name, Edition edition, Color color, bool spent = false, Material? material = null, Color? stand = null) {
    var body = this[ModelFiles.OfBody(name, edition)];
    var figure = body.Place(color, spent, material, stand: stand);
    if (HeadOn(body, edition) is { } head) {
      var top = head.Model.Place(color, spent, material);
      top.Transform = head.Neck;
      figure.AddChild(top);
    }
    return figure;
  }

  /// <summary>The head that goes on a body, and where. Not everybody has a neck.</summary>
  public (PieceModel Model, Transform3D Neck)? HeadOn(PieceModel body, Edition edition) =>
    body.Sockets.TryGetValue(HEAD, out var neck) ? (this[ModelFiles.HeadOf(edition)], neck) : null;

  /// <summary>How big whatever goes around a piece has to be, compared with a warrior: what lies around it must neither cut it nor be somewhere else.</summary>
  public float RingSize(TroopType type, Edition edition = default) =>
    Mathf.Clamp(this[ModelFiles.OfUnit(type, edition)].Footprint / this[ModelFiles.OfUnit(TroopType.Warrior)].Footprint, SMALLEST_RING, BIGGEST_RING);

  /// <summary>Height of the complete figurine above its stand.</summary>
  public float UnitHeight(TroopType type, Edition edition) {
    var body = this[ModelFiles.OfUnit(type, edition)];
    return HeadOn(body, edition) is { } head ? Mathf.Max(body.Height, head.Neck.Origin.Y + (head.Model.Height * head.Neck.Basis.Scale.Y)) : body.Height;
  }

  // Buildings --------------------------------------------------------------------------------------------------------------------------

  /// <summary>What turns on a building, if anything does: which sails, where their hub is, and how large they are.</summary>
  public IEnumerable<(string Sails, Vector3 Hub, float Size)> SailsOn(BuildingType type, int size) =>
    type != BuildingType.Windmill ? [] : this[ModelFiles.OfBuilding(type, size)].Sockets.Where(socket => socket.Key.StartsWith(SAILS, StringComparison.Ordinal))
      .Select(socket => (ModelFiles.SailsFor(socket.Key, size), socket.Value.Origin, socket.Value.Basis.X.Length()));

  // Files ------------------------------------------------------------------------------------------------------------------------------

  private static PieceModel Load(string name) {
    var path = $"{ModelFiles.ROOT}{name}.glb";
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
    return new PieceModel { Name = name, Parts = [.. parts], Sockets = sockets, Foam = foam.Count == 0 ? null : new PieceModel { Name = $"{name}/{FOAM}", Parts = [.. foam] } };

    void Collect(Node node, Transform3D parent) {
      var at = node is Node3D spatial ? parent * spatial.Transform : parent;
      var nodeName = node.Name.ToString();
      if (node is MeshInstance3D { Mesh: { } mesh }) (nodeName == FOAM ? foam : parts).Add(new ModelPart(mesh, at));
      if (nodeName.StartsWith(SOCKET, StringComparison.Ordinal)) sockets[nodeName[SOCKET.Length..]] = at;
      foreach (var child in node.GetChildren()) Collect(child, at);
    }
  }
}
