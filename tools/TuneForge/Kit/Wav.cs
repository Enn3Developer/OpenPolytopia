namespace TuneForge.Kit;

using System.Text;

/// <summary>Writes 16 bit stereo WAV files.</summary>
public static class Wav {
  private const int CHANNELS = 2;
  private const int BYTES = 2;

  /// <param name="left">The samples of the left channel, between -1 and 1.</param>
  /// <param name="right">The samples of the right channel, as many as the others.</param>
  /// <param name="loops">Whether to write in the file that it goes round and round, which Godot understands.</param>
  /// <param name="tags">What the file says about itself: INAM is its title, IART who made it, ICOP the rights.</param>
  public static byte[] Encode(float[] left, float[] right, bool loops, params (string Id, string Text)[] tags) {
    var size = left.Length * CHANNELS * BYTES;
    using var stream = new MemoryStream(size + 1024);
    using var file = new BinaryWriter(stream);
    file.Write("RIFF"u8);
    file.Write(0);
    file.Write("WAVEfmt "u8);
    file.Write(16);
    file.Write((short)1);
    file.Write((short)CHANNELS);
    file.Write(Sound.RATE);
    file.Write(Sound.RATE * CHANNELS * BYTES);
    file.Write((short)(CHANNELS * BYTES));
    file.Write((short)(BYTES * 8));
    file.Write("data"u8);
    file.Write(size);
    // A little noise, smaller than anybody can hear, hides the steps of 16 bit rounding where the music fades away.
    var dice = new Dice(16);
    for (var i = 0; i < left.Length; i++) {
      foreach (var sample in (ReadOnlySpan<float>)[left[i], right[i]]) {
        var value = (sample * 32767.0) + dice.Next() - dice.Next();
        file.Write((short)Math.Clamp(Math.Round(value), short.MinValue, short.MaxValue));
      }
    }
    if (loops) WriteLoop(file, left.Length);
    if (tags.Length > 0) WriteTags(file, tags);
    // Everything after the first eight bytes counts.
    file.Flush();
    stream.Position = 4;
    file.Write((int)stream.Length - 8);
    file.Flush();
    return stream.ToArray();
  }

  /// <summary>The "sampler" chunk: one loop over the whole file, forever.</summary>
  private static void WriteLoop(BinaryWriter file, int samples) {
    file.Write("smpl"u8);
    file.Write(60);
    foreach (var value in (ReadOnlySpan<int>)[0, 0, 1_000_000_000 / Sound.RATE, 60, 0, 0, 0, 1, 0]) file.Write(value);
    foreach (var value in (ReadOnlySpan<int>)[0, 0, 0, samples - 1, 0, 0]) file.Write(value);
  }

  /// <summary>The "info" list. Every text ends with a zero, or with two so that its length is even: no reader can trip on it.</summary>
  private static void WriteTags(BinaryWriter file, (string Id, string Text)[] tags) {
    var texts = tags.Select(t => (t.Id, Bytes: Encoding.ASCII.GetBytes(t.Text + (t.Text.Length % 2 == 0 ? "\0\0" : "\0")))).ToArray();
    file.Write("LIST"u8);
    file.Write(4 + texts.Sum(t => 8 + t.Bytes.Length));
    file.Write("INFO"u8);
    foreach (var (id, bytes) in texts) {
      file.Write(Encoding.ASCII.GetBytes(id));
      file.Write(bytes.Length);
      file.Write(bytes);
    }
  }
}
