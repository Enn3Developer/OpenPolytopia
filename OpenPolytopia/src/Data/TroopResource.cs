namespace OpenPolytopia.Data;

using System;
using System.Linq;
using Common;
using Godot;
using Godot.Collections;

/// <summary>One entry of <c>troops.json</c>, editable from the inspector.</summary>
[Tool, GlobalClass]
public partial class TroopResource : Resource {
  private const string STAT_RANGE = "0,100,1,or_greater";
  private const string FINE_RANGE = "0,20,0.1,or_greater";
  /// <summary>Stands for "none" where a unit or a tribe can be left out.</summary>
  private const int NONE = -1;

  [Export] public TroopType Type { get; set; }
  [Export(PropertyHint.Range, STAT_RANGE)] public uint MaxHp { get; set; } = 10;
  [Export(PropertyHint.Range, FINE_RANGE)] public float Attack { get; set; }
  [Export(PropertyHint.Range, FINE_RANGE)] public float Defense { get; set; }
  [Export(PropertyHint.Range, STAT_RANGE)] public uint Movement { get; set; } = 1;
  [Export(PropertyHint.Range, STAT_RANGE)] public uint Range { get; set; } = 1;
  [Export] public int[] Skills { get; set; } = [];
  [Export(PropertyHint.Range, STAT_RANGE)] public uint Cost { get; set; }
  [Export] public string RequiredTech { get; set; } = "";
  /// <summary>The only tribe that has the unit.</summary>
  [Export] public int Tribe { get; set; } = NONE;
  /// <summary>The common unit that the tribe gets this one in place of.</summary>
  [Export] public int Replaces { get; set; } = NONE;
  [Export(PropertyHint.Range, STAT_RANGE)] public uint UpgradeCost { get; set; }
  [Export] public bool Super { get; set; }
  [Export] public int GrowsInto { get; set; } = NONE;
  [Export(PropertyHint.Range, STAT_RANGE)] public uint GrowthTurns { get; set; }
  [Export] public int BoardsAs { get; set; } = NONE;

  public override void _ValidateProperty(Dictionary property) {
    var name = property["name"].AsStringName();
    if (name == PropertyName.Skills) {
      property["hint"] = (int)PropertyHint.TypeString;
      property["hint_string"] = $"{(int)Variant.Type.Int}/{(int)PropertyHint.Enum}:{string.Join(",", Enum.GetNames<Skill>())}";
    }
    else if (name == PropertyName.Tribe) {
      (property["hint"], property["hint_string"]) = ((int)PropertyHint.Enum, Choices<TribeType>());
    }
    else if (name == PropertyName.Replaces || name == PropertyName.GrowsInto || name == PropertyName.BoardsAs) {
      (property["hint"], property["hint_string"]) = ((int)PropertyHint.Enum, Choices<TroopType>());
    }
  }

  private static string Choices<T>() where T : struct, Enum =>
    $"None:{NONE}," + string.Join(",", Enum.GetValues<T>().Select(value => $"{value}:{Convert.ToInt32(value, null)}"));

  private static T? Pick<T>(int value) where T : struct, Enum => value == NONE ? null : (T)(object)value;

  public static TroopResource FromData(TroopType type, Troop troop) {
    ArgumentNullException.ThrowIfNull(troop);
    return new() {
      Type = type, MaxHp = troop.MaxHp, Attack = troop.Attack, Defense = troop.Defense,
      Movement = troop.Movement, Range = troop.Range, Cost = troop.Cost,
      Skills = [.. troop.Skills.Select(s => (int)s)], RequiredTech = troop.RequiredTech ?? "",
      Tribe = (int?)troop.Tribe ?? NONE, Replaces = (int?)troop.Replaces ?? NONE, UpgradeCost = troop.UpgradeCost,
      Super = troop.Super, GrowsInto = (int?)troop.GrowsInto ?? NONE, GrowthTurns = troop.GrowthTurns,
      BoardsAs = (int?)troop.BoardsAs ?? NONE
    };
  }

  public TroopSerializedData ToData() => new() {
    Type = Type,
    Troop = new Troop {
      MaxHp = MaxHp, Attack = Attack, Defense = Defense, Movement = Movement, Range = Range, Cost = Cost,
      Skills = Skills.Select((s, i) => Enum.IsDefined((Skill)s)
        ? (Skill)s
        : throw new InvalidOperationException($"skill {i} of {Type} is not a valid skill: {s}")).ToArray(),
      RequiredTech = string.IsNullOrWhiteSpace(RequiredTech) ? null : RequiredTech,
      Tribe = Pick<TribeType>(Tribe), Replaces = Pick<TroopType>(Replaces), UpgradeCost = UpgradeCost, Super = Super,
      GrowsInto = Pick<TroopType>(GrowsInto), GrowthTurns = GrowthTurns, BoardsAs = Pick<TroopType>(BoardsAs)
    }
  };
}
