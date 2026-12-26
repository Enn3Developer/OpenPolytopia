namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text.Json.Serialization;
using Godot;

/// <summary>Manages troop definitions and the per-tile troop grid.</summary>
public class TroopManager(uint size) {
  /// <summary>The extra health of a veteran.</summary>
  public const uint VETERAN_HP = 5;

  private readonly Dictionary<TroopType, Troop> _troops = new(56);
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

  /// <summary>Makes a veteran out of a troop: more health, and all of it back.</summary>
  public void SetVeteran(Vector2I position) {
    var index = GridPositionToIndex(position);
    if (!_grid[index].IsValid()) return;
    _grid[index].Veteran = true;
    _grid[index].Hp = _troops[_grid[index].Type].MaxHp + VETERAN_HP;
  }

  /// <summary>The unit a tribe gets where the others have <paramref name="type"/>.</summary>
  public TroopType VariantFor(TribeType tribe, TroopType type) {
    foreach (var (candidate, troop) in _troops) {
      if (troop.Tribe == tribe && troop.Replaces == type) return candidate;
    }
    return type;
  }

  /// <summary>Whether a unit exists for a tribe: not somebody else's, and not replaced by one of its own.</summary>
  public bool BelongsTo(TribeType tribe, TroopType type) =>
    _troops.TryGetValue(type, out var troop) && (troop.Tribe == null || troop.Tribe == tribe) &&
    VariantFor(tribe, type) == type;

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
  public required float Attack { get; init; }
  public required float Defense { get; init; }
  public required uint Movement { get; init; }
  public required uint Range { get; init; }
  public required Skill[] Skills { get; init; }
  /// <summary>Stars to train it in a city; 0 means cities don't train it.</summary>
  public uint Cost { get; init; }
  public string? RequiredTech { get; init; }
  /// <summary>The only tribe that has this unit, or null when everybody has it.</summary>
  public TribeType? Tribe { get; init; }
  /// <summary>The common unit that <see cref="Tribe"/> gets this one in place of.</summary>
  public TroopType? Replaces { get; init; }
  /// <summary>Stars to turn a raft into this ship; 0 when it isn't an upgrade.</summary>
  public uint UpgradeCost { get; init; }
  /// <summary>A super unit: cities give one from level 5 on.</summary>
  public bool Super { get; init; }
  /// <summary>What it becomes after <see cref="GrowthTurns"/> turns.</summary>
  public TroopType? GrowsInto { get; init; }
  public uint GrowthTurns { get; init; }
  /// <summary>The ship it becomes in a port; null means a plain raft.</summary>
  public TroopType? BoardsAs { get; init; }
}

public static class SkillsExtension {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public static bool HasSkill(this Skill[] skills, Skill skill) => Array.IndexOf(skills, skill) >= 0;

  /// <summary>Whether the unit walks: it needs a port to go to sea and gets something out of roads.</summary>
  public static bool Walks(this Skill[] skills) =>
    !skills.HasSkill(Skill.Water) && !skills.HasSkill(Skill.Fly) && !skills.HasSkill(Skill.Amphibious);

  /// <summary>Whether a swimming unit is agile enough to climb into a village or a city by the shore.</summary>
  public static bool CanBeach(this Skill[] skills) =>
    skills.HasSkill(Skill.Water) && !skills.HasSkill(Skill.Carry) && !skills.HasSkill(Skill.Stiff) &&
    !skills.HasSkill(Skill.Static);

  /// <summary>Whether the unit can never become a veteran.</summary>
  public static bool NeverPromotes(this Skill[] skills) => skills.HasSkill(Skill.Static) || skills.HasSkill(Skill.Carry);

