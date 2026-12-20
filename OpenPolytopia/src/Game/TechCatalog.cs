namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Static catalog of colors, display names, descriptions, and error messages for the client UI.</summary>
public static class TechCatalog {
  private static readonly Color[] _playerColors = [
    new(0.55f, 0.58f, 0.62f), // 0: Neutral
    new(0.20f, 0.45f, 0.92f), // 1: Royal Blue
    new(0.88f, 0.22f, 0.26f), // 2: Crimson Red
    new(0.16f, 0.72f, 0.38f), // 3: Emerald Green
    new(0.95f, 0.70f, 0.14f), // 4: Amber Gold
    new(0.58f, 0.28f, 0.88f), // 5: Violet
    new(0.12f, 0.78f, 0.86f), // 6: Cyan
    new(0.96f, 0.44f, 0.18f), // 7: Coral Orange
    new(0.90f, 0.24f, 0.70f), // 8: Magenta
    new(0.55f, 0.84f, 0.22f), // 9: Lime
    new(0.12f, 0.52f, 0.55f), // 10: Deep Teal
    new(0.76f, 0.20f, 0.42f), // 11: Berry Rose
    new(0.36f, 0.34f, 0.86f), // 12: Indigo
    new(0.82f, 0.58f, 0.30f), // 13: Ochre
    new(0.32f, 0.72f, 0.62f), // 14: Seafoam
    new(0.72f, 0.44f, 0.96f), // 15: Lavender
    new(0.96f, 0.58f, 0.66f), // 16: Salmon Pink
  ];

  private static readonly Dictionary<string, string> _techExtras = new(StringComparer.Ordinal) {
    ["climbing"] = "Move onto mountains",
    ["sailing"] = "Embark via Ports onto water",
    ["ramming"] = "Embark as Rammer ships",
    ["navigation"] = "Ocean sailing",
    ["trade"] = "Unlock markets",
    ["chivalry"] = "Burn forests",
    ["philosophy"] = "Cheaper techs",
    ["diplomacy"] = "Embassies & peace",
    ["aquatism"] = "Ocean defense bonus",
    ["free_spirit"] = "Disband units",
    ["spiritualism"] = "Grow forests",
    ["construction"] = "Destroy buildings",
    ["meditation"] = "Defense bonus on mountains",
  };

  public static Color PlayerColor(uint playerId) =>
    playerId < (uint)_playerColors.Length
      ? _playerColors[playerId]
      : _playerColors[(playerId % (uint)(_playerColors.Length - 1)) + 1];

  public static Color BiomeGroundColor(TribeType biome) => biome switch {
    TribeType.Imperius => new(0.45f, 0.74f, 0.33f),
    TribeType.Bardur => new(0.47f, 0.57f, 0.44f),
    TribeType.Oumaji => new(0.89f, 0.76f, 0.42f),
    TribeType.Kickoo => new(0.33f, 0.75f, 0.42f),
    TribeType.Vengir => new(0.34f, 0.31f, 0.38f),
    TribeType.Elyrion => new(0.28f, 0.76f, 0.64f),
    _ => new(0.45f, 0.74f, 0.33f),
  };

  public static Color BiomeForestColor(TribeType biome) => biome switch {
    TribeType.Imperius => new(0.20f, 0.48f, 0.19f),
    TribeType.Bardur => new(0.18f, 0.31f, 0.25f),
    TribeType.Oumaji => new(0.42f, 0.54f, 0.22f),
    TribeType.Kickoo => new(0.13f, 0.46f, 0.26f),
    TribeType.Vengir => new(0.22f, 0.18f, 0.26f),
    TribeType.Elyrion => new(0.68f, 0.26f, 0.66f),
    _ => new(0.20f, 0.48f, 0.19f),
  };

  public static string TechDisplayName(string techId) {
    if (string.IsNullOrWhiteSpace(techId)) return "";
    if (techId == TroopMovement.FOREST_MAGIC) return "Forest Magic";
    var parts = techId.Split(['_', '-', ' '], StringSplitOptions.RemoveEmptyEntries);
    for (var i = 0; i < parts.Length; i++) {
      var part = parts[i].ToLowerInvariant();
      parts[i] = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(part);
    }
    return string.Join(' ', parts);
  }

  public static string TechDescription(string techId, BuildingManager buildings, TroopManager troops) {
    ArgumentNullException.ThrowIfNull(buildings);
    ArgumentNullException.ThrowIfNull(troops);

    if (techId == TroopMovement.FOREST_MAGIC) return "Enchant forest animals (+1 Pop)";

    var unlocks = new List<string>();

    foreach (var buildingType in Enum.GetValues<BuildingType>()) {
      if (buildings[buildingType] is { } building && building.RequiredTech == techId)
        unlocks.Add(BuildingDisplayName(buildingType));
    }

    foreach (var troopType in Enum.GetValues<TroopType>()) {
      if (!troops.IsRegistered(troopType)) continue;
      var troop = troops[troopType];
      if (troop.Cost > 0 && troop.RequiredTech == techId)
        unlocks.Add(TroopDisplayName(troopType));
    }

    if (_techExtras.TryGetValue(techId, out var extra))
      unlocks.Add(extra);

    return unlocks.Count > 0 ? $"Unlocks: {string.Join(", ", unlocks)}" : TechDisplayName(techId);
  }

