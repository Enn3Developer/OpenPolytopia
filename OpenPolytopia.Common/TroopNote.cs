namespace OpenPolytopia.Common;

using System;
using System.Runtime.CompilerServices;
using Godot;

/// <summary>
/// What a troop carries along besides <see cref="TroopData"/>: its passenger, its kills, its growth, where it looks.
/// </summary>
public struct TroopNote {
  private const int CARRIED_POSITION = 0;
  private const int KILLS_POSITION = 8;
  private const int GROWTH_POSITION = 12;
  private const int SECOND_STRIKE_POSITION = 16;
  private const int TAIL_POSITION = 17;
  private const int FACING_POSITION = 22;
  private const int DRAGGED_POSITION = 26;
  private const int NAME_POSITION = 27;

  private const int ONE_BIT = 1;
  private const int FOUR_BITS = 15;
  private const int FIVE_BITS = 31;
  private const int EIGHT_BITS = 255;

  private uint _inner;

  /// <summary>The land unit a ship has on board.</summary>
  public TroopType? Carried {
    get => _inner.GetBits(EIGHT_BITS, CARRIED_POSITION) is > 0 and var raw ? (TroopType)(raw - 1) : null;
    set => _inner.SetBits(value is { } type ? (uint)type + 1 : 0, EIGHT_BITS, CARRIED_POSITION);
  }

  /// <summary>Enemies it has taken down, up to 15.</summary>
  public uint Kills {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(FOUR_BITS, KILLS_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(Math.Min(value, FOUR_BITS), FOUR_BITS, KILLS_POSITION);
  }

  /// <summary>Turns spent growing into the next form.</summary>
  public uint Growth {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(FOUR_BITS, GROWTH_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(Math.Min(value, FOUR_BITS), FOUR_BITS, GROWTH_POSITION);
  }

  /// <summary>Whether a unit that can do something else after a blow, strike again or blow itself up, has struck this turn.</summary>
  public bool StruckOnce {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(ONE_BIT, SECOND_STRIKE_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value.ToUInt(), ONE_BIT, SECOND_STRIKE_POSITION);
  }

  /// <summary>Segments behind a part of a centipede.</summary>
  public uint Tail {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(FIVE_BITS, TAIL_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(Math.Min(value, FIVE_BITS), FIVE_BITS, TAIL_POSITION);
  }

  /// <summary>
  /// The way of its last step or blow, one of <see cref="Compass.Points"/>; zero until there is one, see
  /// <see cref="Gameplay.MatchExtensions.FacingAt"/>.
  /// </summary>
  public Vector2I Facing {
    get => _inner.GetBits(FOUR_BITS, FACING_POSITION) is > 0 and <= 8 and var raw
      ? Compass.Points[raw - 1]
      : Vector2I.Zero;
    set => _inner.SetBits((uint)(Array.IndexOf(Compass.Points, value) + 1), FOUR_BITS, FACING_POSITION);
  }

  /// <summary>Whether it is a segment that goes wherever the part in front of it goes, and nowhere else.</summary>
  public bool Dragged {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(ONE_BIT, DRAGGED_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value.ToUInt(), ONE_BIT, DRAGGED_POSITION);
  }

  /// <summary>Which of the <see cref="VeteranNames"/> it has earned; 0 for none.</summary>
  public uint Name {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(FIVE_BITS, NAME_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(Math.Min(value, FIVE_BITS), FIVE_BITS, NAME_POSITION);
  }

  public uint Raw {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner = value;
  }
}