  /// <summary>Whether the unit can stand on a tile, ports and landings aside.</summary>
  public static bool CanEnter(this Skill[] skills, Tile tile, bool canClimb, bool canSail = true,
    TileOverlay overlay = TileOverlay.None) {
    if (skills.HasSkill(Skill.Fly)) return true;
    var bridged = overlay is TileOverlay.Ice or TileOverlay.Algae;
    if (skills.HasSkill(Skill.Amphibious)) {
      return tile.Kind switch {
        TileKind.Field or TileKind.Forest or TileKind.Village or TileKind.Water => true,
        TileKind.Mountain => canClimb,
        TileKind.Ocean => canSail || bridged,
        _ => false,
      };
    }
    if (skills.HasSkill(Skill.Water)) {
      return tile.Kind switch {
        TileKind.Water => overlay != TileOverlay.Ice,
        TileKind.Ocean => canSail && overlay != TileOverlay.Ice,
        TileKind.Village when skills.CanBeach() => true,
        _ => overlay == TileOverlay.Flooded,
      };
    }
    return tile.Kind switch {
      TileKind.Field or TileKind.Forest or TileKind.Village => true,
      TileKind.Mountain => canClimb,
      TileKind.Water => tile.Roads || bridged,
      TileKind.Ocean => bridged,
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
  [EnumMember(Value = "fly")] Fly,
  [EnumMember(Value = "fortify")] Fortify,
  [EnumMember(Value = "grow")] Grow,
  [EnumMember(Value = "heal")] Heal,
  [EnumMember(Value = "hide")] Hide,
  [EnumMember(Value = "independent")] Independent,
  [EnumMember(Value = "infiltrate")] Infiltrate,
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
  [EnumMember(Value = "autoFlood")] AutoFlood,
  [EnumMember(Value = "freezeArea")] FreezeArea,
  [EnumMember(Value = "tentacles")] Tentacles,
  [EnumMember(Value = "drench")] Drench,
  [EnumMember(Value = "algae")] Algae,
  [EnumMember(Value = "doubleAttack")] DoubleAttack,
}

[Flags]
public enum TroopStatusFlags : byte {
  None = 0,
  Frozen = 1,
  Poisoned = 2,
  Boosted = 4,
  /// <summary>Inside of a bubble, which carries it further.</summary>
  Bubbled = 8,
  /// <summary>
  /// Protected by the ground it stands on, because its people have learned how. The server writes it down for whoever sees the unit, and
  /// nowhere else: it doesn't say what they have learned.
  /// </summary>
  Covered = 16,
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
  [EnumMember(Value = "polytaur")] Polytaur = 32,
  [EnumMember(Value = "dragonEgg")] DragonEgg = 33,
  [EnumMember(Value = "babyDragon")] BabyDragon = 34,
  [EnumMember(Value = "fireDragon")] FireDragon = 35,
  [EnumMember(Value = "kiton")] Kiton = 36,
  [EnumMember(Value = "phychi")] Phychi = 37,
  [EnumMember(Value = "exida")] Exida = 38,
  [EnumMember(Value = "mantis")] Mantis = 39,
  [EnumMember(Value = "moth")] Moth = 40,
  [EnumMember(Value = "larva")] Larva = 41,
  [EnumMember(Value = "insectEgg")] InsectEgg = 42,
  [EnumMember(Value = "boomchi")] Boomchi = 43,
  [EnumMember(Value = "livingIsland")] LivingIsland = 44,
  [EnumMember(Value = "mermaid")] Mermaid = 45,
  [EnumMember(Value = "mermaidArcher")] MermaidArcher = 46,
  [EnumMember(Value = "mermaidDefender")] MermaidDefender = 47,
  [EnumMember(Value = "swordsmaid")] Swordsmaid = 48,
  [EnumMember(Value = "scuba")] Scuba = 49,
  [EnumMember(Value = "siren")] Siren = 50,
  [EnumMember(Value = "shark")] Shark = 51,
  [EnumMember(Value = "jelly")] Jelly = 52,
  [EnumMember(Value = "puffer")] Puffer = 53,
  [EnumMember(Value = "mermaidDagger")] MermaidDagger = 54,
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
