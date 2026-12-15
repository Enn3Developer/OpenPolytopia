namespace OpenPolytopia.Data;

using System;
using Common;
using Godot;

/// <summary>A default tech tree node replaced by a tribe, editable from the inspector.</summary>
[Tool, GlobalClass]
public partial class TechOverrideResource : Resource {
  [Export] public string Replaces { get; set; } = "";
  [Export] public string Id { get; set; } = "";

  public static TechOverrideResource FromData(TechOverride techOverride) {
    ArgumentNullException.ThrowIfNull(techOverride);
    return new() { Replaces = techOverride.Replaces, Id = techOverride.Id };
  }

  public TechOverride ToData() => new() { Replaces = Replaces, Id = Id };
}
