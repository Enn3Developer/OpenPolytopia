using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;

namespace ModelForge.Kit;

/// <summary>A finished model: geometry plus named attachment points for other models.</summary>
public sealed class Model(string path, Mesh mesh) {
  /// <summary>Path below the models folder, without extension.</summary>
  public string Path { get; } = path;
  public Mesh Mesh { get; } = mesh;
  public List<(string Name, V3 At, double Scale, V3 Look)> Sockets { get; } = [];
  /// <summary>Bakes the darkening caused by the board under the model.</summary>
  public bool Grounded { get; init; } = true;
  /// <summary>How far baked occlusion looks for neighbors.</summary>
  public double Reach { get; init; } = 0.34;
  /// <summary>How strong the baked wash is.</summary>
  public double Wash { get; init; } = 1.0;
  /// <summary>What will be right next to it in the game: it isn't part of the model, but its washes count with it, so that nothing shows where the two meet.</summary>
  public Mesh? Neighbor { get; init; }
  /// <summary>Whether it can stand on flooded land. Then the foam around it is in the same file, as a mesh called <c>foam</c>.</summary>
  public bool Wades { get; init; }
  /// <summary>Whether the game draws a line around it, and needs to know which way is out at every corner.</summary>
  public bool Outlined => Path.StartsWith("units/", StringComparison.Ordinal) || Path.StartsWith("heads/", StringComparison.Ordinal);

  /// <param name="name">What goes there.</param>
  /// <param name="at">Where its origin comes to be.</param>
  /// <param name="scale">How large it gets.</param>
  /// <param name="look">How it is turned, in degrees: rolled around Z first, then tipped around X, then turned around Y.</param>
  public Model Socket(string name, V3 at, double scale = 1, V3 look = default) {
    Sockets.Add((name, at, scale, look));
    return this;
  }
}

/// <summary>Writes standard glTF binaries that open in Blender, Godot or anything else.</summary>
public static class Glb {
  private const double CREASE = 0.72; // cos(44 degrees)

