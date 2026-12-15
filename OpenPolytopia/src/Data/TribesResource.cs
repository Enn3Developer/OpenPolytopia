namespace OpenPolytopia.Data;

using System;
using System.Linq;
using Common;
using Godot;
using Godot.Collections;

/// <summary>Inspector-editable representation of <c>tribes.json</c>.</summary>
[Tool, GlobalClass]
public partial class TribesResource : Resource {
  [Export] public Array<TribeResource> Tribes { get; set; } = [];

  public static TribesResource FromData(TribesSerializedData data) {
    ArgumentNullException.ThrowIfNull(data);
    ArgumentNullException.ThrowIfNull(data.Tribes);
    return new() { Tribes = [.. data.Tribes.Select(t => TribeResource.FromData(t.TribeType, t.Tribe))] };
  }

  public TribesSerializedData ToData() => new() {
    Tribes = Tribes.Select((t, i) => (t ?? throw new InvalidOperationException($"tribe {i} is empty")).ToData()).ToList()
  };
}
