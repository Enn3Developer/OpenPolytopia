using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;

namespace ModelForge.Check;

/// <summary>
/// A model as it is on disk, whoever has written it. Its triangles lie in one long row, three corners each, where the game puts them, and no two
/// of them share anything: so everything can be asked of every corner.
/// </summary>
public sealed class Carving(string path) {
  /// <summary>Path below the models folder, without extension.</summary>
  public string Path => path;
  public Vector3[] Points = [];
  public Vector3[] Normals = [];
  /// <summary>Where on the palette.</summary>
  public Vector2[] Paints = [];
  /// <summary>How open to the light, from 0 to 1.</summary>
  public float[] Light = [];
  /// <summary>How firm in the wind, from 0 to 1.</summary>
  public float[] Still = [];
  /// <summary>Which way the line of ink goes, folded into a square. Empty when the model doesn't say.</summary>
  public Vector2[] Ways = [];
  /// <summary>The line of water around it, if it has one.</summary>
  public Carving? Foam;
  /// <summary>Where other models go.</summary>
  public readonly Dictionary<string, Matrix4x4> Sockets = [];

  /// <summary>Which corners are at the same place: they have the same number.</summary>
  public int[] Spots => _spots ??= Number(Points);
  private int[]? _spots;

  /// <summary>How many triangles it has.</summary>
  public int Count => Points.Length / 3;
  /// <summary>How many of them are its own, and not from something that has been put on it.</summary>
  public int Own { get; private init; } = int.MaxValue;

  /// <summary>The same model somewhere else.</summary>
  public Carving At(Matrix4x4 place) {
    var copy = new Carving(path) {
      Points = [.. Points.Select(p => Vector3.Transform(p, place))], Normals = [.. Normals.Select(n => Vector3.Normalize(Vector3.TransformNormal(n, place)))],
      Paints = [.. Paints], Light = [.. Light], Still = [.. Still], Ways = [.. Ways],
    };
    if (place.GetDeterminant() < 0) copy.TurnAround();
    foreach (var (name, socket) in Sockets) copy.Sockets[name] = socket * place;
    return copy;
  }

  /// <summary>Goes around every triangle the other way, as one has to in a mirror.</summary>
  private void TurnAround() {
    static void Swap<T>(T[] row) {
      for (var i = 0; i + 2 < row.Length; i += 3) (row[i + 1], row[i + 2]) = (row[i + 2], row[i + 1]);
    }
    Swap(Points);
    Swap(Normals);
    Swap(Paints);
    Swap(Light);
    Swap(Still);
    Swap(Ways);
  }

  private static int[] Number(Vector3[] points) {
    var numbers = new Dictionary<(int, int, int), int>();
    var spots = new int[points.Length];
    for (var i = 0; i < points.Length; i++) {
      var p = points[i] * 5e4f;
      var place = ((int)MathF.Round(p.X), (int)MathF.Round(p.Y), (int)MathF.Round(p.Z));
      if (!numbers.TryGetValue(place, out spots[i])) numbers[place] = spots[i] = numbers.Count;
    }
    return spots;
  }

  /// <summary>Several models as one: the first of them is what it's about.</summary>
  public static Carving Of(string name, params IReadOnlyList<Carving> parts) {
    var whole = new Carving(name) {
      Own = parts[0].Count,
      Points = [.. parts.SelectMany(p => p.Points)], Normals = [.. parts.SelectMany(p => p.Normals)], Paints = [.. parts.SelectMany(p => p.Paints)],
      Light = [.. parts.SelectMany(p => p.Light)], Still = [.. parts.SelectMany(p => p.Still)],
      Foam = parts[0].Foam,
    };
    foreach (var part in parts) foreach (var (socket, at) in part.Sockets) whole.Sockets.TryAdd(socket, at);
    return whole;
  }

  // Reading ----------------------------------------------------------------------------------------------------------------

