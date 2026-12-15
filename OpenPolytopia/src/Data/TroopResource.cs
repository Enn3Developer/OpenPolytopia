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

  [Export] public TroopType Type { get; set; }
  [Export(PropertyHint.Range, STAT_RANGE)] public uint MaxHp { get; set; } = 10;
  [Export(PropertyHint.Range, STAT_RANGE)] public uint Attack { get; set; }
  [Export(PropertyHint.Range, STAT_RANGE)] public uint Defense { get; set; }
  [Export(PropertyHint.Range, STAT_RANGE)] public uint Movement { get; set; } = 1;
  [Export(PropertyHint.Range, STAT_RANGE)] public uint Range { get; set; } = 1;
  [Export] public int[] Skills { get; set; } = [];
  [Export(PropertyHint.Range, STAT_RANGE)] public uint Cost { get; set; }
  [Export] public string RequiredTech { get; set; } = "";

  public override void _ValidateProperty(Dictionary property) {
    if (property["name"].AsStringName() != PropertyName.Skills) return;
    property["hint"] = (int)PropertyHint.TypeString;
    property["hint_string"] = $"{(int)Variant.Type.Int}/{(int)PropertyHint.Enum}:{string.Join(",", Enum.GetNames<Skill>())}";
  }

  public static TroopResource FromData(TroopType type, Troop troop) {
    ArgumentNullException.ThrowIfNull(troop);
    return new() {
      Type = type, MaxHp = troop.MaxHp, Attack = troop.Attack, Defense = troop.Defense,
      Movement = troop.Movement, Range = troop.Range, Cost = troop.Cost,
      Skills = [.. troop.Skills.Select(s => (int)s)], RequiredTech = troop.RequiredTech ?? ""
    };
  }

  public TroopSerializedData ToData() => new() {
    Type = Type,
    Troop = new Troop {
      MaxHp = MaxHp, Attack = Attack, Defense = Defense, Movement = Movement, Range = Range, Cost = Cost,
      Skills = Skills.Select((s, i) => Enum.IsDefined((Skill)s)
        ? (Skill)s
        : throw new InvalidOperationException($"skill {i} of {Type} is not a valid skill: {s}")).ToArray(),
      RequiredTech = string.IsNullOrWhiteSpace(RequiredTech) ? null : RequiredTech
    }
  };
}
