using System.Buffers.Binary;
using System.Text;

namespace ModelForge.Kit;

/// <summary>Outlines of a letter, in thousandths of the font size. Contours that go clockwise are filled.</summary>
public sealed record Glyph(int Advance, List<(double X, double Y)[]> Contours);

/// <summary>Writes a TrueType font made of straight cuts only.</summary>
public static class FontFile {
  private const int EM = 1000;
  private const int ASCENT = 870;
  private const int DESCENT = 170;

  private sealed class Table {
    private readonly List<byte> _bytes = [];
    public int Length => _bytes.Count;
    public byte[] ToArray() => [.. _bytes];
    public Table Bytes(params byte[] data) { _bytes.AddRange(data); return this; }
    public Table U16(params int[] values) {
      foreach (var v in values) { _bytes.Add((byte)(v >> 8)); _bytes.Add((byte)v); }
      return this;
    }
    public Table U32(params long[] values) {
      foreach (var v in values) U16((int)(v >> 16) & 0xFFFF, (int)v & 0xFFFF);
      return this;
    }
  }

  public static byte[] Write(string family, string license, SortedDictionary<int, Glyph> letters, Dictionary<(char, char), int> kerning) {
    // Glyph 0 is the box of the missing characters.
    var glyphs = new List<Glyph> { new(500, [[(60, 0), (60, 700), (440, 700), (440, 0)], [(120, 60), (380, 60), (380, 640), (120, 640)]]) };
    var index = new Dictionary<int, int>();
    foreach (var (code, glyph) in letters) {
      index[code] = glyphs.Count;
      glyphs.Add(glyph);
    }

    var (glyf, loca, hmtx) = (new Table(), new Table(), new Table());
    int minX = 0, minY = 0, maxX = 0, maxY = 0, maxPoints = 0, maxContours = 0, maxAdvance = 0;
    foreach (var glyph in glyphs) {
      loca.U32(glyf.Length);
      var contours = glyph.Contours.Select(c => c.Select(p => (X: (int)Math.Round(p.X), Y: (int)Math.Round(p.Y))).ToArray()).ToList();
      var points = contours.SelectMany(c => c).ToList();
      var (left, bottom, right, top) = points.Count == 0 ? (0, 0, 0, 0) : (points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));
      hmtx.U16(glyph.Advance, left);
      maxAdvance = Math.Max(maxAdvance, glyph.Advance);
      if (points.Count == 0) continue;

      (minX, minY, maxX, maxY) = (Math.Min(minX, left), Math.Min(minY, bottom), Math.Max(maxX, right), Math.Max(maxY, top));
      (maxPoints, maxContours) = (Math.Max(maxPoints, points.Count), Math.Max(maxContours, contours.Count));
      glyf.U16(contours.Count, left, bottom, right, top);
      var end = -1;
      foreach (var contour in contours) glyf.U16(end += contour.Length);
      glyf.U16(0);
      // Every point lies on the outline; the first flag also tells the rasterizer that contours overlap.
      for (var i = 0; i < points.Count; i++) glyf.Bytes((byte)(i == 0 ? 0x41 : 0x01));
      var x = 0;
      foreach (var p in points) { glyf.U16(p.X - x); x = p.X; }
      var y = 0;
      foreach (var p in points) { glyf.U16(p.Y - y); y = p.Y; }
      while (glyf.Length % 4 != 0) glyf.Bytes(0);
    }
    loca.U32(glyf.Length);