  public static (byte[] File, int Triangles, int Vertices) Write(Model model, string paletteUri) {
    var bin = new MemoryStream();
    var views = new JsonArray();
    var accessors = new JsonArray();
    var meshes = new JsonArray();
    var (triangles, vertices) = (0, 0);

    int View(byte[] data, int target) {
      while (bin.Length % 4 != 0) bin.WriteByte(0);
      views.Add(new JsonObject {
        ["buffer"] = 0, ["byteOffset"] = bin.Length, ["byteLength"] = data.Length, ["target"] = target,
      });
      bin.Write(data);
      return views.Count - 1;
    }

    int Add(string title, Model part) {
      var (positions, normals, uvs, colors, outwards, indices) = Bake(part);
      var first = accessors.Count;
      var min = new[] { double.MaxValue, double.MaxValue, double.MaxValue };
      var max = new[] { double.MinValue, double.MinValue, double.MinValue };
      foreach (var p in positions) {
        var c = new[] { (float)p.X, (float)p.Y, (float)p.Z };
        for (var i = 0; i < 3; i++) {
          min[i] = Math.Min(min[i], c[i]);
          max[i] = Math.Max(max[i], c[i]);
        }
      }
      accessors.Add(Accessor(View(Floats(positions), 34962), 5126, positions.Count, "VEC3", false));
      accessors[first]!["min"] = new JsonArray([.. min.Select(v => (JsonNode)v)]);
      accessors[first]!["max"] = new JsonArray([.. max.Select(v => (JsonNode)v)]);
      accessors.Add(Accessor(View(Floats(normals), 34962), 5126, normals.Count, "VEC3", false));
      accessors.Add(Accessor(View([.. uvs.SelectMany(uv => (byte[])[.. Half(uv.U), .. Half(uv.V)])], 34962), 5123, uvs.Count, "VEC2", true));
      accessors.Add(Accessor(View([.. colors.SelectMany(c => (byte[])[c.Ao, c.Ao, c.Ao, c.Still])], 34962), 5121, colors.Count, "VEC4", true));
      var wide = positions.Count > 65535;
      accessors.Add(Accessor(View([.. indices.SelectMany(i => wide ? BitConverter.GetBytes((uint)i) : BitConverter.GetBytes((ushort)i))], 34963),
        wide ? 5125 : 5123, indices.Count, "SCALAR", false));

      var attributes = new JsonObject { ["POSITION"] = first, ["NORMAL"] = first + 1, ["TEXCOORD_0"] = first + 2, ["COLOR_0"] = first + 3 };
      if (part.Outlined) {
        attributes["TEXCOORD_1"] = accessors.Count;
        accessors.Add(Accessor(View([.. outwards.SelectMany(n => Folded(n) is var (u, v) ? (byte[])[.. Half(u), .. Half(v)] : [])], 34962), 5123, outwards.Count, "VEC2", true));
      }
      meshes.Add(new JsonObject {
        ["name"] = title,
        ["primitives"] = new JsonArray { new JsonObject {
          ["attributes"] = attributes, ["indices"] = first + 4, ["material"] = 0,
        } },
      });
      triangles += indices.Count / 3;
      vertices += positions.Count;
      return meshes.Count - 1;
    }

    var name = model.Path[(model.Path.LastIndexOf('/') + 1)..];
    var nodes = new JsonArray { new JsonObject { ["name"] = name, ["mesh"] = Add(name, model) } };
    var roots = new JsonArray { 0 };
    foreach (var (socket, at, scale, look) in model.Sockets) {
      roots.Add(nodes.Count);
      var node = new JsonObject {
        ["name"] = $"socket_{socket}",
        ["translation"] = new JsonArray(Math.Round(at.X, 4), Math.Round(at.Y, 4), Math.Round(at.Z, 4)),
        ["scale"] = new JsonArray(scale, scale, scale),
      };
      if (look != V3.Zero) node["rotation"] = Turned(look);
      nodes.Add(node);
    }
    if (model.Wades && Shapes.Foam(model.Mesh) is { Polys.Count: > 0 } foam) {
      roots.Add(nodes.Count);
      nodes.Add(new JsonObject { ["name"] = "foam", ["mesh"] = Add("foam", new Model("foam", foam) { Grounded = false, Wash = 0 }) });
    }
    while (bin.Length % 4 != 0) bin.WriteByte(0);
    var json = new JsonObject {
      ["asset"] = new JsonObject { ["version"] = "2.0", ["generator"] = "OpenPolytopia ModelForge" },
      ["scene"] = 0,
      ["scenes"] = new JsonArray { new JsonObject { ["name"] = name, ["nodes"] = roots } },
      ["nodes"] = nodes,
      ["meshes"] = meshes,
      ["materials"] = new JsonArray { new JsonObject {
        ["name"] = "paint",
        ["pbrMetallicRoughness"] = new JsonObject {
          ["baseColorTexture"] = new JsonObject { ["index"] = 0 }, ["metallicFactor"] = 0, ["roughnessFactor"] = 0.7,
        },
      } },
      ["textures"] = new JsonArray { new JsonObject { ["sampler"] = 0, ["source"] = 0 } },
      ["samplers"] = new JsonArray { new JsonObject { ["magFilter"] = 9728, ["minFilter"] = 9728, ["wrapS"] = 33071, ["wrapT"] = 33071 } },
      ["images"] = new JsonArray { new JsonObject { ["uri"] = paletteUri } },
      ["buffers"] = new JsonArray { new JsonObject { ["byteLength"] = bin.Length } },
      ["bufferViews"] = views,
      ["accessors"] = accessors,
    };

    var text = Encoding.UTF8.GetBytes(json.ToJsonString());
    var padded = new byte[(text.Length + 3) / 4 * 4];
    Array.Fill(padded, (byte)' ');
    text.CopyTo(padded, 0);
    var file = new MemoryStream();
    void Word(uint v) => file.Write(BitConverter.GetBytes(v));
    Word(0x46546C67);
    Word(2);
    Word((uint)(12 + 8 + padded.Length + 8 + bin.Length));
    Word((uint)padded.Length);
    Word(0x4E4F534A);
    file.Write(padded);
    Word((uint)bin.Length);
    Word(0x004E4942);
    file.Write(bin.ToArray());
    return (file.ToArray(), triangles, vertices);
  }

  /// <summary>Three turns, one after the other, as a quaternion.</summary>
  private static JsonArray Turned(V3 look) {
    var (sx, cx) = Math.SinCos(look.X * Math.PI / 360);
    var (sy, cy) = Math.SinCos(look.Y * Math.PI / 360);
    var (sz, cz) = Math.SinCos(look.Z * Math.PI / 360);
    return [.. ((double[])[(sx * cy * cz) + (cx * sy * sz), (cx * sy * cz) - (sx * cy * sz), (cx * cy * sz) - (sx * sy * cz), (cx * cy * cz) + (sx * sy * sz)]).Select(q => (JsonNode)Math.Round(q, 6))];
  }

  private static JsonObject Accessor(int view, int component, int count, string type, bool normalized) {
    var accessor = new JsonObject { ["bufferView"] = view, ["componentType"] = component, ["count"] = count, ["type"] = type };
    if (normalized) accessor["normalized"] = true;
    return accessor;
  }

