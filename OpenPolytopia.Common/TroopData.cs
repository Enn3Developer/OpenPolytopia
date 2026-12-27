namespace OpenPolytopia.Common;

using System.Runtime.CompilerServices;

/// <summary>Bit-packed 32-bit troop instance state.</summary>
public struct TroopData {
  private const int VETERAN_POSITION = 31;
  private const int ATTACKED_POSITION = 30;
  private const int MOVED_POSITION = 29;
  private const int CITY_POSITION = 21;
  private const int HP_POSITION = 13;
  private const int TYPE_POSITION = 5;
  private const int PLAYER_POSITION = 0;

  private const int ONE_BIT = 1;
  private const int FIVE_BITS = 31;
  private const int EIGHT_BITS = 255;

  private uint _inner;

  public bool Veteran {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(ONE_BIT, VETERAN_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value.ToUInt(), ONE_BIT, VETERAN_POSITION);
  }

  public bool Attacked {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(ONE_BIT, ATTACKED_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value.ToUInt(), ONE_BIT, ATTACKED_POSITION);
  }

  public bool Moved {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(ONE_BIT, MOVED_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value.ToUInt(), ONE_BIT, MOVED_POSITION);
  }

  public uint City {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(EIGHT_BITS, CITY_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value, EIGHT_BITS, CITY_POSITION);
  }

  public uint Hp {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(EIGHT_BITS, HP_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value, EIGHT_BITS, HP_POSITION);
  }

  public TroopType Type {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => (TroopType)_inner.GetBits(EIGHT_BITS, TYPE_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits((uint)value, EIGHT_BITS, TYPE_POSITION);
  }

  public uint Player {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(FIVE_BITS, PLAYER_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value, FIVE_BITS, PLAYER_POSITION);
  }

  public uint Raw {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner = value;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ResetActions() {
    Attacked = false;
    Moved = false;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool IsValid() => _inner != 0;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Delete() => _inner = 0;
}
