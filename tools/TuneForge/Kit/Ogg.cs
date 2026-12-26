namespace TuneForge.Kit;

using System.Buffers.Binary;
using System.Text;

/// <summary>
/// Ogg files: a row of pages, each with the number of the stream it belongs to. A movie has one stream for its pictures and
/// one for its sound, and the second one alone is already a good sound file: all it takes is to put its pages one after the
/// other, count them again and write on the first ones what the music is called.
/// </summary>
public static class Ogg {
  private const int HEADER = 27;
  private const int CONTINUES = 1, FIRST = 2, LAST = 4;
  private const int WHOLE = 255;
  private static readonly uint[] _checks = [.. Enumerable.Range(0, 256).Select(i => {
    var check = (uint)i << 24;
    for (var bit = 0; bit < 8; bit++) check = (check << 1) ^ ((check & 0x80000000) != 0 ? 0x04C11DB7u : 0);
    return check;
  })];

  /// <summary>A piece of a stream. A package longer than a page goes on in the next one.</summary>
  /// <param name="Kind">Whether it goes on from the page before, and whether it is the first or the last of its stream.</param>
  /// <param name="Time">Samples that have been heard when it is over, or -1 if no package ends in it.</param>
  /// <param name="Stream">Which stream it belongs to.</param>
  /// <param name="Sizes">Sizes of its pieces: a package is over with the first one shorter than 255.</param>
  /// <param name="Body">What is in it.</param>
  private sealed record Page(int Kind, long Time, uint Stream, byte[] Sizes, byte[] Body);

  /// <summary>Takes the sound out of a movie, or out of any Ogg file with a Vorbis stream in it.</summary>
  /// <param name="movie">The whole file.</param>
  /// <param name="comments">What the new file says about itself: TITLE, ARTIST and so on.</param>
  public static byte[] SoundOf(byte[] movie, params (string Name, string Text)[] comments) {
    var pages = Pages(movie).ToList();
    var first = pages.Find(p => (p.Kind & FIRST) != 0 && Says(p.Body, 1)) ?? throw new InvalidDataException("There is no Vorbis sound in this file");
    var sound = pages.FindAll(p => p.Stream == first.Stream);

    // Three packages come before the music: what kind of sound it is, the comments, and how to read all the rest.
    var opening = new List<byte[]>();
    var package = new List<byte>();
    var music = 0;
    for (; opening.Count < 3 && music < sound.Count; music++) {
      var (page, at) = (sound[music], 0);
      foreach (var size in page.Sizes) {
        package.AddRange(page.Body.AsSpan(at, size));
        at += size;
        if (size == WHOLE) continue;
        opening.Add([.. package]);
        package.Clear();
      }
    }
    if (opening.Count != 3 || !Says(opening[1], 3) || !Says(opening[2], 5)) throw new InvalidDataException("The Vorbis sound of this file is damaged");
    opening[1] = Comments(opening[1], comments);

    using var file = new MemoryStream(movie.Length);
    var count = 0;
    foreach (var page in Bind(opening[..1], first.Stream, FIRST).Concat(Bind(opening[1..], first.Stream, 0)).Concat(sound.Skip(music))) Write(file, page, count++);
    return file.ToArray();
  }

  private static IEnumerable<Page> Pages(byte[] file) {
    for (var at = 0; at < file.Length;) {
      if (at + HEADER > file.Length || !file.AsSpan(at, 4).SequenceEqual("OggS"u8)) throw new InvalidDataException("This is not an Ogg file, or it is cut short");
      var sizes = file.AsSpan(at + HEADER, file[at + 26]).ToArray();
      var (body, length) = (at + HEADER + sizes.Length, sizes.Sum(s => s));
      yield return new Page(file[at + 5], BinaryPrimitives.ReadInt64LittleEndian(file.AsSpan(at + 6)), BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(at + 14)),
        sizes, file.AsSpan(body, length).ToArray());
      at = body + length;
    }
  }

  /// <summary>Divides some packages into pages. No music in them: the time on each is zero.</summary>
  private static IEnumerable<Page> Bind(List<byte[]> packages, uint stream, int kind) {
    var sizes = packages.SelectMany(p => Enumerable.Repeat((byte)WHOLE, p.Length / WHOLE).Append((byte)(p.Length % WHOLE))).ToArray();
    var body = packages.SelectMany(p => p).ToArray();
    for (int from = 0, at = 0; from < sizes.Length; from += WHOLE) {
      var here = sizes[from..Math.Min(from + WHOLE, sizes.Length)];
      var length = here.Sum(s => s);
      var goesOn = from > 0 && sizes[from - 1] == WHOLE ? CONTINUES : 0;
      yield return new Page(kind | goesOn, here.All(s => s == WHOLE) ? -1 : 0, stream, here, body[at..(at + length)]);
      at += length;
    }
  }

  private static void Write(MemoryStream file, Page page, int count) {
    var header = new byte[HEADER + page.Sizes.Length];
    "OggS"u8.CopyTo(header);
    header[5] = (byte)page.Kind;
    BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(6), page.Time);
    BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(14), page.Stream);
    BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(18), count);
    header[26] = (byte)page.Sizes.Length;
    page.Sizes.CopyTo(header, HEADER);
    var check = 0u;
    foreach (var value in header.Concat(page.Body)) check = (check << 8) ^ _checks[(check >> 24) ^ value];
    BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(22), check);
    file.Write(header);
    file.Write(page.Body);
  }

  /// <summary>The second package of a stream, with other comments in it. Who made the encoder stays there.</summary>
  private static byte[] Comments(byte[] old, (string Name, string Text)[] comments) {
    var maker = old.AsSpan(7, 4 + BinaryPrimitives.ReadInt32LittleEndian(old.AsSpan(7)));
    using var stream = new MemoryStream();
    using var package = new BinaryWriter(stream);
    package.Write(old.AsSpan(0, 7));
    package.Write(maker);
    package.Write(comments.Length);
    foreach (var (name, text) in comments) {
      var line = Encoding.UTF8.GetBytes($"{name}={text}");
      package.Write(line.Length);
      package.Write(line);
    }
    package.Write((byte)1);
    package.Flush();
    return stream.ToArray();
  }

  /// <summary>Whether something is the opening package of a certain kind: 1, 3 or 5.</summary>
  private static bool Says(byte[] package, int kind) => package.Length > 7 && package[0] == kind && package.AsSpan(1, 6).SequenceEqual("vorbis"u8);
}
