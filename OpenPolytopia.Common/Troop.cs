namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text.Json.Serialization;

/// <summary>What a kind of unit can do, and what it takes to get one.</summary>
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
