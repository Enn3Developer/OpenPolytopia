namespace OpenPolytopia.Data;

using System;
using Common;
using Godot;

/// <summary>One branch of <c>tech_tree.json</c>, editable from the inspector.</summary>
[Tool, GlobalClass]
public partial class BranchResource : Resource {
  [Export] public BranchType Type { get; set; }
  [Export] public string[] Nodes { get; set; } = [];

  public static BranchResource FromData(BranchSerializedData branch) {
    ArgumentNullException.ThrowIfNull(branch);
    ArgumentNullException.ThrowIfNull(branch.Nodes);
    return new() { Type = branch.Type, Nodes = [.. branch.Nodes] };
  }

  public BranchSerializedData ToData() => new() { Type = Type, Nodes = [.. Nodes] };
}
