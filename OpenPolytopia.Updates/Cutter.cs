namespace OpenPolytopia.Updates;

using System.Buffers;

/// <summary>
/// Cuts files where their content says so and not at every so many bytes: whatever is the same in two versions of a file
/// becomes the same pieces, also when something before it has got longer. It's FastCDC, with a rolling hash that only remembers
/// the last 64 bytes. The numbers here must never change: old and new versions of the game have to cut in the same places.
/// </summary>
public static class Cutter {
  /// <summary>No piece is smaller, unless the file ends, and none is larger.</summary>
  public const int LEAST = 16 * 1024, MOST = 256 * 1024;
  /// <summary>Most pieces are about as large as this.</summary>
  public const int USUAL = 64 * 1024;

  /// <summary>Before the usual size it's harder to find a place to cut, and after it easier: the pieces are more alike.</summary>
  private const int STRICT = 64 - 18, LOOSE = 64 - 14;
  private const ulong SEED = 0x4F70656E506F6C79;

  private static readonly ulong[] _gear = MakeGear();

  /// <summary>A random number for every byte, always the same ones.</summary>
  private static ulong[] MakeGear() {
    var (gear, state) = (new ulong[256], SEED);
    for (var i = 0; i < gear.Length; i++) {
      var next = state = unchecked(state + 0x9E3779B97F4A7C15);
      next = unchecked((next ^ (next >> 30)) * 0xBF58476D1CE4E5B9);
      next = unchecked((next ^ (next >> 27)) * 0x94D049BB133111EB);
      gear[i] = next ^ (next >> 31);
    }
    return gear;
  }

  /// <summary>How long the first piece of some data is. It's only sure if there are at least <see cref="MOST"/> bytes, or if the file ends there.</summary>
  public static int Cut(ReadOnlySpan<byte> data) {
    if (data.Length <= LEAST) return data.Length;
    var gear = _gear;
    var (end, print, at) = (Math.Min(data.Length, MOST), 0ul, LEAST);
    for (var usual = Math.Min(end, USUAL); at < usual; at++) {
      print = unchecked((print << 1) + gear[data[at]]);
      if (print >> STRICT == 0) return at + 1;
    }
    for (; at < end; at++) {
      print = unchecked((print << 1) + gear[data[at]]);
      if (print >> LOOSE == 0) return at + 1;
    }
    return end;
  }

  /// <summary>What to do with a piece: where it is in the file, and what's in it. The bytes are only there during the call.</summary>
  public delegate void Taker(long offset, ReadOnlySpan<byte> piece);

  /// <summary>Cuts everything there is to read.</summary>
  public static void Cut(Stream file, Taker take, CancellationToken stop = default) {
    var buffer = ArrayPool<byte>.Shared.Rent(MOST * 4);
    try {
      var (from, to, offset, isOver) = (0, 0, 0L, false);
      while (true) {
        if (!isOver && to - from < MOST) {
          stop.ThrowIfCancellationRequested();
          buffer.AsSpan(from, to - from).CopyTo(buffer);
          (from, to) = (0, to - from);
          var read = file.ReadAtLeast(buffer.AsSpan(to), MOST, throwOnEndOfStream: false);
          isOver = read < MOST;
          to += read;
        }
        if (from == to) return;
        var length = Cut(buffer.AsSpan(from, to - from));
        take(offset, buffer.AsSpan(from, length));
        (from, offset) = (from + length, offset + length);
      }
    }
    finally { ArrayPool<byte>.Shared.Return(buffer); }
  }
}
