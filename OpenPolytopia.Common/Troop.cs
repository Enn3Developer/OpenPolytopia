namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text.Json.Serialization;
using Godot;

/// <summary>Manages troop definitions and the per-tile troop grid.</summary>
public class TroopManager(uint size) {
  private readonly Dictionary<TroopType, Troop> _troops = new(16);
  private readonly TroopData[] _grid = new TroopData[size * size];

  public uint Size => size;

  public TroopData this[Vector2I position] {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _grid[GridPositionToIndex(position)];
  }

  public TroopData this[uint index] {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _grid[index];
  }

  public Troop this[TroopType type] {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _troops[type];
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint GridPositionToIndex(Vector2I position) => (uint)((position.Y * size) + position.X);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint GridPositionToIndex(int x, int y) => (uint)((y * size) + x);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void RegisterTroop(TroopType type, Troop troop) => _troops.Add(type, troop);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool IsRegistered(TroopType type) => _troops.ContainsKey(type);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void RegisterTroops(TroopsSerializedData troopsSerializedData) {
    foreach (var t in troopsSerializedData.Troops) RegisterTroop(t.Type, t.Troop);
  }

  public void SpawnTroop(Vector2I position, uint player, uint city, TroopType type) {
    var index = GridPositionToIndex(position);
    if (_grid[index].IsValid())
      throw new ArgumentException("position argument isn't valid because there already is a troop there", nameof(position));
    if (!_troops.TryGetValue(type, out var troop))
      throw new KeyNotFoundException($"can't find key for type {type}");
    _grid[index] = new TroopData { Type = type, Hp = troop.MaxHp, Player = player, City = city };
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public TroopData DeleteTroop(Vector2I position) {
    var index = GridPositionToIndex(position);
    var troop = _grid[index];
    _grid[index].Delete();
    return troop;
  }

  public void MoveTroop(Vector2I originalPosition, Vector2I newPosition) {
    var newIndex = GridPositionToIndex(newPosition);
    if (_grid[newIndex].IsValid())
      throw new ArgumentException("newPosition argument isn't valid because there already is a troop there", nameof(newPosition));
    var troop = DeleteTroop(originalPosition);
    troop.Moved = true;
    _grid[newIndex] = troop;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void SetVeteran(Vector2I position) {
    var index = GridPositionToIndex(position);
    if (!_grid[index].IsValid()) return;
    _grid[index].Veteran = true;
    _grid[index].Hp = _troops[_grid[index].Type].MaxHp + 5;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ModifyTroop(Vector2I position, ActionRef<TroopData> callback) =>
    callback(ref _grid[GridPositionToIndex(position)]);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ModifyTroop(uint index, ActionRef<TroopData> callback) => callback(ref _grid[index]);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void SetRaw(uint index, uint raw) => _grid[index].Raw = raw;

  public IEnumerable<(uint Index, TroopData Troop)> Troops() {
    for (var index = 0u; index < _grid.Length; index++) {
      if (_grid[index].IsValid()) yield return (index, _grid[index]);
    }
  }
}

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
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _inner.GetBits(ONE_BIT, VETERAN_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits(value.ToUInt(), ONE_BIT, VETERAN_POSITION);
  }

  public bool Attacked {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _inner.GetBits(ONE_BIT, ATTACKED_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits(value.ToUInt(), ONE_BIT, ATTACKED_POSITION);
  }

  public bool Moved {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _inner.GetBits(ONE_BIT, MOVED_POSITION) == 1;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits(value.ToUInt(), ONE_BIT, MOVED_POSITION);
  }

  public uint City {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _inner.GetBits(EIGHT_BITS, CITY_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits(value, EIGHT_BITS, CITY_POSITION);
  }

  public uint Hp {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _inner.GetBits(EIGHT_BITS, HP_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits(value, EIGHT_BITS, HP_POSITION);
  }

  public TroopType Type {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => (TroopType)_inner.GetBits(EIGHT_BITS, TYPE_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits((uint)value, EIGHT_BITS, TYPE_POSITION);
  }

  public uint Player {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _inner.GetBits(FIVE_BITS, PLAYER_POSITION);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner.SetBits(value, FIVE_BITS, PLAYER_POSITION);
  }

  public uint Raw {
    [MethodImpl(MethodImplOptions.AggressiveInlining)] get => _inner;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] set => _inner = value;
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

public class Troop {
  public required uint MaxHp { get; init; }
  public required uint Attack { get; init; }
  public required uint Defense { get; init; }
  public required uint Movement { get; init; }
  public required uint Range { get; init; }
  public required Skill[] Skills { get; init; }
  public uint Cost { get; init; }
  public string? RequiredTech { get; init; }
}

public static class SkillsExtension {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static bool HasSkill(this Skill[] skills, Skill skill) => Array.IndexOf(skills, skill) >= 0;

  public static bool CanEnter(this Skill[] skills, Tile tile, bool canClimb, bool canNavigate = true,
    TileOverlay overlay = TileOverlay.None) {
    if (skills.HasSkill(Skill.Fly)) return true;
    if (skills.HasSkill(Skill.Amphibious)) {
      return tile.Kind switch {
        TileKind.Field or TileKind.Forest or TileKind.Village or TileKind.Water => true,
        TileKind.Mountain => canClimb,
        TileKind.Ocean => canNavigate || overlay is TileOverlay.Ice or TileOverlay.Algae,
        _ => false,
      };
    }
    if (skills.HasSkill(Skill.Water)) {
      return (tile.Kind == TileKind.Water || (tile.Kind == TileKind.Ocean && canNavigate)) &&
             overlay != TileOverlay.Ice;
    }
    return tile.Kind switch {
      TileKind.Field or TileKind.Forest or TileKind.Village => true,
      TileKind.Mountain => canClimb,
      TileKind.Water => tile.Roads || overlay is TileOverlay.Ice or TileOverlay.Algae,
      TileKind.Ocean => overlay is TileOverlay.Ice or TileOverlay.Algae,
      _ => false,
    };
  }
}

[JsonConverter(typeof(CamelCaseEnumConverter<Skill>))]
public enum Skill {
  [EnumMember(Value = "amphibious")] Amphibious,
  [EnumMember(Value = "carry")] Carry,
  [EnumMember(Value = "convert")] Convert,
  [EnumMember(Value = "dash")] Dash,
  [EnumMember(Value = "escape")] Escape,
  [EnumMember(Value = "floating")] Floating,
  [EnumMember(Value = "fly")] Fly,
  [EnumMember(Value = "fortify")] Fortify,
  [EnumMember(Value = "grow")] Grow,
  [EnumMember(Value = "heal")] Heal,
  [EnumMember(Value = "hide")] Hide,
  [EnumMember(Value = "independent")] Independent,
  [EnumMember(Value = "infiltrate")] Infiltrate,
  [EnumMember(Value = "navigate")] Navigate,
  [EnumMember(Value = "persist")] Persist,
  [EnumMember(Value = "static")] Static,
  [EnumMember(Value = "scout")] Scout,
  [EnumMember(Value = "sneak")] Sneak,
  [EnumMember(Value = "splash")] Splash,
  [EnumMember(Value = "stiff")] Stiff,
  [EnumMember(Value = "stomp")] Stomp,
  [EnumMember(Value = "surprise")] Surprise,
  [EnumMember(Value = "water")] Water,
  [EnumMember(Value = "detect")] Detect,
  [EnumMember(Value = "creep")] Creep,
  [EnumMember(Value = "autoFreeze")] AutoFreeze,
  [EnumMember(Value = "freeze")] Freeze,
  [EnumMember(Value = "skate")] Skate,
  [EnumMember(Value = "boost")] Boost,
  [EnumMember(Value = "poison")] Poison,
  [EnumMember(Value = "explode")] Explode,
  [EnumMember(Value = "eat")] Eat,
}

[Flags]
public enum TroopStatusFlags : byte {
  None = 0,
  Frozen = 1,
  Poisoned = 2,
  Boosted = 4,
}

[JsonConverter(typeof(CamelCaseEnumConverter<TroopType>))]
public enum TroopType {
  [EnumMember(Value = "warrior")] Warrior,
  [EnumMember(Value = "archer")] Archer,
  [EnumMember(Value = "defender")] Defender,
  [EnumMember(Value = "rider")] Rider,
  [EnumMember(Value = "cloak")] Cloak,
  [EnumMember(Value = "dagger")] Dagger,
  [EnumMember(Value = "mindBender")] MindBender,
  [EnumMember(Value = "swordsman")] Swordsman,
  [EnumMember(Value = "catapult")] Catapult,
  [EnumMember(Value = "knight")] Knight,
  [EnumMember(Value = "giant")] Giant,
  [EnumMember(Value = "raft")] Raft,
  [EnumMember(Value = "scout")] Scout,
  [EnumMember(Value = "rammer")] Rammer,
  [EnumMember(Value = "bomber")] Bomber,
  [EnumMember(Value = "juggernaut")] Juggernaut,
  [EnumMember(Value = "dinghy")] Dinghy,
  [EnumMember(Value = "pirate")] Pirate,
  [EnumMember(Value = "mooni")] Mooni = 18,
  [EnumMember(Value = "iceArcher")] IceArcher = 19,
  [EnumMember(Value = "battleSled")] BattleSled = 20,
  [EnumMember(Value = "iceFortress")] IceFortress = 21,
  [EnumMember(Value = "gaami")] Gaami = 22,
  [EnumMember(Value = "amphibian")] Amphibian = 23,
  [EnumMember(Value = "tridention")] Tridention = 24,
  [EnumMember(Value = "crab")] Crab = 25,
  [EnumMember(Value = "shaman")] Shaman = 26,
  [EnumMember(Value = "hexapod")] Hexapod = 27,
  [EnumMember(Value = "raychi")] Raychi = 28,
  [EnumMember(Value = "doomux")] Doomux = 29,
  [EnumMember(Value = "centipede")] Centipede = 30,
  [EnumMember(Value = "segment")] Segment = 31,
}

public class TroopsSerializedData {
  public required List<TroopSerializedData> Troops { get; init; }
}

public class TroopSerializedData {
  public required TroopType Type { get; init; }
  public required Troop Troop { get; init; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(Troop))]
[JsonSerializable(typeof(TroopSerializedData))]
[JsonSerializable(typeof(TroopsSerializedData))]
public partial class TroopGenerationContext : JsonSerializerContext;
