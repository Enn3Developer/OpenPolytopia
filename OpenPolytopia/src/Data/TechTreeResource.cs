namespace OpenPolytopia.Data;

using System;
using System.Linq;
using Common;
using Godot;
using Godot.Collections;

/// <summary>Inspector-editable representation of <c>tech_tree.json</c>.</summary>
[Tool, GlobalClass]
public partial class TechTreeResource : Resource {
  [Export] public Array<BranchResource> Branches { get; set; } = [];

  public static TechTreeResource FromData(TechTreeSerializedData data) {
    ArgumentNullException.ThrowIfNull(data);
    ArgumentNullException.ThrowIfNull(data.Branches);
    return new() { Branches = [.. data.Branches.Select(BranchResource.FromData)] };
  }

  public TechTreeSerializedData ToData() => new() {
    Branches = Branches.Select((b, i) => (b ?? throw new InvalidOperationException($"branch {i} is empty")).ToData()).ToList()
  };
}
