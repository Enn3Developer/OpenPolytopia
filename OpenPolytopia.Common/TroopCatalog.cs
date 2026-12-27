namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Every kind of unit there is, and which tribe has it.</summary>
public sealed class TroopCatalog {
  private readonly Troop?[] _troops = new Troop?[(int)Enum.GetValues<TroopType>().Max() + 1];
  /// <summary>What a tribe has in the place of a unit that everybody else has.</summary>
  private readonly Dictionary<(TribeType Tribe, TroopType Common), TroopType> _variants = [];

  public Troop this[TroopType type] => Contains(type) ? _troops[(int)type]! : throw new KeyNotFoundException($"there is no unit {type}");

  public TroopCatalog(TroopsSerializedData data) {
    ArgumentNullException.ThrowIfNull(data);
    foreach (var (type, troop) in GameData.ByName(data.Troops.Select(entry => (entry.Type, entry.Troop)))) {
      _troops[(int)type] = troop;
      if (troop is { Tribe: { } tribe, Replaces: { } common }) _variants.TryAdd((tribe, common), type);
    }
  }

  public bool Contains(TroopType type) => (uint)type < (uint)_troops.Length && _troops[(int)type] != null;

  /// <summary>The unit a tribe gets where the others have <paramref name="type"/>.</summary>
  public TroopType VariantFor(TribeType tribe, TroopType type) => _variants.GetValueOrDefault((tribe, type), type);

  /// <summary>Whether a unit exists for a tribe: not somebody else's, and not replaced by one of its own.</summary>
  public bool BelongsTo(TribeType tribe, TroopType type) =>
    Contains(type) && (this[type].Tribe is not { } owner || owner == tribe) && VariantFor(tribe, type) == type;
}
