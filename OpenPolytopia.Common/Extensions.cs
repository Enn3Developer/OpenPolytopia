namespace OpenPolytopia;

using System.Runtime.CompilerServices;

public delegate void ActionRef<T>(ref T item);

public static class BooleanExtensions {
  [MethodImpl(MethodImplOptions.AggressiveInlining)] public static ulong ToULong(this bool value) => value ? 1ul : 0;
  [MethodImpl(MethodImplOptions.AggressiveInlining)] public static uint ToUInt(this bool value) => value ? 1u : 0;
  [MethodImpl(MethodImplOptions.AggressiveInlining)] public static int ToInt(this bool value) => value ? 1 : 0;
}

public static class ULongExtensions {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static ulong ClearBits(this ulong value, ulong bits, int position) => value & ~(bits << position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void SetBits(this ref ulong value, ulong data, ulong bits, int position) =>
    value = value.ClearBits(bits, position) | ((data & bits) << position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static ulong GetBits(this ulong value, ulong bits, int position) => (value >> position) & bits;
}

public static class UIntExtensions {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static uint ClearBits(this uint value, uint bits, int position) => value & ~(bits << position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void SetBits(this ref uint value, uint data, uint bits, int position) =>
    value = value.ClearBits(bits, position) | ((data & bits) << position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static uint GetBits(this uint value, uint bits, int position) => (value >> position) & bits;
}

public static class IntExtensions {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static int ClearBits(this int value, int bits, int position) => value & ~(bits << position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static void SetBits(this ref int value, int data, int bits, int position) =>
    value = value.ClearBits(bits, position) | ((data & bits) << position);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static int GetBits(this int value, int bits, int position) => (value >> position) & bits;
}