  /// <param name="data">What is in the file.</param>
  /// <param name="path">What the model is called.</param>
  public static Carving Read(byte[] data, string path) {
    if (data.Length < 28 || BinaryPrimitives.ReadUInt32LittleEndian(data) != 0x46546C67) throw new InvalidDataException("this isn't a .glb. Without Git LFS there is only a note in its place");
    var length = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(12));
    using var json = JsonDocument.Parse(data.AsMemory(20, length));
    return new Reader(json.RootElement, data, 28 + length).Read(path);
  }

  private sealed class Reader(JsonElement root, byte[] data, int body) {
    /// <summary>A mesh with one paint, and where it is.</summary>
    private readonly record struct Piece(JsonElement What, Matrix4x4 At);
    private readonly List<Piece> _wood = [], _foam = [];

    public Carving Read(string path) {
      var carving = new Carving(path);
      var scene = root.TryGetProperty("scene", out var first) ? first.GetInt32() : 0;
      foreach (var node in root.GetProperty("scenes")[scene].GetProperty("nodes").EnumerateArray()) Visit(node.GetInt32(), Matrix4x4.Identity, carving);
      Fill(carving, _wood);
      if (_foam.Count > 0) Fill(carving.Foam = new Carving(path + " (foam)"), _foam);
      return carving;
    }

    private void Visit(int index, Matrix4x4 parent, Carving carving) {
      var node = root.GetProperty("nodes")[index];
      var at = PlaceOf(node) * parent;
      var name = node.TryGetProperty("name", out var text) ? text.GetString()! : "";
      if (name.StartsWith("socket_", StringComparison.Ordinal)) carving.Sockets[name["socket_".Length..]] = at;
      if (node.TryGetProperty("mesh", out var mesh)) {
        foreach (var piece in root.GetProperty("meshes")[mesh.GetInt32()].GetProperty("primitives").EnumerateArray()) (name == "foam" ? _foam : _wood).Add(new Piece(piece, at));
      }
      if (!node.TryGetProperty("children", out var children)) return;
      foreach (var child in children.EnumerateArray()) Visit(child.GetInt32(), at, carving);
    }

    private static Matrix4x4 PlaceOf(JsonElement node) {
      float[]? Row(string name) => node.TryGetProperty(name, out var row) ? [.. row.EnumerateArray().Select(v => v.GetSingle())] : null;
      if (Row("matrix") is { } m) return new Matrix4x4(m[0], m[1], m[2], m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10], m[11], m[12], m[13], m[14], m[15]);
      var place = Matrix4x4.Identity;
      if (Row("scale") is { } s) place *= Matrix4x4.CreateScale(s[0], s[1], s[2]);
      if (Row("rotation") is { } r) place *= Matrix4x4.CreateFromQuaternion(new Quaternion(r[0], r[1], r[2], r[3]));
      if (Row("translation") is { } t) place *= Matrix4x4.CreateTranslation(t[0], t[1], t[2]);
      return place;
    }

    private void Fill(Carving carving, List<Piece> pieces) {
      var (points, normals, paints, light, still, ways) = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<float>(), new List<float>(), new List<Vector2>());
      foreach (var (what, at) in pieces) {
        var attributes = what.GetProperty("attributes");
        (float[] Values, int Wide)? Row(string name) => attributes.TryGetProperty(name, out var index) ? Numbers(index.GetInt32()) : null;
        var (places, facing, paint, way, color) = (Row("POSITION")!.Value.Values, Row("NORMAL")?.Values, Row("TEXCOORD_0")?.Values, Row("TEXCOORD_1")?.Values, Row("COLOR_0"));
        var order = what.TryGetProperty("indices", out var which) ? Numbers(which.GetInt32()).Values.Select(v => (int)v).ToArray() : [.. Enumerable.Range(0, places.Length / 3)];
        if (order.Length == 0) throw new InvalidDataException("there is nothing in one of its meshes");
        var turned = at.GetDeterminant() < 0;
        for (var i = 0; i < order.Length; i++) {
          // In a mirror triangles go around the other way.
          var k = order[turned ? i - (i % 3) + ((3 - (i % 3)) % 3) : i];
          points.Add(Vector3.Transform(new Vector3(places[k * 3], places[(k * 3) + 1], places[(k * 3) + 2]), at));
          if (facing != null) normals.Add(Vector3.TransformNormal(new Vector3(facing[k * 3], facing[(k * 3) + 1], facing[(k * 3) + 2]), at));
          if (paint != null) paints.Add(new Vector2(paint[k * 2], paint[(k * 2) + 1]));
          if (way != null) ways.Add(new Vector2(way[k * 2], way[(k * 2) + 1]));
          light.Add(color is { } c ? c.Values[k * c.Wide] : 1);
          still.Add(color is { Wide: 4 } d ? d.Values[(k * 4) + 3] : 1);
        }
      }
      (carving.Points, carving.Normals, carving.Paints, carving.Light, carving.Still, carving.Ways) = ([.. points], [.. normals], [.. paints], [.. light], [.. still], [.. ways]);
    }

    /// <summary>One of the tables in the file, and how many numbers there are for each corner.</summary>
    private (float[] Values, int Wide) Numbers(int index) {
      static int Of(JsonElement of, string what) => of.TryGetProperty(what, out var number) ? number.GetInt32() : 0;
      var accessor = root.GetProperty("accessors")[index];
      var view = root.GetProperty("bufferViews")[Of(accessor, "bufferView")];
      var (kind, count) = (Of(accessor, "componentType"), Of(accessor, "count"));
      var wide = accessor.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, _ => 4 };
      var size = kind switch { 5120 or 5121 => 1, 5122 or 5123 => 2, _ => 4 };
      var (start, step) = (body + Of(view, "byteOffset") + Of(accessor, "byteOffset"), Of(view, "byteStride") is > 0 and var stride ? stride : size * wide);
      var whole = accessor.TryGetProperty("normalized", out var flag) && flag.GetBoolean() ? kind == 5121 ? 255f : 65535f : 1f;
      var values = new float[count * wide];
      for (var i = 0; i < values.Length; i++) {
        var at = data.AsSpan(start + (i / wide * step) + (i % wide * size));
        values[i] = kind switch {
          5121 => at[0] / whole,
          5123 => BinaryPrimitives.ReadUInt16LittleEndian(at) / whole,
          5125 => BinaryPrimitives.ReadUInt32LittleEndian(at),
          5126 => BinaryPrimitives.ReadSingleLittleEndian(at),
          _ => throw new InvalidDataException($"it holds numbers of a kind that nobody here can read ({kind})"),
        };
      }
      return (values, wide);
    }
  }
}