  /// <summary>A direction folded into a square, as an octahedron opened flat; <c>outline.gdshader</c> unfolds it.</summary>
  private static (double U, double V) Folded(V3 n) {
    var size = Math.Abs(n.X) + Math.Abs(n.Y) + Math.Abs(n.Z);
    double x = n.X / size, y = n.Y / size;
    if (n.Z < 0) (x, y) = ((1 - Math.Abs(y)) * (x < 0 ? -1 : 1), (1 - Math.Abs(x)) * (y < 0 ? -1 : 1));
    // Zero is what models without this information have.
    return (Math.Max((x + 1) / 2, 1.0 / 65535), Math.Max((y + 1) / 2, 1.0 / 65535));
  }

  private static byte[] Half(double v) => BitConverter.GetBytes((ushort)Math.Round(v * 65535));

  private static byte[] Floats(List<V3> values) {
    var data = new byte[values.Count * 12];
    for (var i = 0; i < values.Count; i++) {
      BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(i * 12), (float)values[i].X);
      BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan((i * 12) + 4), (float)values[i].Y);
      BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan((i * 12) + 8), (float)values[i].Z);
    }
    return data;
  }

  private static (List<V3>, List<V3>, List<(double U, double V)>, List<(byte Ao, byte Still)>, List<V3>, List<int>) Bake(Model model) {
    var polys = model.Mesh.Polys.Where(p => p.V.Length > 2 && FaceArea(p) > 1e-10).SelectMany(Unfolded).ToList();
    var spots = new Spots(polys);
    var normals = CornerNormals(polys, spots);
    var occlusion = new Occlusion(model.Neighbor is { } neighbor ? Mesh.Of(model.Mesh, neighbor) : model.Mesh, model.Grounded, model.Reach, 144);

    var light = Light(polys, normals, spots, occlusion);
    var ways = model.Outlined ? Outwards(polys, spots) : [];
    List<V3> outP = [], outN = [], outW = [];
    List<(double, double)> outUv = [];
    List<(byte, byte)> outC = [];
    List<int> outI = [];
    var seen = new Dictionary<(float, float, float, int, int, int, Paint, byte, byte), int>();
    for (var f = 0; f < polys.Count; f++) {
      var poly = polys[f];
      var corner = new int[poly.V.Length];
      for (var i = 0; i < poly.V.Length; i++) {
        V3 p = poly.V[i], n = normals[f][i];
        var open = Math.Clamp(1 - ((1 - Math.Pow(light[LightKey(p, n)], 1.25)) * model.Wash), 0.16, 1);
        var ao = (byte)Math.Round(open * 255);
        var still = (byte)Math.Round((1 - (poly.Sway?[i] ?? 0)) * 255);
        var key = ((float)p.X, (float)p.Y, (float)p.Z, (int)Math.Round(n.X * 500), (int)Math.Round(n.Y * 500), (int)Math.Round(n.Z * 500), poly.P, ao, still);
        if (!seen.TryGetValue(key, out corner[i])) {
          seen[key] = corner[i] = outP.Count;
          outP.Add(p);
          outN.Add(n);
          outUv.Add(poly.P.Uv);
          outC.Add((ao, still));
          if (model.Outlined) outW.Add(ways[spots.Of(p)]);
        }
      }
      // Corners that aren't in one plane can be joined in several ways, and some of them fold the face back on itself.
      var from = Folds(poly, 0) ? Enumerable.Range(1, corner.Length - 1).FirstOrDefault(i => !Folds(poly, i)) : 0;
      for (var i = 1; i + 1 < corner.Length; i++) outI.AddRange([corner[from], corner[from + i], corner[(from + i + 1) % corner.Length]]);
    }
    return (outP, outN, outUv, outC, outW, outI);
  }

  /// <summary>The faces that meet at a corner and look the same way share their light, so that no edge shows between them.</summary>
  private static (long, long, long, long, long, long) LightKey(V3 p, V3 n) => (
    (long)Math.Round(p.X * 2e3), (long)Math.Round(p.Y * 2e3), (long)Math.Round(p.Z * 2e3),
    (long)Math.Round(n.X * 20), (long)Math.Round(n.Y * 20), (long)Math.Round(n.Z * 20));

  /// <summary>How open to the light every corner is.</summary>
  private static Dictionary<(long, long, long, long, long, long), double> Light(List<Poly> polys, V3[][] normals, Spots spots, Occlusion occlusion) {
    var sums = new Dictionary<(long, long, long, long, long, long), (double Sum, int Count)>();
    var meetings = new Dictionary<(long, long, long), List<(V3 Normal, (long, long, long, long, long, long) Key)>>();
    for (var f = 0; f < polys.Count; f++) {
      var center = polys[f].Center;
      for (var i = 0; i < polys[f].V.Length; i++) {
        V3 p = polys[f].V[i], n = normals[f][i];
        var key = LightKey(p, n);
        var (sum, count) = sums.GetValueOrDefault(key);
        sums[key] = (sum + occlusion.At(V3.Lerp(p, center, 0.12), n), count + 1);
        var spot = spots.Of(p);
        if (!meetings.TryGetValue(spot, out var faces)) meetings[spot] = faces = [];
        if (!faces.Any(face => face.Key == key)) faces.Add((n, key));
      }
    }
    var light = sums.ToDictionary(sum => sum.Key, sum => sum.Value.Sum / sum.Value.Count);
    // What is a hair apart can still end up in two cells. Then the light would jump at the edge, and one face look like two.
    foreach (var faces in meetings.Values.Where(faces => faces.Count > 1)) {
      while (faces.Count > 0) {
        // One of them, whatever goes on from there, and whatever goes on from that.
        var same = new List<(V3 Normal, (long, long, long, long, long, long) Key)> { faces[^1] };
        faces.RemoveAt(faces.Count - 1);
        for (var i = 0; i < same.Count; i++) {
          var normal = same[i].Normal;
          same.AddRange(faces.Where(face => face.Normal.Dot(normal) > .998));
          faces.RemoveAll(face => face.Normal.Dot(normal) > .998);
        }
        if (same.Max(face => light[face.Key]) - same.Min(face => light[face.Key]) < .02) continue;
        var open = same.Sum(face => sums[face.Key].Sum) / same.Sum(face => sums[face.Key].Count);
        foreach (var (_, key) in same) light[key] = open;
      }
    }
    return light;
  }

  /// <summary>A face that is folded back on itself however one cuts it up is several faces, each of them with a light of its own.</summary>
  private static IEnumerable<Poly> Unfolded(Poly poly) {
    var n = poly.V.Length;
    if (n < 4 || Enumerable.Range(0, n).Any(from => !Folds(poly, from))) return [poly];
    return Enumerable.Range(1, n - 2).Select(i => new Poly([poly.V[0], poly.V[i], poly.V[i + 1]], poly.P, poly.Smooth) { Sway = poly.Sway is { } sway ? [sway[0], sway[i], sway[i + 1]] : null }).Where(part => FaceArea(part) > 1e-10);
  }

  /// <summary>Whether one of the triangles looks the other way when a face is cut up from one of its corners.</summary>
  private static bool Folds(Poly poly, int from) {
    var (n, normal) = (poly.V.Length, poly.Normal);
    V3 At(int i) => poly.V[(from + i) % n];
    for (var i = 1; i + 1 < n; i++) if ((At(i) - At(0)).Cross(At(i + 1) - At(0)).Dot(normal) < -1e-10) return true;
    return false;
  }

  /// <summary>
  /// Gives one name to all the corners that are at the same place but for a hair: those in one small cell of space, and those in two cells
  /// that lie right on both sides of the wall between them.
  /// </summary>
  private sealed class Spots {
    private const double FINE = 2e4, HAIR = 2.4e-5;
    private readonly Dictionary<(long, long, long), (long, long, long)> _names = [];

    public Spots(List<Poly> polys) {
      var cells = polys.SelectMany(poly => poly.V).Distinct().GroupBy(Cell).ToDictionary(cell => cell.Key, cell => cell.ToList());
      foreach (var cell in cells.Keys) _names[cell] = cell;
      foreach (var (cell, corners) in cells) {
        foreach (var p in corners) {
          // Only the neighbors on the side of the cell where the corner is.
          static long Side(double v, long cell) => cell + Math.Sign((v * FINE) - cell);
          foreach (var x in (long[])[cell.Item1, Side(p.X, cell.Item1)]) {
            foreach (var y in (long[])[cell.Item2, Side(p.Y, cell.Item2)]) {
              foreach (var z in (long[])[cell.Item3, Side(p.Z, cell.Item3)]) {
                if ((x, y, z) != cell && cells.TryGetValue((x, y, z), out var there) && there.Any(q => (q - p).Length < HAIR)) _names[Name((x, y, z))] = Name(cell);
              }
            }
          }
        }
      }
    }

    public (long, long, long) Of(V3 p) => Name(Cell(p));

    private static (long, long, long) Cell(V3 p) => ((long)Math.Round(p.X * FINE), (long)Math.Round(p.Y * FINE), (long)Math.Round(p.Z * FINE));

    private (long, long, long) Name((long, long, long) cell) {
      while (_names[cell] != cell) cell = _names[cell];
      return cell;
    }
  }

  /// <summary>For every point, the direction in the middle of all the faces that meet there.</summary>
  private static Dictionary<(long, long, long), V3> Outwards(List<Poly> polys, Spots spots) {
    var ways = new Dictionary<(long, long, long), V3>();
    foreach (var poly in polys) {
      var normal = poly.Normal;
      for (var i = 0; i < poly.V.Length; i++) {
        V3 a = (poly.V[(i + 1) % poly.V.Length] - poly.V[i]).Unit, b = (poly.V[(i + poly.V.Length - 1) % poly.V.Length] - poly.V[i]).Unit;
        var spot = spots.Of(poly.V[i]);
        ways[spot] = ways.GetValueOrDefault(spot) + (normal * Math.Acos(Math.Clamp(a.Dot(b), -1, 1)));
      }
    }
    return ways.ToDictionary(way => way.Key, way => way.Value.Unit);
  }

  private static double FaceArea(Poly poly) {
    var sum = V3.Zero;
    for (var i = 1; i + 1 < poly.V.Length; i++) sum += (poly.V[i] - poly.V[0]).Cross(poly.V[i + 1] - poly.V[0]);
    return sum.Length / 2;
  }

  private static V3[][] CornerNormals(List<Poly> polys, Spots spots) {
    var flat = polys.Select(p => p.Normal).ToArray();
    var around = new Dictionary<(long, long, long), List<(int Face, double Weight)>>();
    for (var f = 0; f < polys.Count; f++) {
      if (!polys[f].Smooth) continue;
      var v = polys[f].V;
      for (var i = 0; i < v.Length; i++) {
        V3 a = (v[(i + 1) % v.Length] - v[i]).Unit, b = (v[(i + v.Length - 1) % v.Length] - v[i]).Unit;
        var angle = Math.Acos(Math.Clamp(a.Dot(b), -1, 1));
        var spot = spots.Of(v[i]);
        if (!around.TryGetValue(spot, out var list)) around[spot] = list = [];
        list.Add((f, angle));
      }
    }
    var result = new V3[polys.Count][];
    for (var f = 0; f < polys.Count; f++) {
      var v = polys[f].V;
      result[f] = new V3[v.Length];
      for (var i = 0; i < v.Length; i++) {
        if (!polys[f].Smooth) {
          result[f][i] = flat[f];
          continue;
        }
        var sum = V3.Zero;
        foreach (var (face, weight) in around[spots.Of(v[i])]) {
          if (flat[face].Dot(flat[f]) > CREASE) sum += flat[face] * weight;
        }
        result[f][i] = sum.Unit;
      }
    }
    return result;
  }
}

