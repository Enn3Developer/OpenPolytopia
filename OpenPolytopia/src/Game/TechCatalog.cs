namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Static catalog of colors, display names, descriptions, and error messages for the client UI.</summary>
public static class TechCatalog {
  private static readonly BuildingType[] _buildingTypes = Enum.GetValues<BuildingType>();
  private static readonly TroopType[] _troopTypes = Enum.GetValues<TroopType>();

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
    ["sailing"] = "Embark via Ports onto water",
    ["ramming"] = "Embark as Rammer ships",
    ["navigation"] = "Ocean sailing",
    ["chivalry"] = "Burn forests",
    ["diplomacy"] = "Embassies & peace",
    ["free_spirit"] = "Disband units",
    ["spiritualism"] = "Grow forests",
    ["construction"] = "Destroy buildings",
  };

  private static readonly Dictionary<string, string> _skillDisplayNames = new(StringComparer.OrdinalIgnoreCase) {
    ["amphibious"] = "Amphibious",
    ["carry"] = "Carry",
    ["convert"] = "Convert",
    ["creep"] = "Creep",
    ["dash"] = "Dash",
    ["detect"] = "Detect",
    ["escape"] = "Escape",
    ["floating"] = "Floating",
    ["fly"] = "Fly",
    ["fortify"] = "Fortify",
    ["grow"] = "Grow",
    ["heal"] = "Heal",
    ["hide"] = "Hide",
    ["independent"] = "Independent",
    ["infiltrate"] = "Infiltrate",
    ["navigate"] = "Navigate",
    ["persist"] = "Persist",
    ["scout"] = "Scout",
    ["sneak"] = "Sneak",
    ["splash"] = "Splash",
    ["static"] = "Static",
    ["stiff"] = "Stiff",
    ["stomp"] = "Stomp",
    ["surprise"] = "Surprise",
    ["water"] = "Water",
  };

  private static readonly Dictionary<string, string> _skillTooltips = new(StringComparer.OrdinalIgnoreCase) {
    ["creep"] = "Ignores terrain and enemy zone of control",
    ["hide"] = "Invisible beyond 1 tile; 0.5x defense",
    ["infiltrate"] = "Steals stars and spawns rebels in enemy city",
    ["detect"] = "Reveals hidden Cloaks within 2 tiles",
    ["sneak"] = "Ignores enemy zone of control when moving",
    ["dash"] = "Can attack after moving",
    ["escape"] = "Can move again after attacking",
    ["fortify"] = "Bonus defense inside friendly cities",
    ["persist"] = "Attacks again immediately after defeating a target",
    ["heal"] = "Restores health to adjacent friendly units",
    ["convert"] = "Converts enemy units instead of dealing damage",
    ["surprise"] = "Enemies cannot retaliate against this attack",
    ["splash"] = "Deals damage to enemies adjacent to the target",
    ["stiff"] = "Cannot retaliate when attacked",
    ["stomp"] = "Deals damage to adjacent enemies on arrival",
    ["scout"] = "Increased vision range",
    ["independent"] = "Does not count toward city unit limit",
    ["carry"] = "Transports an embarked land unit",
    ["floating"] = "Cannot be destroyed by water hazards",
    ["water"] = "Can move on water and ocean tiles",
    ["fly"] = "Flies over terrain and ignores obstacles",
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
    TribeType.XinXi => new(0.42f, 0.68f, 0.38f),
    TribeType.Zebasi => new(0.84f, 0.74f, 0.34f),
    TribeType.Hoodrick => new(0.36f, 0.60f, 0.28f),
    TribeType.AiMo => new(0.34f, 0.72f, 0.68f),
    TribeType.Quetzali => new(0.20f, 0.64f, 0.34f),
    TribeType.Yadakk => new(0.78f, 0.60f, 0.34f),
    _ => new(0.45f, 0.74f, 0.33f),
  };

  public static Color BiomeForestColor(TribeType biome) => biome switch {
    TribeType.Imperius => new(0.20f, 0.48f, 0.19f),
    TribeType.Bardur => new(0.18f, 0.31f, 0.25f),
    TribeType.Oumaji => new(0.42f, 0.54f, 0.22f),
    TribeType.Kickoo => new(0.13f, 0.46f, 0.26f),
    TribeType.Vengir => new(0.22f, 0.18f, 0.26f),
    TribeType.Elyrion => new(0.68f, 0.26f, 0.66f),
    TribeType.XinXi => new(0.96f, 0.45f, 0.71f),
    TribeType.Zebasi => new(0.42f, 0.52f, 0.18f),
    TribeType.Hoodrick => new(0.85f, 0.47f, 0.02f),
    TribeType.AiMo => new(0.14f, 0.46f, 0.48f),
    TribeType.Quetzali => new(0.08f, 0.40f, 0.22f),
    TribeType.Yadakk => new(0.34f, 0.46f, 0.26f),
    _ => new(0.20f, 0.48f, 0.19f),
  };

  public static string TechDisplayName(string techId) {
    if (string.IsNullOrWhiteSpace(techId)) return "";
    if (techId == TroopMovement.FOREST_MAGIC) return "Forest Magic";
    if (techId == "sanctuary") return "Sanctuary";
    if (techId == "dragon_taming") return "Dragon Taming";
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

    var curated = techId switch {
      TroopMovement.FOREST_MAGIC => "Enchant forest animals (+1 Pop)",
      "sanctuary" => "Build Sanctuary (+1 Pop, +1★/turn) & Lumber Hut in forests",
      "dragon_taming" => "Train Knights & master ancient forest beasts",
      "trade" => "Build Markets (+2 Pop per Sawmill, +1★/turn)",
      "roads" => "Build Roads (2× movement even in forests; +1 Pop to capital & connected cities)",
      "archery" => "Train Archers, Forest defense bonus (1.5×)",
      "climbing" => "Climb Mountains, Mountain defense bonus (1.5×)",
      "aquatism" => "Build Water Temples, Water/Ocean defense bonus (1.5×)",
      "philosophy" => "Train Mind Benders (Convert enemies & Heal allies)",
      _ => null,
    };
    if (curated != null) return curated;

    var unlocks = new List<string>();

    foreach (var buildingType in _buildingTypes) {
      if (buildings[buildingType] is { } building && building.RequiredTech == techId)
        unlocks.Add(BuildingDisplayName(buildingType));
    }

    foreach (var troopType in _troopTypes) {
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
    BuildingType.Market => "Market",
    BuildingType.Sanctuary => "Sanctuary",
    _ => type.ToString(),
  };

  public static string TribeSummary(TribeType tribe) => tribe switch {
    TribeType.Imperius => "Imperius: Starts with Organization (Fruit & 7★)",
    TribeType.Bardur => "Bardur: Starts with Hunting (Dense Forests & Animals)",
    TribeType.Oumaji => "Oumaji: Starts with Riding (Open Plains & Crops)",
    TribeType.Kickoo => "Kickoo: Starts with Fishing (Islands, Fish & Fruit)",
    TribeType.Vengir => "Vengir: Starts with Climbing (Mountains & Rich Ore)",
    TribeType.Elyrion => "Elyrion: Starts with Forest Magic & Sanctuaries",
    TribeType.XinXi => "Xin-Xi: Starts with Climbing (Cherry Peaks & Rich Ore)",
    TribeType.Zebasi => "Zebasi: Starts with Organization (Golden Savanna & Crops)",
    TribeType.Hoodrick => "Hoodrick: Starts with Hunting & Archer (Autumn Woods)",
    TribeType.AiMo => "Ai-Mo: Starts with Climbing (Highland Peaks & Fruit)",
    TribeType.Quetzali => "Quetzali: Starts with Organization & Defender (Emerald Jungle)",
    TribeType.Yadakk => "Yadakk: Starts with Riding (Ochre Plains & Trade Routes)",
    _ => tribe.ToString(),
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

  public static string SkillDisplayName(Skill skill) => SkillDisplayName(skill.ToString());

  public static string SkillDisplayName(string skillName) =>
    string.IsNullOrWhiteSpace(skillName)
      ? ""
      : _skillDisplayNames.TryGetValue(skillName, out var displayName)
        ? displayName
        : skillName;

  public static string SkillTooltip(Skill skill) => SkillTooltip(skill.ToString());

  public static string SkillTooltip(string skillName) =>
    string.IsNullOrWhiteSpace(skillName)
      ? ""
      : _skillTooltips.TryGetValue(skillName, out var tooltip)
        ? tooltip
        : "";

  public static string TribeDraftModeName(byte mode) => mode switch {
    0 => "Free Pick",
    1 => "Unique Tribes",
    2 => "Mirror Match",
    _ => "Free Pick",
  };

  public static string DiplomacyStateName(byte state) => state switch {
    0 => "Neutral",
    1 => "Peace Offered",
    2 => "Peace",
    3 => "War",
    _ => "Neutral",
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
