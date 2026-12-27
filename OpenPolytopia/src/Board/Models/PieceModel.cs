namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Godot;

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
  public IReadOnlyDictionary<string, Transform3D> Sockets { get; init; } = new Dictionary<string, Transform3D>();

  /// <summary>What goes around it when it stands in the water: a mesh called <c>foam</c> inside the file.</summary>
  public PieceModel? Foam { get; init; }

  private Aabb? _box;
  /// <summary>The box around all of it.</summary>
  public Aabb Box => _box ??= Parts.Length == 0 ? default : Parts.Select(part => part.Transform * part.Mesh.GetAabb()).Aggregate((one, other) => one.Merge(other));

  /// <summary>Highest point above the origin.</summary>
  public float Height => Mathf.Max(0f, Box.End.Y);

  private float? _footprint;
  /// <summary>
  /// How wide it is where it touches the ground, or the water: the radius of a round stand, and something in between for what is
  /// longer than wide. What only hovers over it counts as a whole.
  /// </summary>
  public float Footprint => _footprint ??= Measure(FEET) is > SMALLEST_FOOT and var feet ? feet : Measure(float.PositiveInfinity) * HOVERING;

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