/// <summary>Minimal PNG encoder for the palette and grain textures.</summary>
public static class Png {
  private static readonly uint[] _crc = [.. Enumerable.Range(0, 256).Select(n => {
    var c = (uint)n;
    for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
    return c;
  })];

  /// <summary>Channels is 1 for grayscale, 3 for RGB, 4 for RGBA.</summary>
  public static byte[] Encode(int width, int height, int channels, byte[] pixels) {
    var raw = new MemoryStream();
    for (var y = 0; y < height; y++) {
      raw.WriteByte(0);
      raw.Write(pixels, y * width * channels, width * channels);
    }
    var packed = new MemoryStream();
    using (var zip = new ZLibStream(packed, CompressionLevel.SmallestSize, leaveOpen: true)) zip.Write(raw.ToArray());
    var file = new MemoryStream();
    file.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
    var header = new byte[13];
    BinaryPrimitives.WriteInt32BigEndian(header, width);
    BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
    header[8] = 8;
    header[9] = (byte)(channels switch { 1 => 0, 3 => 2, _ => 6 });
    Chunk(file, "IHDR", header);
    Chunk(file, "IDAT", packed.ToArray());
    Chunk(file, "IEND", []);
    return file.ToArray();
  }

  private static void Chunk(Stream file, string type, byte[] data) {
    var body = new byte[data.Length + 4];
    Encoding.ASCII.GetBytes(type).CopyTo(body, 0);
    data.CopyTo(body, 4);
    var crc = 0xFFFFFFFF;
    foreach (var b in body) crc = _crc[(crc ^ b) & 0xFF] ^ (crc >> 8);
    var word = new byte[4];
    BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
    file.Write(word);
    file.Write(body);
    BinaryPrimitives.WriteUInt32BigEndian(word, crc ^ 0xFFFFFFFF);
    file.Write(word);
  }
}