    var tables = new SortedDictionary<string, byte[]>(StringComparer.Ordinal) {
      ["OS/2"] = new Table()
        .U16(4, letters.Count == 0 ? 0 : (int)letters.Values.Average(g => g.Advance), 700, 5, 0, 650, 600, 0, 75, 650, 600, 0, 350, 50, 300, 0)
        .Bytes(2, 0, 8, 3, 2, 0, 0, 0, 0, 0).U32(0x00000003, 0, 0, 0).Bytes("OPLY"u8.ToArray())
        .U16(0x00A0, letters.Keys.First(), letters.Keys.Last(), ASCENT, -DESCENT, 0, ASCENT, DESCENT).U32(1, 0).U16(560, 700, 0, 32, 2).ToArray(),
      ["cmap"] = CharacterMap(index),
      ["glyf"] = glyf.ToArray(),
      ["head"] = new Table().U32(0x00010000, 0x00010000, 0, 0x5F0F3CF5).U16(0x000B, EM).U32(0, 0, 0, 0).U16(minX, minY, maxX, maxY, 1, 8, 2, 1, 0).ToArray(),
      ["hhea"] = new Table().U32(0x00010000).U16(ASCENT, -DESCENT, 0, maxAdvance, minX, 0, maxX, 1, 0, 0, 0, 0, 0, 0, 0, glyphs.Count).ToArray(),
      ["hmtx"] = hmtx.ToArray(),
      ["kern"] = Kerning(kerning, index),
      ["loca"] = loca.ToArray(),
      ["maxp"] = new Table().U32(0x00010000).U16(glyphs.Count, maxPoints, maxContours, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0).ToArray(),
      ["name"] = Names(family, license),
      ["post"] = new Table().U32(0x00030000, 0).U16(-100, 50).U32(0, 0, 0, 0, 0).ToArray(),
    };
    return Assemble(tables);
  }

  private static byte[] CharacterMap(Dictionary<int, int> index) {
    var codes = index.Keys.Order().ToList();
    var runs = new List<(int From, int To)>();
    foreach (var code in codes) {
      if (runs.Count > 0 && runs[^1].To == code - 1) runs[^1] = (runs[^1].From, code);
      else runs.Add((code, code));
    }
    runs.Add((0xFFFF, 0xFFFF));
    var (selector, range) = Search(runs.Count);
    var map = new Table().U16(4, 16 + (runs.Count * 8), 0, runs.Count * 2, range * 2, selector, (runs.Count - range) * 2);
    foreach (var run in runs) map.U16(run.To);
    map.U16(0);
    foreach (var run in runs) map.U16(run.From);
    foreach (var run in runs) map.U16(run.From == 0xFFFF ? 1 : (index[run.From] - run.From) & 0xFFFF);
    foreach (var _ in runs) map.U16(0);
    return new Table().U16(0, 2).U16(0, 3).U32(20).U16(3, 1).U32(20).Bytes(map.ToArray()).ToArray();
  }

  private static byte[] Kerning(Dictionary<(char Left, char Right), int> pairs, Dictionary<int, int> index) {
    var sorted = pairs.Where(p => index.ContainsKey(p.Key.Left) && index.ContainsKey(p.Key.Right))
      .Select(p => (Left: index[p.Key.Left], Right: index[p.Key.Right], p.Value)).OrderBy(p => (p.Left << 16) | p.Right).ToList();
    var (selector, range) = Search(sorted.Count);
    var table = new Table().U16(0, 1, 0, 14 + (sorted.Count * 6), 1, sorted.Count, range * 6, selector, (sorted.Count - range) * 6);
    foreach (var (left, right, value) in sorted) table.U16(left, right, value);
    return table.ToArray();
  }

  private static (int Selector, int Range) Search(int count) {
    var selector = 0;
    while (2 << selector <= count) selector++;
    return (selector, 1 << selector);
  }

  private static byte[] Names(string family, string license) {
    var records = new (int Id, string Text)[] {
      (1, family), (2, "Regular"), (3, family + " 1.0"), (4, family), (5, "Version 1.0"), (6, family.Replace(" ", "")), (13, license),
    };
    var (header, text) = (new Table().U16(0, records.Length, 6 + (records.Length * 12)), new Table());
    foreach (var (id, value) in records) {
      var data = Encoding.BigEndianUnicode.GetBytes(value);
      header.U16(3, 1, 0x409, id, data.Length, text.Length);
      text.Bytes(data);
    }
    return header.Bytes(text.ToArray()).ToArray();
  }

  private static byte[] Assemble(SortedDictionary<string, byte[]> tables) {
    var (selector, range) = Search(tables.Count);
    var header = new Table().U32(0x00010000).U16(tables.Count, range * 16, selector, (tables.Count - range) * 16);
    var offset = 12 + (tables.Count * 16);
    var body = new Table();
    var headAt = 0;
    foreach (var (tag, data) in tables) {
      if (tag == "head") headAt = offset + body.Length;
      header.Bytes(Encoding.ASCII.GetBytes(tag)).U32(Checksum(data), offset + body.Length, data.Length);
      body.Bytes(data);
      while (body.Length % 4 != 0) body.Bytes(0);
    }
    var file = header.Bytes(body.ToArray()).ToArray();
    BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(headAt + 8), unchecked(0xB1B0AFBA - (uint)Checksum(file)));
    return file;
  }

  private static long Checksum(byte[] data) {
    var sum = 0u;
    for (var i = 0; i < data.Length; i += 4) {
      var word = 0u;
      for (var k = 0; k < 4; k++) word = (word << 8) | (i + k < data.Length ? data[i + k] : 0u);
      sum = unchecked(sum + word);
    }
    return sum;
  }
}
