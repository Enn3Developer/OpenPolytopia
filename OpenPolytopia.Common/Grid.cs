namespace OpenPolytopia.Common;

using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text.Json.Serialization;
using Godot;

/// <summary>Represents a square grid of <c>size * size</c> tiles.</summary>
public class Grid(uint size) {
  private readonly Tile[] _grid = new Tile[size * size];

  public uint Size => size;

  public Tile this[Vector2I position] {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _grid[(position.Y * size) + position.X];
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _grid[(position.Y * size) + position.X] = value;
  }

  public Tile this[uint index] {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _grid[index];
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _grid[index] = value;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint GridPositionToIndex(Vector2I position) => (uint)((position.Y * size) + position.X);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint GridPositionToIndex(int x, int y) => (uint)((y * size) + x);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public Vector2I IndexToGridPosition(uint index) => new((int)(index % size), (int)(index / size));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void IndexToGridPosition(uint index, out uint x, out uint y) {
    x = index % size;
    y = index / size;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ModifyTile(Vector2I position, ActionRef<Tile> callback) =>
    callback(ref _grid[(position.Y * size) + position.X]);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ModifyTile(uint index, ActionRef<Tile> callback) => callback(ref _grid[index]);

  public void ModifyMultipleTiles(Vector2I[] positions, ActionRef<Tile> callback) {
    var xPositions = new int[positions.Length];
    var yPositions = new int[positions.Length];
    for (var i = 0; i < positions.Length; i++) {
      xPositions[i] = positions[i].X;
      yPositions[i] = positions[i].Y;
    }
    ModifyMultipleTiles(xPositions, yPositions, positions, callback);
  }

  public void ModifyMultipleTiles(int[] xPositions, int[] yPositions, ActionRef<Tile> callback) {
    var start = ModifyMultipleSimd(xPositions, yPositions, callback);
    for (var i = start; i < xPositions.Length; i++)
      ModifyTile(GridPositionToIndex(xPositions[i], yPositions[i]), callback);
  }

  public void ModifyMultipleTiles(int[] xPositions, int[] yPositions, Vector2I[] positions, ActionRef<Tile> callback) {
    var start = ModifyMultipleSimd(xPositions, yPositions, callback);
    for (var i = start; i < xPositions.Length; i++) ModifyTile(positions[i], callback);
  }

  private int ModifyMultipleSimd(int[] xPositions, int[] yPositions, ActionRef<Tile> callback) {
    var end = xPositions.Length - (xPositions.Length % Vector<int>.Count);
    for (var i = 0; i < end; i += Vector<int>.Count)
      ModifyMultipleTiles(new Vector<int>(xPositions, i), new Vector<int>(yPositions, i), callback);
    return end;
  }

  public void ModifyMultipleTiles(Vector<int> xPositions, Vector<int> yPositions, ActionRef<Tile> callback) {
    var indexes = (yPositions * (int)size) + xPositions;
    Span<int> indexesBuffer = stackalloc int[Vector<int>.Count];
    indexes.CopyTo(indexesBuffer);
    foreach (var i in indexesBuffer) callback(ref _grid[i]);
  }
}

/// <summary>Bit-packed 64-bit tile representation.</summary>
public struct Tile {
  private const int ROAD_POSITION = 63;
  private const int RUIN_POSITION = 62;
  private const int TILEKIND_POSITION = 59;
  private const int TILE_MODIFIER_POSITION = 57;
  private const int TILE_BUILDING_POSITION = 54;
  private const int TILE_OWNER_POSITION = 49;
  private const int TILE_BIOME_POSITION = 44;
  private const int CITY_POSITION = 36;
  private const int WONDER_POSITION = 32;
  private const int CUSTOM_DATA_POSITION = 0;

  private const int ONE_BIT = 1;
  private const int TWO_BITS = 3;
  private const int THREE_BITS = 7;
  private const int FOUR_BITS = 15;
  private const int FIVE_BITS = 31;
  private const int EIGHT_BITS = 255;

  public const ulong MAX_CUSTOM_DATA_BITS = 4_294_967_295;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static Type GetModifier(TileKind kind) => kind switch {
    TileKind.Field => typeof(FieldTileModifier),
    TileKind.Mountain => typeof(MountainTileModifier),
    TileKind.Forest => typeof(ForestTileModifier),
    TileKind.Water => typeof(WaterTileModifier),
    TileKind.Ocean => typeof(OceanTileModifier),
    TileKind.Village => typeof(VillageTileModifier),
    _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, $"kind is invalid: {kind}"),
  };

  private ulong _inner;

  public bool Roads {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _inner.GetBits(ONE_BIT, ROAD_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits(value.ToULong(), ONE_BIT, ROAD_POSITION);
  }

  public bool Ruin {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _inner.GetBits(ONE_BIT, RUIN_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits(value.ToULong(), ONE_BIT, RUIN_POSITION);
  }

  public TileKind Kind {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => (TileKind)_inner.GetBits(THREE_BITS, TILEKIND_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits((ulong)value, THREE_BITS, TILEKIND_POSITION);
  }

  public int Modifier {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => (int)_inner.GetBits(TWO_BITS, TILE_MODIFIER_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits((ulong)value, TWO_BITS, TILE_MODIFIER_POSITION);
  }

  public int Building {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => (int)_inner.GetBits(THREE_BITS, TILE_BUILDING_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits((ulong)value, THREE_BITS, TILE_BUILDING_POSITION);
  }

  public int Owner {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => (int)_inner.GetBits(FIVE_BITS, TILE_OWNER_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits((ulong)value, FIVE_BITS, TILE_OWNER_POSITION);
  }

  public TribeType Biome {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => (TribeType)_inner.GetBits(FIVE_BITS, TILE_BIOME_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits((ulong)value, FIVE_BITS, TILE_BIOME_POSITION);
  }

  public int City {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => (int)_inner.GetBits(EIGHT_BITS, CITY_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits((ulong)value, EIGHT_BITS, CITY_POSITION);
  }

  public Wonder Wonder {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => (Wonder)_inner.GetBits(FOUR_BITS, WONDER_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits((ulong)value, FOUR_BITS, WONDER_POSITION);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public Tile(TileKind kind) => _inner = (ulong)kind << TILEKIND_POSITION;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public T GetTileModifier<T>() where T : struct, Enum {
    if (Unsafe.SizeOf<T>() != sizeof(int))
      throw new ArgumentException($"enum {typeof(T).Name} must be 32-bit");
    var value = Modifier;
    return Unsafe.As<int, T>(ref value);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void SetTileModifier(object tileModifier) => Modifier = (int)tileModifier;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void SetTileModifier<T>(T tileModifier) where T : struct, Enum {
    if (Unsafe.SizeOf<T>() != sizeof(int))
      throw new ArgumentException($"enum {typeof(T).Name} must be 32-bit", nameof(tileModifier));
    Modifier = Unsafe.As<T, int>(ref tileModifier);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public T GetTileBuilding<T>() where T : struct, Enum {
    if (Unsafe.SizeOf<T>() != sizeof(int))
      throw new ArgumentException($"enum {typeof(T).Name} must be 32-bit");
    var value = Building;
    return Unsafe.As<int, T>(ref value);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void SetTileBuilding(object tileBuilding) => Building = (int)tileBuilding;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void SetTileBuilding<T>(T tileBuilding) where T : struct, Enum {
    if (Unsafe.SizeOf<T>() != sizeof(int))
      throw new ArgumentException($"enum {typeof(T).Name} must be 32-bit", nameof(tileBuilding));
    Building = Unsafe.As<T, int>(ref tileBuilding);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public T GetCustomData<T>() where T : ITileCustomData, new() {
    var t = new T();
    t.FromULong(_inner.GetBits(MAX_CUSTOM_DATA_BITS, CUSTOM_DATA_POSITION));
    return t;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void SetCustomData<T>(T data) where T : ITileCustomData =>
    _inner.SetBits(data.ToULong(), MAX_CUSTOM_DATA_BITS, CUSTOM_DATA_POSITION);

  public ulong Raw {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _inner;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner = value;
  }
}

[JsonConverter(typeof(CamelCaseEnumConverter<TileKind>))]
public enum TileKind {
  [EnumMember(Value = "field")] Field = 0,
  [EnumMember(Value = "mountain")] Mountain = 1,
  [EnumMember(Value = "forest")] Forest = 2,
  [EnumMember(Value = "water")] Water = 3,
  [EnumMember(Value = "ocean")] Ocean = 4,
  [EnumMember(Value = "village")] Village = 5,
}

public enum FieldTileModifier { Normal = 0, Crop = 1, Fruit = 2 }
public enum MountainTileModifier { Normal = 0, Ore = 1 }
public enum ForestTileModifier { Normal = 0, Animal = 1 }
public enum WaterTileModifier { Normal = 0, Fish = 1, Star = 2 }
/// <summary>Kelp only grows on maps where somebody knows what to do with it: Aquarion.</summary>
public enum OceanTileModifier { Normal = 0, Fish = 1, Star = 2, Kelp = 3 }
public enum VillageTileModifier { Village = 0, City = 1 }

public enum FieldTileBuilding {
  None = 0, Sawmill = 1, Windmill = 2, Market = 3, Temple = 4, Forge = 5, Other = 6, Farm = 7,
}
public enum ForestTileBuilding { None = 0, LumberHut = 1, Temple = 2, Sanctuary = 3, Other = 6 }
public enum MountainTileBuilding { None = 0, Mine = 1, Temple = 2, Other = 6 }
/// <summary>
/// Atolls and aqua farms are both a reef: a farm where there is kelp, an atoll everywhere else. Algae and clathrus were buildings of
/// the water until 0.3.0, and are only found in the replays of those matches.
/// </summary>
public enum WaterTileBuilding { None = 0, Port = 1, Temple = 2, Outpost = 3, Algae = 4, Clathrus = 5, Other = 6, Reef = 7 }
public enum OceanTileBuilding { None = 0, Temple = 2, Outpost = 3, Algae = 4, Clathrus = 5, Other = 6, Reef = 7 }
public enum VillageTileBuilding { None = 0 }

public enum TileOverlay : byte { None = 0, Ice = 1, Algae = 2, Flooded = 3, Spores = 4 }

public interface ITileCustomData {
  [MethodImpl(MethodImplOptions.AggressiveInlining)] public void FromULong(ulong value);
  [MethodImpl(MethodImplOptions.AggressiveInlining)] public ulong ToULong();
}
