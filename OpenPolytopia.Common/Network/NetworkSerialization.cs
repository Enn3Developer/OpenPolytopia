namespace OpenPolytopia.Common.Network;

using System.Text;
using Godot;

// Big-endian network byte order; every Deserialize/Read advances index.

public static class BoolSerialization {
  public static void Serialize(this bool value, List<byte> bytes) => bytes.Add((byte)value.ToUInt());
  public static void Deserialize(this ref bool value, byte[] bytes, ref uint index) => value = Read(bytes, ref index);
  public static bool Read(byte[] bytes, ref uint index) => bytes[index++] == 1;
}

public static class ByteSerialization {
  public static void Serialize(this byte value, List<byte> bytes) => bytes.Add(value);
  public static void Deserialize(this ref byte value, byte[] bytes, ref uint index) => value = Read(bytes, ref index);
  public static byte Read(byte[] bytes, ref uint index) => bytes[index++];
}

public static class SByteSerialization {
  public static void Serialize(this sbyte value, List<byte> bytes) => bytes.Add(unchecked((byte)value));
  public static void Deserialize(this ref sbyte value, byte[] bytes, ref uint index) => value = Read(bytes, ref index);
  public static sbyte Read(byte[] bytes, ref uint index) => unchecked((sbyte)bytes[index++]);
}

public static class ShortSerialization {
  public static void Serialize(this short value, List<byte> bytes) => unchecked((ushort)value).Serialize(bytes);
  public static void Deserialize(this ref short value, byte[] bytes, ref uint index) => value = Read(bytes, ref index);
  public static short Read(byte[] bytes, ref uint index) => unchecked((short)UShortSerialization.Read(bytes, ref index));
}

public static class UShortSerialization {
  public static void Serialize(this ushort value, List<byte> bytes) {
    bytes.Add((byte)(value >> 8));
    bytes.Add((byte)value);
  }
  public static void Deserialize(this ref ushort value, byte[] bytes, ref uint index) => value = Read(bytes, ref index);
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
  public static byte[] Serialize(this uint value) =>
    [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];
  public static void Deserialize(this ref uint value, byte[] bytes, ref uint index) => value = Read(bytes, ref index);
  public static uint Read(byte[] bytes, ref uint index) {
    var value = ((uint)bytes[index] << 24) | ((uint)bytes[index + 1] << 16) |
                ((uint)bytes[index + 2] << 8) | bytes[index + 3];
    index += 4;
    return value;
  }
}

public static class ULongSerialization {
  public static void Serialize(this ulong value, List<byte> bytes) {
    for (var shift = 56; shift >= 0; shift -= 8) bytes.Add((byte)(value >> shift));
  }
  public static void Deserialize(this ref ulong value, byte[] bytes, ref uint index) => value = Read(bytes, ref index);
  public static ulong Read(byte[] bytes, ref uint index) {
    var value = 0ul;
    for (var i = 0; i < 8; i++) value = (value << 8) | bytes[index++];
    return value;
  }
}

public static class LongSerialization {
  public static void Serialize(this long value, List<byte> bytes) => unchecked((ulong)value).Serialize(bytes);
  public static void Deserialize(this ref long value, byte[] bytes, ref uint index) => value = Read(bytes, ref index);
  public static long Read(byte[] bytes, ref uint index) => unchecked((long)ULongSerialization.Read(bytes, ref index));
}

public static class IntSerialization {
  public static void Serialize(this int value, List<byte> bytes) => ((uint)value).Serialize(bytes);
  public static void Deserialize(this ref int value, byte[] bytes, ref uint index) => value = Read(bytes, ref index);
  public static int Read(byte[] bytes, ref uint index) => (int)UIntSerialization.Read(bytes, ref index);
}

