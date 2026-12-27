namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

/// <summary>
/// What the game is made of: its units and buildings, its tribes, and what they can learn. None of it changes while somebody plays, so the
/// same one is enough for every match there is.
/// </summary>
public sealed record GameData(TroopCatalog Troops, BuildingCatalog Buildings, TribeCatalog Tribes, TechTreeDefinition TechTree) {
  private static readonly Lazy<GameData> _current = new(() => Of(EmbeddedResources.LoadTroops(), EmbeddedResources.LoadBuildings(),
    EmbeddedResources.LoadTribes(), EmbeddedResources.LoadTechTree()));

  /// <summary>What came with this version of the game.</summary>
  public static GameData Current => _current.Value;

  /// <summary>Puts the data of the four files together, or throws with a list of everything that is wrong with it.</summary>
  public static GameData Of(TroopsSerializedData troops, BuildingsSerializedData buildings, TribesSerializedData tribes,
    TechTreeSerializedData techTree) {
    var data = new GameData(new TroopCatalog(troops), new BuildingCatalog(buildings), new TribeCatalog(tribes),
      TechTreeDefinition.FromSerializedData(techTree));
    var mistakes = DataMistakes.In(data);
    return mistakes.Count == 0 ? data : throw new InvalidDataException(string.Join('\n', mistakes));
  }

  /// <summary>What is in a file, by its name: everything once, and nothing that the game has never heard of.</summary>
  internal static Dictionary<TType, TData> ByName<TType, TData>(IEnumerable<(TType Type, TData Data)> entries)
    where TType : struct, Enum where TData : class {
    var known = new Dictionary<TType, TData>();
    foreach (var (type, data) in entries) {
      ArgumentNullException.ThrowIfNull(data, nameof(entries));
      if (!Enum.IsDefined(type)) throw new ArgumentException($"there is no {typeof(TType).Name} {type}", nameof(entries));
      if (!known.TryAdd(type, data)) throw new ArgumentException($"{type} is in there more than once", nameof(entries));
    }
    return known;
  }
}
