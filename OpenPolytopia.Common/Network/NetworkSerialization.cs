namespace OpenPolytopia.Common.Network;

using System.Text;
using Godot;

// How everything looks on the wire: the largest byte of a number goes first, and in front of whatever can be of any length goes how much of
// it there is. Whoever reads moves the index along.

public static class BoolSerialization {
  public static void Serialize(this bool value, List<byte> bytes) => bytes.Add(value ? (byte)1 : (byte)0);
  public static bool Read(byte[] bytes, ref uint index) => bytes[index++] == 1;
}

public static class ByteSerialization {
  public static void Serialize(this byte value, List<byte> bytes) => bytes.Add(value);
  public static byte Read(byte[] bytes, ref uint index) => bytes[index++];
}

public static class SByteSerialization {
  public static void Serialize(this sbyte value, List<byte> bytes) => bytes.Add(unchecked((byte)value));
  public static sbyte Read(byte[] bytes, ref uint index) => unchecked((sbyte)bytes[index++]);
}

public static class ShortSerialization {
  public static void Serialize(this short value, List<byte> bytes) => unchecked((ushort)value).Serialize(bytes);
  public static short Read(byte[] bytes, ref uint index) => unchecked((short)UShortSerialization.Read(bytes, ref index));
}

public static class UShortSerialization {
  public static void Serialize(this ushort value, List<byte> bytes) {
    bytes.Add((byte)(value >> 8));
    bytes.Add((byte)value);
  }

  public static ushort Read(byte[] bytes, ref uint index) {
    var value = (ushort)((bytes[index] << 8) | bytes[index + 1]);
    index += 2;
    return value;
  }
}

public static class UIntSerialization {
  public static void Serialize(this uint value, List<byte> bytes) {
    bytes.Add((byte)(value >> 24));
    bytes.Add((byte)(value >> 16));
    bytes.Add((byte)(value >> 8));
    bytes.Add((byte)value);
  }

  public static uint Read(byte[] bytes, ref uint index) {
    var value = ((uint)bytes[index] << 24) | ((uint)bytes[index + 1] << 16) | ((uint)bytes[index + 2] << 8) | bytes[index + 3];
    index += 4;
    return value;
  }
}

public static class IntSerialization {
  public static void Serialize(this int value, List<byte> bytes) => unchecked((uint)value).Serialize(bytes);
  public static int Read(byte[] bytes, ref uint index) => unchecked((int)UIntSerialization.Read(bytes, ref index));
}

public static class ULongSerialization {
  public static void Serialize(this ulong value, List<byte> bytes) {
    for (var shift = 56; shift >= 0; shift -= 8) bytes.Add((byte)(value >> shift));
  }

  public static ulong Read(byte[] bytes, ref uint index) {
    var value = 0ul;
    for (var i = 0; i < 8; i++) value = (value << 8) | bytes[index++];
    return value;
  }
}

public static class LongSerialization {
  public static void Serialize(this long value, List<byte> bytes) => unchecked((ulong)value).Serialize(bytes);
  public static long Read(byte[] bytes, ref uint index) => unchecked((long)ULongSerialization.Read(bytes, ref index));
}

public static class Vector2ISerialization {
  public static void Serialize(this Vector2I value, List<byte> bytes) {
    value.X.Serialize(bytes);
    value.Y.Serialize(bytes);
  }

  public static Vector2I Read(byte[] bytes, ref uint index) =>
    new(IntSerialization.Read(bytes, ref index), IntSerialization.Read(bytes, ref index));
}

public static class StringSerialization {
  public static void Serialize(this string value, List<byte> bytes) => Encoding.UTF8.GetBytes(value).Serialize(bytes);

  public static string Read(byte[] bytes, ref uint index) {
    var length = LengthSerialization.Read(bytes, ref index);
    index += length;
    return Encoding.UTF8.GetString(bytes, (int)(index - length), (int)length);
  }
}