public static class Vector2ISerialization {
  public static void Serialize(this Vector2I value, List<byte> bytes) {
    value.X.Serialize(bytes);
    value.Y.Serialize(bytes);
  }
  public static void Deserialize(this ref Vector2I value, byte[] bytes, ref uint index) => value = Read(bytes, ref index);
  public static Vector2I Read(byte[] bytes, ref uint index) =>
    new(IntSerialization.Read(bytes, ref index), IntSerialization.Read(bytes, ref index));
}

public static class StringSerialization {
  public static void Serialize(this string value, List<byte> bytes) {
    var encoded = Encoding.UTF8.GetBytes(value);
    ((uint)encoded.Length).Serialize(bytes);
    bytes.AddRange(encoded);
  }
  public static string Read(byte[] bytes, ref uint index) {
    var length = UIntSerialization.Read(bytes, ref index);
    var value = Encoding.UTF8.GetString(bytes, (int)index, (int)length);
    index += length;
    return value;
  }
}

public static class ListSerialization {
  public static void Serialize<T>(this List<T> list, List<byte> bytes) where T : INetworkSerializable {
    ((uint)list.Count).Serialize(bytes);
    foreach (var element in list) element.Serialize(bytes);
  }
  public static void Deserialize<T>(this List<T> list, byte[] bytes, ref uint index)
    where T : INetworkSerializable, new() {
    var length = UIntSerialization.Read(bytes, ref index);
    for (var i = 0; i < length; i++) {
      var value = new T();
      value.Deserialize(bytes, ref index);
      list.Add(value);
    }
  }
}

public static class ByteArraySerialization {
  public static void Serialize(this byte[] values, List<byte> bytes) {
    ((uint)values.Length).Serialize(bytes);
    bytes.AddRange(values);
  }
  public static byte[] Read(byte[] bytes, ref uint index) {
    var length = UIntSerialization.Read(bytes, ref index);
    if (length > bytes.Length - index)
      throw new ArgumentOutOfRangeException(nameof(bytes), length, "the array length exceeds the remaining bytes");
    var values = length == 0 ? [] : bytes.AsSpan((int)index, (int)length).ToArray();
    index += length;
    return values;
  }
}

public static class UIntArraySerialization {
  public static void Serialize(this uint[] values, List<byte> bytes) {
    ((uint)values.Length).Serialize(bytes);
    foreach (var value in values) value.Serialize(bytes);
  }
  public static uint[] Read(byte[] bytes, ref uint index) {
    var length = UIntSerialization.Read(bytes, ref index);
    if (length > (bytes.Length - index) / sizeof(uint))
      throw new ArgumentOutOfRangeException(nameof(bytes), length, "the array length exceeds the remaining bytes");
    var values = new uint[length];
    for (var i = 0; i < length; i++) values[i] = UIntSerialization.Read(bytes, ref index);
    return values;
  }
}

public static class ULongArraySerialization {
  public static void Serialize(this ulong[] values, List<byte> bytes) {
    ((uint)values.Length).Serialize(bytes);
    foreach (var value in values) value.Serialize(bytes);
  }
  public static ulong[] Read(byte[] bytes, ref uint index) {
    var length = UIntSerialization.Read(bytes, ref index);
    if (length > (bytes.Length - index) / sizeof(ulong))
      throw new ArgumentOutOfRangeException(nameof(bytes), length, "the array length exceeds the remaining bytes");
    var values = new ulong[length];
    for (var i = 0; i < length; i++) values[i] = ULongSerialization.Read(bytes, ref index);
    return values;
  }
}

public static class StringListSerialization {
  public static void Serialize(this List<string> list, List<byte> bytes) {
    ((uint)list.Count).Serialize(bytes);
    foreach (var value in list) value.Serialize(bytes);
  }
  public static void Deserialize(this List<string> list, byte[] bytes, ref uint index) {
    var length = UIntSerialization.Read(bytes, ref index);
    if (length > (bytes.Length - index) / sizeof(uint))
      throw new ArgumentOutOfRangeException(nameof(bytes), length, "the list length exceeds the remaining bytes");
    for (var i = 0; i < length; i++) list.Add(StringSerialization.Read(bytes, ref index));
  }
}
