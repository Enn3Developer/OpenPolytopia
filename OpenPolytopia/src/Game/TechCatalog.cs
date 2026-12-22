namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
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

  // cspell:disable
  private static readonly string[] _polarisCities = [
    "Glacia", "Frosti", "Borealis", "Nivalis", "Tundra", "Svalbard", "Isfjord", "Rime",
    "Skadi", "Vinter", "Kaldor", "Nordis", "Crystal", "Flake", "Polaris", "Sleet",
  ];

  private static readonly string[] _aquarionCities = [
    "Coralia", "Nereid", "Pelagia", "Thalassa", "Marella", "Tidal", "Laguna", "Reef",
    "Atoll", "Triton", "Beryl", "Brine", "Cove", "Kelp", "Pearl", "Siren",
  ];

  private static readonly string[] _cymantiCities = [
    "Sporea", "Mycel", "Funga", "Hypha", "Blight", "Lichen", "Mire", "Pustule",
    "Carapace", "Mantis", "Chitin", "Mandible", "Vesper", "Toadstool", "Moss", "Venom",
  ];
  // cspell:enable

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
    ["autofreeze"] = "Auto-Freeze",
    ["boost"] = "Boost",
    ["carry"] = "Carry",
    ["convert"] = "Convert",
    ["creep"] = "Creep",
    ["dash"] = "Dash",
    ["detect"] = "Detect",
    ["eat"] = "Eat",
    ["escape"] = "Escape",
    ["explode"] = "Explode",
    ["floating"] = "Floating",
    ["fly"] = "Fly",
    ["fortify"] = "Fortify",
    ["freeze"] = "Freeze",
    ["grow"] = "Grow",
    ["heal"] = "Heal",
    ["hide"] = "Hide",
    ["independent"] = "Independent",
    ["infiltrate"] = "Infiltrate",
    ["navigate"] = "Navigate",
    ["persist"] = "Persist",
    ["poison"] = "Poison",
    ["scout"] = "Scout",
    ["skate"] = "Skate",
    ["sneak"] = "Sneak",
    ["splash"] = "Splash",
    ["static"] = "Static",
    ["stiff"] = "Stiff",
    ["stomp"] = "Stomp",
    ["surprise"] = "Surprise",
    ["water"] = "Water",
  };

  private static readonly Dictionary<string, string> _skillTooltips = new(StringComparer.OrdinalIgnoreCase) {
    ["autofreeze"] = "Freezes adjacent water into ice and freezes nearby enemies",
    ["boost"] = "Grants adjacent allies extra attack and movement",
    ["creep"] = "Ignores terrain and enemy zone of control",
    ["eat"] = "Defeating an enemy grows a new Centipede segment",
    ["explode"] = "Detonates to damage and poison adjacent enemies",
    ["freeze"] = "Freezes target enemy unit for one turn",
    ["hide"] = "Invisible beyond 1 tile; 0.5x defense",
    ["infiltrate"] = "Steals stars and spawns rebels in enemy city",
    ["detect"] = "Reveals hidden Cloaks within 2 tiles",
    ["poison"] = "Applies poison that weakens target defense",
    ["skate"] = "Glides across ice tiles with doubled movement",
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
    TribeType.Imperius => Color.FromHtml("#86B956"),
    TribeType.Bardur => Color.FromHtml("#9BB08F"),
    TribeType.Oumaji => Color.FromHtml("#E6C47C"),
    TribeType.Kickoo => Color.FromHtml("#5DBE79"),
    TribeType.Vengir => Color.FromHtml("#7A6C7E"),
    TribeType.Elyrion => Color.FromHtml("#8CC7A8"),
    TribeType.XinXi => Color.FromHtml("#A3C267"),
    TribeType.Zebasi => Color.FromHtml("#DDB154"),
    TribeType.Hoodrick => Color.FromHtml("#A9A04E"),
    TribeType.AiMo => Color.FromHtml("#86C4AE"),
    TribeType.Quetzali => Color.FromHtml("#57A85E"),
    TribeType.Yadakk => Color.FromHtml("#C9B469"),
    TribeType.Polaris => Color.FromHtml("#DCE9EE"),
    TribeType.Aquarion => Color.FromHtml("#D9CB9A"),
    TribeType.Cymanti => Color.FromHtml("#8E9A3F"),
    _ => Color.FromHtml("#86B956"),
  };

  /// <summary>Beach where the land of a biome meets the sea.</summary>
  public static Color BiomeShoreColor(TribeType biome) => biome switch {
    TribeType.Bardur => Color.FromHtml("#B9B6AE"),
    TribeType.Vengir => Color.FromHtml("#5E5460"),
    TribeType.Elyrion => Color.FromHtml("#E2D0DE"),
    TribeType.AiMo => Color.FromHtml("#CFCBBE"),
    TribeType.Polaris => Color.FromHtml("#F1F6F7"),
    TribeType.Aquarion => Color.FromHtml("#F2E4BE"),
    TribeType.Cymanti => Color.FromHtml("#A39569"),
    _ => Color.FromHtml("#EFDCAE"),
  };

  public static Color BiomeForestColor(TribeType biome) => biome switch {
    TribeType.Imperius => Color.FromHtml("#5C9440"),
    TribeType.Bardur => Color.FromHtml("#3F6B52"),
    TribeType.Oumaji => Color.FromHtml("#8A9A48"),
    TribeType.Kickoo => Color.FromHtml("#2F9160"),
    TribeType.Vengir => Color.FromHtml("#4A3F50"),
    TribeType.Elyrion => Color.FromHtml("#A877C2"),
    TribeType.XinXi => Color.FromHtml("#E59AB4"),
    TribeType.Zebasi => Color.FromHtml("#9A9440"),
    TribeType.Hoodrick => Color.FromHtml("#C7702F"),
    TribeType.AiMo => Color.FromHtml("#3F8C86"),
    TribeType.Quetzali => Color.FromHtml("#2C7A48"),
    TribeType.Yadakk => Color.FromHtml("#8A8A46"),
    TribeType.Polaris => Color.FromHtml("#8FC3DA"),
    TribeType.Aquarion => Color.FromHtml("#D9796B"),
    TribeType.Cymanti => Color.FromHtml("#6E4B72"),
    _ => Color.FromHtml("#5C9440"),
  };

  public static string TechDisplayName(string techId) {
    if (string.IsNullOrWhiteSpace(techId)) return "";
    if (techId == TroopMovement.FOREST_MAGIC) return "Forest Magic";
    var explicitName = techId switch {
      "sanctuary" => "Sanctuary",
      "dragon_taming" => "Dragon Taming",
      "frostwork" => "Frostwork",
      "sledding" => "Sledding",
      "polarism" => "Polarism",
      "ice_fortress" => "Ice Fortress",
      "ice_bank" => "Ice Bank",
      "waterways" => "Waterways",
      "tridentions" => "Tridentions",
      "mycelium" => "Mycelium",
      "fungi" => "Fungi",
      "hexapods" => "Hexapods",
      "raychi" => "Raychi",
      "doomux" => "Doomux",
      _ => null,
    };
    if (explicitName != null) return explicitName;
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
      "frostwork" => "Train Mooni (Auto-Freeze) & build Ice Outposts (+1 Pop)",
      "sledding" => "Train Battle Sleds (Skate on ice with Dash & Escape)",
      "polarism" => "Boost ice skating speed & frozen territory economy",
      "ice_fortress" => "Train Ice Fortresses (Armored ranged ice artillery)",
      "ice_bank" => "Build Ice Bank (Bonus stars from frozen tiles)",
      "waterways" => "Train Amphibians (Move seamlessly across land & water)",
      "tridentions" => "Train Tridentions (Ranged amphibious riders with Persist)",
      "mycelium" => "Train Shamans (Boost allies) & grow Algae water bridges",
      "fungi" => "Build Fungi (+2 Pop; poisons adjacent enemies)",
      "hexapods" => "Train Hexapods (Fast stealth insects with Creep & Escape)",
      "raychi" => "Train Raychi (Fast naval bugs that Explode into Algae)",
      "doomux" => "Train Doomux (Armored bugs that Explode on death)",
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
    _ => Spaced(type.ToString()),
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
    (TribeType)12 => "Polaris: Starts with Frostwork & Mooni (Frozen Glaciers)",
    (TribeType)13 => "Aquarion: Starts with Waterways & Amphibian (Coral Seas)",
    (TribeType)14 => "Cymanti: Starts with Mycelium & Shaman (Toxic Spores)",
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
    _ => Spaced(type.ToString()),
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

  public static string BotDifficultyName(byte difficulty) => difficulty switch {
    0 => "Easy",
    1 => "Normal",
    2 => "Hard",
    3 => "Crazy",
    _ => "Normal",
  };

  public static string? SpecialTribeCityName(int tribeId, uint cityId, Vector2I position) {
    var names = tribeId switch {
      12 => _polarisCities,
      13 => _aquarionCities,
      14 => _cymantiCities,
      _ => null,
    };
    if (names == null) return null;

    var x = unchecked((uint)position.X);
    var y = unchecked((uint)position.Y);
    var index = unchecked(cityId + (x * 7u) + (y * 13u)) % (uint)names.Length;
    return names[index];
  }

  internal static string Spaced(string value) {
    if (string.IsNullOrEmpty(value)) return value;
    var sb = new StringBuilder(value.Length + 4);
    for (var i = 0; i < value.Length; i++) {
      var ch = value[i];
      if (i > 0 && char.IsUpper(ch) && (char.IsLower(value[i - 1]) || (i + 1 < value.Length && char.IsLower(value[i + 1]))))
        sb.Append(' ');
      sb.Append(ch);
    }
    return sb.ToString();
  }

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