/// <summary>How much of something comes next.</summary>
internal static class LengthSerialization {
  /// <param name="bytes">Where it's written.</param>
  /// <param name="index">Where it goes on.</param>
  /// <param name="size">How many bytes each of them takes at least: whoever announces more than there can be isn't believed.</param>
  public static uint Read(byte[] bytes, ref uint index, int size = 1) {
    var length = UIntSerialization.Read(bytes, ref index);
    if (length > (bytes.Length - index) / size)
      throw new ArgumentOutOfRangeException(nameof(bytes), length, "there are fewer bytes left than it says");
    return length;
  }
}

public static class ByteArraySerialization {
  public static void Serialize(this byte[] values, List<byte> bytes) {
    ((uint)values.Length).Serialize(bytes);
    bytes.AddRange(values);
  }

  public static byte[] Read(byte[] bytes, ref uint index) {
    var length = LengthSerialization.Read(bytes, ref index);
    index += length;
    return bytes[(int)(index - length)..(int)index];
  }
}

public static class UIntArraySerialization {
  public static void Serialize(this uint[] values, List<byte> bytes) {
    ((uint)values.Length).Serialize(bytes);
    foreach (var value in values) value.Serialize(bytes);
  }

  public static uint[] Read(byte[] bytes, ref uint index) {
    var values = new uint[LengthSerialization.Read(bytes, ref index, sizeof(uint))];
    for (var i = 0; i < values.Length; i++) values[i] = UIntSerialization.Read(bytes, ref index);
    return values;
  }
}

public static class ULongArraySerialization {
  public static void Serialize(this ulong[] values, List<byte> bytes) {
    ((uint)values.Length).Serialize(bytes);
    foreach (var value in values) value.Serialize(bytes);
  }

  public static ulong[] Read(byte[] bytes, ref uint index) {
    var values = new ulong[LengthSerialization.Read(bytes, ref index, sizeof(ulong))];
    for (var i = 0; i < values.Length; i++) values[i] = ULongSerialization.Read(bytes, ref index);
    return values;
  }
}

public static class UIntListSerialization {
  public static void Serialize(this List<uint> list, List<byte> bytes) {
    ((uint)list.Count).Serialize(bytes);
    foreach (var value in list) value.Serialize(bytes);
  }

  public static List<uint> Read(byte[] bytes, ref uint index) => [.. UIntArraySerialization.Read(bytes, ref index)];
}

public static class StringListSerialization {
  public static void Serialize(this List<string> list, List<byte> bytes) {
    ((uint)list.Count).Serialize(bytes);
    foreach (var value in list) value.Serialize(bytes);
  }

  public static List<string> Read(byte[] bytes, ref uint index) {
    var length = LengthSerialization.Read(bytes, ref index, sizeof(uint));
    var list = new List<string>((int)length);
    for (var i = 0; i < length; i++) list.Add(StringSerialization.Read(bytes, ref index));
    return list;
  }
}

public static class ListSerialization {
  public static void Serialize<T>(this List<T> list, List<byte> bytes) where T : INetworkSerializable {
    ((uint)list.Count).Serialize(bytes);
    foreach (var element in list) element.Serialize(bytes);
  }

  public static List<T> Read<T>(byte[] bytes, ref uint index) where T : INetworkSerializable, new() {
    var length = LengthSerialization.Read(bytes, ref index);
    List<T> list = [];
    for (var i = 0; i < length; i++) list.Add(WireSerialization.Read<T>(bytes, ref index));
    return list;
  }
}

/// <summary>Whatever knows by itself how it's written.</summary>
public static class WireSerialization {
  public static void Serialize<T>(T value, List<byte> bytes) where T : INetworkSerializable => value.Serialize(bytes);

  public static T Read<T>(byte[] bytes, ref uint index) where T : INetworkSerializable, new() {
    var value = new T();
    value.Deserialize(bytes, ref index);
    return value;
  }
}
