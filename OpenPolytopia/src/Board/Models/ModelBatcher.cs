namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;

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