  public static string BuildingDisplayName(BuildingType type) => type switch {
    BuildingType.Fruit => "Harvest Fruit",
    BuildingType.Hunting => "Hunt Animal",
    BuildingType.Fishing => "Fish",
    BuildingType.Farm => "Farm",
    BuildingType.Mine => "Mine",
    BuildingType.LumberHut => "Lumber Hut",
    BuildingType.Port => "Port",
    BuildingType.Windmill => "Windmill",
    BuildingType.Sawmill => "Sawmill",
    BuildingType.Forge => "Forge",
    BuildingType.Temple => "Temple",
    BuildingType.ForestTemple => "Forest Temple",
    BuildingType.MountainTemple => "Mountain Temple",
    BuildingType.WaterTemple => "Water Temple",
    BuildingType.Road => "Road",
    _ => type.ToString(),
  };

  public static string TroopDisplayName(TroopType type) => type switch {
    TroopType.Warrior => "Warrior",
    TroopType.Archer => "Archer",
    TroopType.Defender => "Defender",
    TroopType.Rider => "Rider",
    TroopType.Cloak => "Cloak",
    TroopType.Dagger => "Dagger",
    TroopType.MindBender => "Mind Bender",
    TroopType.Swordsman => "Swordsman",
    TroopType.Catapult => "Catapult",
    TroopType.Knight => "Knight",
    TroopType.Giant => "Giant",
    TroopType.Raft => "Raft",
    TroopType.Scout => "Scout",
    TroopType.Rammer => "Rammer",
    TroopType.Bomber => "Bomber",
    TroopType.Juggernaut => "Juggernaut",
    TroopType.Dinghy => "Dinghy",
    TroopType.Pirate => "Pirate",
    _ => type.ToString(),
  };

  public static string ActionResultMessage(GameActionResult result) => result switch {
    GameActionResult.Ok => "Action succeeded.",
    GameActionResult.GameNotFound => "Game not found.",
    GameActionResult.NotInGame => "You are not in this game.",
    GameActionResult.GameOver => "This game is already over.",
    GameActionResult.NotYourTurn => "It is not your turn.",
    GameActionResult.PlayerEliminated => "You have been eliminated.",
    GameActionResult.InvalidPosition => "That tile is outside the map.",
    GameActionResult.NoTroop => "There is no unit on that tile.",
    GameActionResult.NotTroopOwner => "That unit belongs to another player.",
    GameActionResult.TroopAlreadyMoved => "That unit has already moved.",
    GameActionResult.TroopAlreadyAttacked => "That unit has already attacked.",
    GameActionResult.TroopAlreadyActed => "That unit has already acted this turn.",
    GameActionResult.Unreachable => "That unit cannot reach that tile.",
    GameActionResult.CannotAttack => "That unit cannot attack.",
    GameActionResult.NoTarget => "There is no target unit there.",
    GameActionResult.OutOfRange => "Target is out of range.",
    GameActionResult.NotEnemy => "You can only attack enemy units.",
    GameActionResult.NotEnoughStars => "Not enough stars.",
    GameActionResult.TechNotFound => "Technology not found.",
    GameActionResult.TechAlreadyResearched => "Technology is already researched.",
    GameActionResult.TechLocked => "Research the required technology first.",
    GameActionResult.InvalidBuilding => "Invalid building type.",
    GameActionResult.WrongTile => "That cannot be built on this tile.",
    GameActionResult.TileNotOwned => "You do not own this tile.",
    GameActionResult.TileNotInCity => "This tile does not belong to your city.",
    GameActionResult.TileOccupied => "That tile is already occupied.",
    GameActionResult.MissingResource => "This tile does not have the required resource.",
    GameActionResult.BuildingAlreadyInCity => "This city already has that building.",
    GameActionResult.NotACity => "That tile is not a city.",
    GameActionResult.CityNotOwned => "You do not own that city.",
    GameActionResult.CityFull => "This city cannot support more units.",
    GameActionResult.TroopNotTrainable => "That unit cannot be trained.",
    GameActionResult.InvalidTroopType => "Invalid unit type.",
    GameActionResult.NotACaptureTarget => "There is nothing to capture here.",
    GameActionResult.InvalidParameters => "Invalid action parameters.",
    _ => $"Action failed ({result}).",
  };
}
