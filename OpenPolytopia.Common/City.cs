namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;

/// <summary>The cities and villages of a board. The first one has the number 1.</summary>
public class CityManager(Grid grid) {
  /// <summary>A tile has eight bits for the number of its city, and 0 is nobody's land.</summary>
  public const int MAX_CITIES = 255;

  private readonly List<uint> _cities = [];

  public IReadOnlyList<uint> Cities => _cities;

  public CityData this[uint id] {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => grid[_cities[(int)(id - 1)]].GetCustomData<CityData>();
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => grid.ModifyTile(_cities[(int)(id - 1)], (ref Tile tile) => tile.SetCustomData(value));
  }

  public uint GetIndex(uint id) => _cities[(int)(id - 1)];

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint RegisterCity(Vector2I position) => RegisterCity(grid.GridPositionToIndex(position));

  public uint RegisterCity(uint index) {
    if (_cities.Count == MAX_CITIES)
      throw new ArgumentOutOfRangeException(nameof(index), index, $"there is no room for more than {MAX_CITIES} cities");
    _cities.Add(index);
    grid.ModifyTile(index, (ref Tile tile) => {
      tile.City = _cities.Count;
      tile.SetCustomData(new CityData());
    });
    return (uint)_cities.Count;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ModifyCity(uint id, ActionRef<CityData> callback) {
    var cityData = grid[_cities[(int)(id - 1)]].GetCustomData<CityData>();
    callback(ref cityData);
    grid.ModifyTile(_cities[(int)(id - 1)], (ref Tile tile) => tile.SetCustomData(cityData));
  }
}

/// <summary>Bit-packed 32-bit custom tile data for a city or village.</summary>
public struct CityData : ITileCustomData {
  /// <summary>There is no room for more levels, and none for more units or parks either: what is above that is lost.</summary>
  public const int MOST = FIVE_BITS;

  private const int OWNER_POSITION = 27;
  private const int LEVEL_POSITION = 22;
  private const int POPULATION_POSITION = 17;
  private const int TROOPS_POSITION = 12;
  private const int PARKS_POSITION = 7;
  private const int WALL_POSITION = 6;
  private const int FORGE_POSITION = 5;
  private const int CAPITAL_POSITION = 4;
  private const int CONNECTED_POSITION = 3;
  private const int PENDING_REWARD_POSITION = 0;

  private const int ONE_BIT = 1;
  private const int THREE_BITS = 7;
  private const int FIVE_BITS = 31;
  private const uint MAX_BITS = 4_294_967_295;

  private uint _inner;

  public int Owner {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => (int)_inner.GetBits(FIVE_BITS, OWNER_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits((uint)value, FIVE_BITS, OWNER_POSITION);
  }

  public int Level {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => (int)_inner.GetBits(FIVE_BITS, LEVEL_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits((uint)Math.Clamp(value, 0, MOST), FIVE_BITS, LEVEL_POSITION);
  }

  public int MaxPopulation => Level + 1;

  /// <summary>
  /// The people who are there for the next level. When what fed them is gone there can be less than nobody: a level is never taken
  /// back, so the city owes them, and whoever comes next only fills the gap. With more people than its level a city would already
  /// have grown, which is why those numbers are free to stand for the ones below zero.
  /// </summary>
  public int Population {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => (int)_inner.GetBits(FIVE_BITS, POPULATION_POSITION) is var people && people > Level ? people - FIVE_BITS - 1 : people;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits((uint)Math.Clamp(value, Level - FIVE_BITS, FIVE_BITS) & FIVE_BITS, FIVE_BITS, POPULATION_POSITION);
  }

  public int Troops {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => (int)_inner.GetBits(FIVE_BITS, TROOPS_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits((uint)Math.Clamp(value, 0, MOST), FIVE_BITS, TROOPS_POSITION);
  }

  public int Parks {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => (int)_inner.GetBits(FIVE_BITS, PARKS_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits((uint)Math.Clamp(value, 0, MOST), FIVE_BITS, PARKS_POSITION);
  }

  public bool Wall {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(ONE_BIT, WALL_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value.ToUInt(), ONE_BIT, WALL_POSITION);
  }

  public bool Forge {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(ONE_BIT, FORGE_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value.ToUInt(), ONE_BIT, FORGE_POSITION);
  }

  public bool Capital {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(ONE_BIT, CAPITAL_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value.ToUInt(), ONE_BIT, CAPITAL_POSITION);
  }

  public bool Connected {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _inner.GetBits(ONE_BIT, CONNECTED_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits(value.ToUInt(), ONE_BIT, CONNECTED_POSITION);
  }

  public int PendingRewardLevel {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => (int)_inner.GetBits(THREE_BITS, PENDING_REWARD_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => _inner.SetBits((uint)Math.Clamp(value, 0, 7), THREE_BITS, PENDING_REWARD_POSITION);
  }

  /// <summary>What it earns every turn: whoever is missing doesn't pay, but nobody has to bring money along.</summary>
  public int Stars => Level > 0 ? Math.Max(0, Level + Capital.ToInt() + Forge.ToInt() + Parks + Math.Min(0, Population)) : 0;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void FromULong(ulong value) => _inner = (uint)(value & MAX_BITS);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public ulong ToULong() => _inner;
}
