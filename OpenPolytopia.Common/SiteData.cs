namespace OpenPolytopia.Common;

using System.Runtime.CompilerServices;

/// <summary>
/// What is written on a tile that isn't a city. Every kind of land has seven numbers for its buildings, and there are many more
/// things that one can put there; some of them also have an age, or a fruit on top.
/// </summary>
public struct SiteData : ITileCustomData {
  private const int BUILDING_POSITION = 0;
  private const int LEVEL_POSITION = 8;
  private const int DECAY_POSITION = 12;
  private const int NECTAR_POSITION = 13;
  private const int FROZEN_POSITION = 14;

  private const uint ONE_BIT = 1;
  private const uint FOUR_BITS = 15;
  private const uint EIGHT_BITS = 255;
  private const uint TEN_BITS = 1023;

  private uint _inner;

  /// <summary>The building of a tile whose own number only says that there is one.</summary>
  public BuildingType? Building {
    get => _inner.GetBits(EIGHT_BITS, BUILDING_POSITION) is > 0 and var raw ? (BuildingType)(raw - 1) : null;
    set => _inner.SetBits(value is { } type ? (uint)type + 1 : 0, EIGHT_BITS, BUILDING_POSITION);
  }

  /// <summary>How tall fungi are; 0 when nobody has written it down.</summary>
  public uint Level {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(FOUR_BITS, LEVEL_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value, FOUR_BITS, LEVEL_POSITION);
  }

  /// <summary>Whether what stands here will be gone at the end of the turn.</summary>
  public bool IsDecaying {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(ONE_BIT, DECAY_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value.ToUInt(), ONE_BIT, DECAY_POSITION);
  }

  /// <summary>The fruit that algae bring along, until somebody picks it.</summary>
  public bool HasNectar {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(ONE_BIT, NECTAR_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value.ToUInt(), ONE_BIT, NECTAR_POSITION);
  }

  /// <summary>
  /// The books of an ice bank: how many tiles are frozen, all over the world. Whoever owns it hasn't been everywhere, and wouldn't know
  /// otherwise.
  /// </summary>
  public uint Frozen {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(TEN_BITS, FROZEN_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value, TEN_BITS, FROZEN_POSITION);
  }

  public void FromULong(ulong value) => _inner = (uint)value;
  public ulong ToULong() => _inner;
}
