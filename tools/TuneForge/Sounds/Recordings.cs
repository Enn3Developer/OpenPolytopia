namespace TuneForge.Sounds;

using System.Buffers.Binary;
using System.Reflection;
using TuneForge.Kit;

/// <summary>
/// Real things that somebody has put in front of a real microphone and given to everybody: pages, paper, water, dishes. Where
/// they come from is written in <c>Recordings/README.md</c>.
/// </summary>
public static class Recordings {
  private static readonly Dictionary<string, float[]> _opened = [];

  /// <summary>Copies a piece of a recording.</summary>
  /// <param name="name">Name of its file.</param>
  /// <param name="from">Where the piece begins, in seconds.</param>
  /// <param name="to">Where it ends, or where the recording does.</param>
  public static float[] Open(string name, double from, double to) {
    if (!_opened.TryGetValue(name, out var sound)) _opened[name] = sound = Read(name);
    return sound[Sound.Samples(from)..Math.Min(sound.Length, Sound.Samples(to))];
  }

  private static float[] Read(string name) {
    using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name) ?? throw new FileNotFoundException($"There is no recording called {name}");
    var file = new byte[stream.Length];
    stream.ReadExactly(file);
    for (var at = 12; at + 8 <= file.Length;) {
      var size = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(at + 4));
      var body = file.AsSpan(at + 8, Math.Min(size, file.Length - at - 8));
      if (file.AsSpan(at, 4).SequenceEqual("fmt "u8)) {
        var (channels, rate, bits) = (BinaryPrimitives.ReadInt16LittleEndian(body[2..]), BinaryPrimitives.ReadInt32LittleEndian(body[4..]), BinaryPrimitives.ReadInt16LittleEndian(body[14..]));
        if ((channels, rate, bits) != (1, Sound.RATE, 16)) throw new InvalidDataException($"{name} has to be mono, with 16 bits and {Sound.RATE} samples in a second");
      }
      else if (file.AsSpan(at, 4).SequenceEqual("data"u8)) {
        var sound = new float[body.Length / 2];
        for (var i = 0; i < sound.Length; i++) sound[i] = BinaryPrimitives.ReadInt16LittleEndian(body[(i * 2)..]) / 32768f;
        return sound;
      }
      // Chunks have an even length, even when they say that they don't.
      at += 8 + size + (size & 1);
    }
    throw new InvalidDataException($"{name} has no sound in it");
  }
}
