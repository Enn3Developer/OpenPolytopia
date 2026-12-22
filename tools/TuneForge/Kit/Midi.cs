namespace TuneForge.Kit;

using System.Buffers.Binary;
using System.Text;
using TuneForge.Score;

/// <summary>
/// Writes the score of a tune as a standard MIDI file: any music program opens it, so that whoever wants to rearrange the
/// piece with real instruments has the notes to begin with.
/// </summary>
public static class Midi {
  private const int TICKS = 480;

  public static byte[] Encode(Tune tune) {
    var tracks = new List<byte[]> { Conductor(tune) };
    var channel = 0;
    foreach (var part in tune.Parts) {
      // The tenth channel belongs to the drums.
      if (part.Voice.Bank == 128) tracks.Add(Track(part, 9));
      else tracks.Add(Track(part, channel < 9 ? channel++ : ++channel));
    }
    using var file = new MemoryStream();
    file.Write("MThd"u8);
    file.Write(Big(6, 4));
    file.Write([.. Big(1, 2), .. Big(tracks.Count, 2), .. Big(TICKS, 2)]);
    foreach (var track in tracks) {
      file.Write("MTrk"u8);
      file.Write(Big(track.Length, 4));
      file.Write(track);
    }
    return file.ToArray();
  }

  private static byte[] Conductor(Tune tune) {
    var micros = (int)Math.Round(60_000_000 / tune.Tempo);
    return [
      0, 0xFF, 0x03, (byte)tune.Title.Length, .. Encoding.ASCII.GetBytes(tune.Title),
      0, 0xFF, 0x51, 3, .. Big(micros, 3),
      0, 0xFF, 0x58, 4, (byte)tune.BeatsPerBar, 2, 24, 8,
      0, 0xFF, 0x2F, 0,
    ];
  }

  private static byte[] Track(Part part, int channel) {
    var events = new List<(int Tick, int Order, byte[] Data)>();
    foreach (var note in part.Notes) {
      var (on, off) = ((int)Math.Round(note.Beat * TICKS), (int)Math.Round((note.Beat + note.Length) * TICKS));
      var velocity = (byte)Math.Clamp(note.Force * 80, 1, 127);
      events.Add((on, 1, [(byte)(0x90 | (channel & 15)), (byte)note.Pitch, velocity]));
      events.Add((Math.Max(on + 1, off), 0, [(byte)(0x80 | (channel & 15)), (byte)note.Pitch, 0]));
    }
    var bytes = new List<byte> { 0, 0xFF, 0x03, (byte)part.Name.Length };
    bytes.AddRange(Encoding.ASCII.GetBytes(part.Name));
    bytes.AddRange([0, (byte)(0xC0 | (channel & 15)), (byte)part.Voice.Program]);
    var last = 0;
    foreach (var (tick, _, data) in events.OrderBy(e => e.Tick).ThenBy(e => e.Order)) {
      bytes.AddRange(Varying(tick - last));
      bytes.AddRange(data);
      last = tick;
    }
    bytes.AddRange([0, 0xFF, 0x2F, 0]);
    return [.. bytes];
  }

  private static byte[] Big(int value, int size) {
    var bytes = new byte[4];
    BinaryPrimitives.WriteInt32BigEndian(bytes, value);
    return bytes[(4 - size)..];
  }

  private static IEnumerable<byte> Varying(int value) {
    for (var shift = 21; shift > 0; shift -= 7) {
      if (value >> shift != 0) yield return (byte)(((value >> shift) & 0x7F) | 0x80);
    }
    yield return (byte)(value & 0x7F);
  }
}
