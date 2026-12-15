namespace OpenPolytopia.Data;

using System;
using System.Linq;
using Common;
using Godot;
using Godot.Collections;

/// <summary>Inspector-editable representation of <c>troops.json</c>.</summary>
[Tool, GlobalClass]
public partial class TroopsResource : Resource {
  [Export] public Array<TroopResource> Troops { get; set; } = [];

  public static TroopsResource FromData(TroopsSerializedData data) {
    ArgumentNullException.ThrowIfNull(data);
    ArgumentNullException.ThrowIfNull(data.Troops);
    return new() { Troops = [.. data.Troops.Select(t => TroopResource.FromData(t.Type, t.Troop))] };
  }

  public TroopsSerializedData ToData() => new() {
    Troops = Troops.Select((t, i) => (t ?? throw new InvalidOperationException($"troop {i} is empty")).ToData()).ToList()
  };
}
