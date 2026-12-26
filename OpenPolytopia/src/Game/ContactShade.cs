namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The dark that gathers where something stands on the cloth. The shadow that the lamp throws isn't enough: without this, small things look as if
/// they were floating. It's worked out once for every model, from the outline of whatever is close to the ground.
/// </summary>
/// <param name="Paint">What it's painted with.</param>
/// <param name="Middle">The middle of it, seen from the model.</param>
/// <param name="Size">How large it is, with the part that nobody can see below the model.</param>
internal sealed record ContactShade(ShaderMaterial Paint, Vector3 Middle, Vector2 Size) {
  private const string MATERIAL = "res://assets/materials/shade.tres";
  /// <summary>How far it gets, how high something can be and still keep the light out, and how fine it is drawn.</summary>
  private const float REACH = 0.36f, LOW = 0.16f, CELL = 0.021f;
  /// <summary>How soft it is right at the edge, and farther away.</summary>
  private const float SHARP = 0.022f, SOFT = 0.112f;

  private static readonly StringName _stain = "stain";
  /// <summary>They are never let go: every table needs the same ones.</summary>
  private static readonly Dictionary<string, ContactShade> _known = [];

  public static ContactShade Of(PieceModel model) {
    if (!_known.TryGetValue(model.Name, out var shade)) _known[model.Name] = shade = Draw(model);
    return shade;
  }

  private static ContactShade Draw(PieceModel model) {
    var points = model.Parts.SelectMany(part => part.Mesh.GetFaces().Select(point => part.Transform * point)).ToArray();
    var ground = model.Box.Position.Y;
    var low = points.Where(point => point.Y < ground + LOW).ToList();
    var (from, to) = (new Vector2(low.Min(point => point.X), low.Min(point => point.Z)), new Vector2(low.Max(point => point.X), low.Max(point => point.Z)));
    (from, to) = (from - new Vector2(REACH, REACH), to + new Vector2(REACH, REACH));
    var (wide, high) = (Mathf.CeilToInt((to.X - from.X) / CELL), Mathf.CeilToInt((to.Y - from.Y) / CELL));
    var cells = new float[wide * high];
    for (var i = 0; i + 2 < points.Length; i += 3) Cover(cells, wide, high, from, ground, points[i], points[i + 1], points[i + 2]);
    var (sharp, soft) = (Blur(cells, wide, high, SHARP), Blur(cells, wide, high, SOFT));
    var picture = Image.CreateEmpty(wide, high, false, Image.Format.L8);
    var bytes = new byte[cells.Length];
    for (var i = 0; i < bytes.Length; i++) bytes[i] = (byte)Mathf.RoundToInt(255f * Mathf.Min((sharp[i] * 0.70f) + (soft[i] * 1.05f), 1f));
    picture.SetData(wide, high, false, Image.Format.L8, bytes);
    var paint = (ShaderMaterial)GD.Load<ShaderMaterial>(MATERIAL).Duplicate();
    paint.SetShaderParameter(_stain, ImageTexture.CreateFromImage(picture));
    var size = new Vector2(wide, high) * CELL;
    return new ContactShade(paint, new Vector3(from.X + (size.X * 0.5f), ground, from.Y + (size.Y * 0.5f)), size);
  }

  /// <summary>Marks the cells below a triangle, the more the closer to the ground it is.</summary>
  private static void Cover(float[] cells, int wide, int high, Vector2 from, float ground, Vector3 a, Vector3 b, Vector3 c) {
    if (Mathf.Min(a.Y, Mathf.Min(b.Y, c.Y)) >= ground + LOW) return;
    Vector3 At(Vector3 point) => new((point.X - from.X) / CELL, 1f - ((point.Y - ground) / LOW), (point.Z - from.Y) / CELL);
    var (one, two, three) = (At(a), At(b), At(c));
    // What is thinner than a cell still leaves a mark.
    foreach (var corner in (ReadOnlySpan<Vector3>)[one, two, three]) Mark((int)corner.X, (int)corner.Z, corner.Y);
    var area = ((two.X - one.X) * (three.Z - one.Z)) - ((three.X - one.X) * (two.Z - one.Z));
    if (Mathf.Abs(area) < 0.0001f) return;
    var (left, right) = ((int)Mathf.Min(one.X, Mathf.Min(two.X, three.X)), (int)Mathf.Max(one.X, Mathf.Max(two.X, three.X)));
    var (top, bottom) = ((int)Mathf.Min(one.Z, Mathf.Min(two.Z, three.Z)), (int)Mathf.Max(one.Z, Mathf.Max(two.Z, three.Z)));
    for (var y = top; y <= bottom; y++) {
      for (var x = left; x <= right; x++) {
        var (px, py) = (x + 0.5f, y + 0.5f);
        var second = (((px - one.X) * (three.Z - one.Z)) - ((three.X - one.X) * (py - one.Z))) / area;
        var third = (((two.X - one.X) * (py - one.Z)) - ((px - one.X) * (two.Z - one.Z))) / area;
        if (second >= 0f && third >= 0f && second + third <= 1f) Mark(x, y, one.Y + ((two.Y - one.Y) * second) + ((three.Y - one.Y) * third));
      }
    }
    void Mark(int x, int y, float dark) {
      if (dark > 0f && x >= 0 && y >= 0 && x < wide && y < high) cells[(y * wide) + x] = Mathf.Max(cells[(y * wide) + x], dark);
    }
  }

  /// <summary>Three times over a few cells is as good as a real blur.</summary>
  private static float[] Blur(float[] cells, int wide, int high, float reach) {
    var (radius, now) = (Mathf.Max(1, Mathf.RoundToInt(reach / CELL)), (float[])cells.Clone());
    for (var pass = 0; pass < 3; pass++) now = Smear(Smear(now, wide, high, 1, wide), wide, high, wide, 1);
    return now;

    float[] Smear(float[] of, int width, int height, int step, int row) {
      var (result, count, lines) = (new float[of.Length], step == 1 ? width : height, step == 1 ? height : width);
      for (var line = 0; line < lines; line++) {
        var (start, sum) = (line * row, 0f);
        for (var i = 0; i < radius && i < count; i++) sum += of[start + (i * step)];
        for (var i = 0; i < count; i++) {
          if (i + radius < count) sum += of[start + ((i + radius) * step)];
          if (i - radius - 1 >= 0) sum -= of[start + ((i - radius - 1) * step)];
          result[start + (i * step)] = Mathf.Max(0f, sum / ((radius * 2) + 1));
        }
      }
      return result;
    }
  }
}
