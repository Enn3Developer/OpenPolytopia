namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using System.Linq;
using Gameplay;

/// <summary>
/// Looks for mistakes in the data: what is missing, what points to something that doesn't exist, and numbers that there is no room for.
/// While playing nobody would ever hear about them: a unit that needs a technology with a typo in it can just never be trained.
/// </summary>
internal sealed class DataMistakes {
  /// <summary>A unit has eight bits for its health, and a veteran needs a bit more.</summary>
  private const uint MOST_HEALTH = 255 - TroopManager.VETERAN_HP;
  /// <summary>A tile has three bits for the number of its building.</summary>
  private const int LAST_NUMBER = 7;

  private readonly GameData _data;
  private readonly Dictionary<TribeType, TechTreeDefinition> _trees = [];
  private readonly List<string> _found = [];

  /// <summary>All of them at once: whoever adds a unit doesn't want to find out one by one.</summary>
  public static IReadOnlyList<string> In(GameData data) => new DataMistakes(data)._found;

  private DataMistakes(GameData data) {
    _data = data;
    foreach (var type in Enum.GetValues<TribeType>()) LookAt(type);
    foreach (var type in Enum.GetValues<TroopType>()) LookAt(type);
    foreach (var type in Enum.GetValues<BuildingType>()) LookAt(type);
    LookAtNumbers();
  }

  private void LookAt(TribeType type) {
    if (_data.Tribes[type] is not { } tribe) {
      _found.Add($"{type} are missing");
      return;
    }
    try {
      _trees[type] = _data.TechTree.ForTribe(tribe);
      _data.TechTree.CreateTechTree(tribe);
    }
    catch (ArgumentException e) {
      _found.Add($"{type} can't learn what they should: {e.Message}");
    }
    if (tribe.StartingStars < 0 || tribe.StartingLevel < 1) _found.Add($"{type} begin with less than nothing");
    if (!_data.Troops.BelongsTo(type, tribe.StartingUnit)) _found.Add($"{type} begin with {tribe.StartingUnit}, which they don't have");
    var (life, land) = (tribe.SpawnRate, tribe.TerrainRate);
    float[] rates = [life.FruitRate, life.CropRate, life.AnimalRate, life.FishRate, life.MineralRate, land.ForestRate, land.MountainRate,
      land.WaterRate];
    if (!Array.TrueForAll(rates, IsStrength)) _found.Add($"{type} have less than nothing of something on their land");
  }

  private void LookAt(TroopType type) {
    if (!_data.Troops.Contains(type)) {
      _found.Add($"{type} is missing");
      return;
    }
    var troop = _data.Troops[type];
    if (troop.MaxHp is 0 or > MOST_HEALTH) _found.Add($"{type} has {troop.MaxHp} health, and there is room for 1 to {MOST_HEALTH}");
    if (!IsStrength(troop.Attack) || !IsStrength(troop.Defense)) _found.Add($"{type} is weaker than nothing");
    CheckTech(type, troop.RequiredTech, troop.Tribe);
    if (troop.Replaces is { } common) {
      if (troop.Tribe is not { } tribe) _found.Add($"{type} is in the place of {common}, but not for whom");
      else if (_data.Troops.VariantFor(tribe, common) != type) _found.Add($"{tribe} have more than one unit in the place of {common}");
      if (!_data.Troops.Contains(common) || _data.Troops[common].Tribe != null)
        _found.Add($"{type} is in the place of {common}, which not everybody has");
    }
    if (troop.GrowsInto is { } grown ? troop.GrowthTurns == 0 || !IsForThemToo(grown, troop.Tribe) : troop.GrowthTurns > 0)
      _found.Add($"{type} grows up, but not into anything, never, or into something that its people don't have");
    if (troop.BoardsAs is { } ship && (!_data.Troops.Contains(ship) || !_data.Troops[ship].Skills.HasSkill(Skill.Carry)))
      _found.Add($"{type} goes aboard a {ship}, which doesn't carry anybody");
  }

  private void LookAt(BuildingType type) {
    if (_data.Buildings[type] is not { } building) {
      // They have always been there.
      if (type != BuildingType.Lighthouse) _found.Add($"{type} is missing");
      return;
    }
    CheckTech(type, building.RequiredTech, building.Tribe);
    foreach (var other in building.TechOf ?? []) CheckTech(type, other.Tech, other.Tribe);
    if (building.TileBuilding is < 0 or > LAST_NUMBER)
      _found.Add($"{type} has the number {building.TileBuilding}, and they end at {LAST_NUMBER}");
    if (building.AdjacentPopulation > 0 && building.AdjacentTo == null)
      _found.Add($"{type} feeds somebody for its neighbors, but not for which");
    if (building.Wonder != Wonder.None && Monuments.BuildingOf(building.Wonder) != type)
      _found.Add($"{type} is another monument: {building.Wonder}");
  }

  /// <summary>
  /// A tile only has the number of its building: nobody could tell two of them apart that the same people build on the same land. Some have
  /// their name on the tile, and nothing is left of the ones without a number.
  /// </summary>
  private void LookAtNumbers() {
    var numbered = Enum.GetValues<BuildingType>().Select(type => (Type: type, Data: _data.Buildings[type]))
      .Where(one => one.Data is { TileBuilding: not (0 or (int)FieldTileBuilding.Other) })
      .GroupBy(one => (one.Data!.Kind, one.Data.TileBuilding), one => one.Type);
    foreach (var same in numbered) {
      foreach (var tribe in Enum.GetValues<TribeType>()) {
        if (same.Where(type => _data.Buildings[type]!.IsFor(tribe)).ToList() is not { Count: > 1 } both) continue;
        _found.Add($"{string.Join(" and ", both)} have the same number on the land of {tribe}");
        break;
      }
    }
  }

  private void CheckTech<T>(T whatFor, string? tech, TribeType? tribe) {
    if (tech == null || _data.TechTree.Contains(tech)) return;
    if (tribe is { } people && (!_trees.TryGetValue(people, out var tree) || tree.Contains(tech))) return;
    _found.Add($"{whatFor} needs {tech}, and nobody can learn that");
  }

  private bool IsForThemToo(TroopType type, TribeType? tribe) =>
    _data.Troops.Contains(type) && (_data.Troops[type].Tribe is not { } owner || owner == tribe);

  private static bool IsStrength(float number) => float.IsFinite(number) && number >= 0;
}
