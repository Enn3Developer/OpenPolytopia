namespace OpenPolytopia.Server;

using System.Buffers.Binary;
using System.IO.Compression;

/// <summary>
/// Makes things small that nobody needs right now: a match is a fifth of what it was. The database is full of them, so whoever finds a better
/// way takes another number, and can still open the old ones.
/// </summary>
internal static class Press {
  private const byte BROTLI = 1;
  private const int HEADER = 1 + sizeof(int);
  /// <summary>Better ones take several times as long, and save next to nothing.</summary>
  private const int QUALITY = 1, WINDOW = 18;
  /// <summary>No match gets anywhere near this. Whoever says so has something else in mind.</summary>
  private const int LONGEST = 64 * 1024 * 1024;

  public static byte[] Fold(ReadOnlySpan<byte> bytes) {
    var folded = new byte[HEADER + BrotliEncoder.GetMaxCompressedLength(bytes.Length)];
    folded[0] = BROTLI;
    BinaryPrimitives.WriteInt32LittleEndian(folded.AsSpan(1), bytes.Length);
    if (!BrotliEncoder.TryCompress(bytes, folded.AsSpan(HEADER), out var length, QUALITY, WINDOW))
      throw new InvalidOperationException("There is always enough room");
    return folded[..(HEADER + length)];
  }

  public static byte[] Unfold(ReadOnlySpan<byte> folded) {
    if (folded.Length < HEADER || folded[0] != BROTLI) throw new InvalidDataException("Nobody has folded this");
    var length = BinaryPrimitives.ReadInt32LittleEndian(folded[1..]);
    if (length is < 0 or > LONGEST) throw new InvalidDataException("Nothing here is that long");
    var bytes = new byte[length];
    if (!BrotliDecoder.TryDecompress(folded[HEADER..], bytes, out var written) || written != length)
      throw new InvalidDataException("Some of it is missing");
    return bytes;
  }
}
