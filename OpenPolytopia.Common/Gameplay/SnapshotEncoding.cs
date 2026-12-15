namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Buffers.Binary;

/// <summary>Little-endian BLOB encoding for <see cref="GameSnapshot"/> arrays.</summary>
public static class SnapshotEncoding {
  public static byte[] PackTiles(ReadOnlySpan<ulong> tiles) {
    var bytes = new byte[tiles.Length * sizeof(ulong)];
    for (var i = 0; i < tiles.Length; i++)
      BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(i * sizeof(ulong)), tiles[i]);
    return bytes;
  }

  public static ulong[] UnpackTiles(ReadOnlySpan<byte> bytes) {
    if (bytes.Length % sizeof(ulong) != 0)
      throw new ArgumentException($"a tile blob is {sizeof(ulong)} bytes per tile, got {bytes.Length} bytes", nameof(bytes));
    var tiles = new ulong[bytes.Length / sizeof(ulong)];
    for (var i = 0; i < tiles.Length; i++)
      tiles[i] = BinaryPrimitives.ReadUInt64LittleEndian(bytes[(i * sizeof(ulong))..]);
    return tiles;
  }

  public static byte[] PackTroops(ReadOnlySpan<uint> troops) {
    var bytes = new byte[troops.Length * sizeof(uint)];
    for (var i = 0; i < troops.Length; i++)
      BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * sizeof(uint)), troops[i]);
    return bytes;
  }

  public static uint[] UnpackTroops(ReadOnlySpan<byte> bytes) {
    if (bytes.Length % sizeof(uint) != 0)
      throw new ArgumentException($"a troop blob is {sizeof(uint)} bytes per troop, got {bytes.Length} bytes", nameof(bytes));
    var troops = new uint[bytes.Length / sizeof(uint)];
    for (var i = 0; i < troops.Length; i++)
      troops[i] = BinaryPrimitives.ReadUInt32LittleEndian(bytes[(i * sizeof(uint))..]);
    return troops;
  }

  public static byte[] PackCityIndexes(ReadOnlySpan<uint> cityIndexes) => PackTroops(cityIndexes);
  public static uint[] UnpackCityIndexes(ReadOnlySpan<byte> bytes) => UnpackTroops(bytes);
}
