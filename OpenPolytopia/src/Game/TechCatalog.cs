namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Static catalog of colors, display names, descriptions, and error messages for the client UI.</summary>
public static partial class TechCatalog {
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

  /// <summary>What a technology gives besides units and buildings.</summary>
  private static readonly (string Tech, string Gift, TribeType? Tribe, TribeType[] NotFor)[] _techGifts = [
    (TechIds.CLIMBING, "Climb mountains, and defend better up there", null, []),
    (TechIds.PHILOSOPHY, "Every technology costs a third less", null, []),
    (TechIds.FISHING, "Units go aboard in ports", null, [TribeType.Polaris, TribeType.Cymanti, TribeType.Aquarion]),
    (TechIds.SAILING, "Cross the ocean", null, [TribeType.Polaris]),
    (TechIds.NAVIGATION, "Collect starfish (8✪)", null, []),
    (TechIds.AQUATISM, "Defend better on water", null, [TribeType.Polaris]),
    (TechIds.AQUATISM, "Everybody goes a tile farther on ice, and defends better there", TribeType.Polaris, []),
    (TechIds.HUNTING, "Turn wild animals into Polytaurs", TribeType.Elyrion, []),
    (TechIds.ARCHERY, "Defend better in forests", null, []),
    (TechIds.FORESTRY, "Clear forests (+1✪)", null, [TribeType.Elyrion]),
    (TechIds.SPIRITUALISM, "Grow forests", null, []),
    (TechIds.ROADS, "Flood the ground below a unit", TribeType.Aquarion, []),
    (TechIds.ROADS, "Units that swim onto flooded land get a bubble: +1 movement", TribeType.Aquarion, []),
    (TechIds.CONSTRUCTION, "Burn forests into crops", null, [TribeType.Elyrion, TribeType.Aquarion, TribeType.Cymanti]),
    (TechIds.CONSTRUCTION, "Fertilize flooded fields: crops, without burning a forest", TribeType.Aquarion, []),
    (TechIds.CONSTRUCTION, "Decompose buildings, and get back all they have cost", TribeType.Cymanti, []),
    (TechIds.CONSTRUCTION, "Fungi grow a level taller", TribeType.Cymanti, []),
    (TechIds.FREE_SPIRIT, "Disband units", null, []),
    (TechIds.CHIVALRY, "Destroy buildings", null, [TribeType.Cymanti]),
    (TechIds.DIPLOMACY, "Embassies and peace treaties", null, []),
    (TechIds.DIPLOMACY, "See the capital of everybody you meet", null, []),
  ];

  /// <summary>Skills in the words of the rule book, the ones that matter most in play first.</summary>
  private static readonly (Skill Skill, string Name, string Meaning)[] _skills = [
    (Skill.Dash, "Dash", "can attack after moving"),
    (Skill.Escape, "Escape", "can move again after attacking"),
    (Skill.Persist, "Persist", "attacks again every time it kills"),
    (Skill.DoubleAttack, "Double Strike", "attacks twice every turn"),
    (Skill.Convert, "Convert", "brings an enemy unit to your side"),
    (Skill.Infiltrate, "Infiltrate", "slips into an enemy city, takes its coins and starts a revolt"),
    (Skill.Splash, "Splash", "also reaches the enemies next to the target"),
    (Skill.Stomp, "Stomp", "hurts every enemy around the tile where it stops"),
    (Skill.Tentacles, "Tentacles", "hurts enemies as soon as they are close"),
    (Skill.Explode, "Explode", "blows up, also after an attack: it hurts and poisons the enemies around it"),
    (Skill.Eat, "Eat", "grows a new segment with every kill"),
    (Skill.Grow, "Grow", "turns into something bigger after a few turns"),
    (Skill.Heal, "Heal", "can heal the friendly units around it"),
    (Skill.Boost, "Boost", "can make the friendly units around it faster"),
    (Skill.FreezeArea, "Freeze Area", "can freeze everything around it"),
    (Skill.AutoFreeze, "Auto-Freeze", "freezes water and enemies around it wherever it goes"),
    (Skill.Freeze, "Freeze", "whoever it attacks is frozen for a turn"),
    (Skill.Poison, "Poison", "whoever it attacks is poisoned"),
    (Skill.Drench, "Drench", "floods the ground it hits, with or without somebody on it"),
    (Skill.AutoFlood, "Flood", "floods the ground it walks on"),
    (Skill.Algae, "Algae", "leaves algae where it swims"),
    (Skill.Surprise, "Surprise", "enemies cannot strike back"),
    (Skill.Stiff, "Stiff", "does not strike back"),
    (Skill.Fortify, "Fortify", "defends better inside your cities"),
    (Skill.Scout, "Scout", "sees two tiles away"),
    (Skill.Hide, "Hide", "enemies see it only from the next tile"),
    (Skill.Detect, "Detect", "sees hidden units"),
    (Skill.Fly, "Fly", "flies over everything"),
    (Skill.Amphibious, "Amphibious", "walks and swims, but dry land stops it"),
    (Skill.Water, "Water", "moves on water"),
    (Skill.Carry, "Carry", "lands on the shore as the unit on board"),
    (Skill.Skate, "Skate", "goes a tile farther on ice, and one at a time on land"),
    (Skill.Creep, "Creep", "forests don't stop it, roads don't help it"),
    (Skill.Sneak, "Sneak", "enemies nearby don't stop it"),
    (Skill.Independent, "Independent", "takes up no room in a city"),
    (Skill.Static, "Static", "never becomes a veteran"),
  ];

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
    TribeType.Luxidoor => Color.FromHtml("#D29D92"),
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
    TribeType.Luxidoor => Color.FromHtml("#3E7D4F"),
    _ => Color.FromHtml("#5C9440"),
  };

  public static string TechDisplayName(string techId) {
    if (string.IsNullOrWhiteSpace(techId)) return "";
    var parts = techId.Split(['_', '-', ' '], StringSplitOptions.RemoveEmptyEntries);
    for (var i = 0; i < parts.Length; i++) {
      var part = parts[i].ToLowerInvariant();
      parts[i] = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(part);
    }
    return string.Join(' ', parts);
  }

  /// <summary>What a technology gives to a tribe: units and buildings with their price, and everything else in words.</summary>
  public sealed record TechGifts(IReadOnlyList<(TroopType Type, Troop Stats, uint Cost)> Units, IReadOnlyList<(BuildingType Type, Building Building)> Works, IReadOnlyList<string> Words);

  public static TechGifts GiftsOf(string techId, TribeType tribe, TechTreeDefinition tree, BuildingManager buildings, TroopManager troops) {
    ArgumentNullException.ThrowIfNull(tree);
    ArgumentNullException.ThrowIfNull(buildings);
    ArgumentNullException.ThrowIfNull(troops);

    bool Gives(string? requiredTech) => requiredTech != null && tree.Resolve(requiredTech) == techId;
    var units = new List<(TroopType, Troop, uint)>();
    foreach (var type in _troopTypes) {
      if (!troops.IsRegistered(type) || !troops.BelongsTo(tribe, type) || !Gives(troops[type].RequiredTech)) continue;
      // Some ships are never trained: another one becomes them, for a price.
      var troop = troops[type];
      if (troop.Cost > 0) units.Add((type, troop, troop.Cost));
      else if (troop.UpgradeCost > 0 && buildings[BuildingType.Port]?.IsFor(tribe) == true) units.Add((type, troop, troop.UpgradeCost));
    }
    var works = new List<(BuildingType, Building)>();
    foreach (var type in _buildingTypes) {
      if (buildings[type] is { } building && building.IsFor(tribe) && Gives(building.TechFor(tribe))) works.Add((type, building));
    }
    var words = new List<string>();
    foreach (var (tech, gift, only, notFor) in _techGifts) {
      if (Gives(tech) && (only == null || only == tribe) && Array.IndexOf(notFor, tribe) < 0) words.Add(gift);
    }
    return new TechGifts(units, works, words);
  }

  /// <summary>Everything a technology gives to a tribe, in a line.</summary>
  public static string TechDescription(string techId, TribeType tribe, TechTreeDefinition tree, BuildingManager buildings, TroopManager troops) {
    var gifts = GiftsOf(techId, tribe, tree, buildings, troops);
    var all = new List<string>();
    foreach (var (type, _, cost) in gifts.Units) all.Add($"{TroopDisplayName(type)} ({cost}✪)");
    foreach (var (type, building) in gifts.Works) all.Add($"{BuildingDisplayName(type)} ({building.Cost}✪)");
    all.AddRange(gifts.Words);
    return all.Count > 0 ? string.Join(" · ", all) : "Opens the way to what comes next";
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
    BuildingType.EmperorsTomb => "Emperor's Tomb",
    _ => Spaced(type.ToString()).Replace(" Of ", " of ", StringComparison.Ordinal),
  };

  /// <summary>What a building is for, when its card doesn't say it already.</summary>
  public static string BuildingHint(BuildingType type) => type switch {
    BuildingType.Windmill => "+1 population for every farm around it",
    BuildingType.Sawmill => "+1 population for every lumber hut around it",
    BuildingType.Forge => "+2 population for every mine around it",
    BuildingType.Market => "Coins every turn for the workshops around it",
    BuildingType.Sanctuary => "Coins every turn for the animals around it, and calls new ones",
    BuildingType.IceBank => "Coins every turn for everything that is frozen on the whole map, land and water",
    BuildingType.Port => "Units go aboard here; ports with up to 5 tiles of water between them connect cities",
    BuildingType.Outpost => "Outposts with up to 5 tiles of ice or water between them connect cities",
    BuildingType.Road => "Moving from road to road takes half the movement; roads connect cities",
    BuildingType.Bridge => "Crosses the water between two shores",
    BuildingType.Algae => "Everybody can walk on them, and Cymanti without stopping. A fruit comes with them, and there is room for something else on top",
    BuildingType.Fungi => "Grows a level every turn, up to 2, or 3 with Recycling: one more population each time. It poisons the enemies who walk on it",
    BuildingType.Mycelium => "Its roots join the cities within 3 tiles; units next to it get 4 health back every turn, and no poison lasts",
    BuildingType.Clathrus => "A coin every turn for every level of the fungi around it",
    BuildingType.AquaFarm => "Windmills next to it grind kelp as if it were a crop",
    BuildingType.Atoll => "Its currents join the cities, and the other atolls, that are no more than 3 tiles of water away",
    BuildingType.Temple or BuildingType.ForestTemple or BuildingType.MountainTemple or BuildingType.WaterTemple or BuildingType.IceTemple =>
      "Worth more points the older it gets",
    BuildingType.AltarOfPeace or BuildingType.EmperorsTomb or BuildingType.EyeOfGod or BuildingType.GateOfPower or
      BuildingType.GrandBazaar or BuildingType.ParkOfFortune or BuildingType.TowerOfWisdom or BuildingType.CultOfCiru => "A monument: 400 points",
    _ => "",
  };

  public static string WonderName(Wonder wonder) => BuildingDisplayName(Monuments.BuildingOf(wonder));

  /// <summary>What it takes to earn a monument.</summary>
  public static string WonderTask(Wonder wonder) => wonder switch {
    Wonder.AltarOfPeace => "Don't attack anybody for 5 turns",
    Wonder.EmperorsTomb => "Put 100 coins aside",
    Wonder.EyeOfGod => "Find the 4 lighthouses in the corners of the map",
    Wonder.GateOfPower => "Take down 10 enemy units",
    Wonder.GrandBazaar => "Connect 5 cities to your capital",
    Wonder.ParkOfFortune => "Grow a city to level 5",
    Wonder.TowerOfWisdom => "Research every technology",
    Wonder.CultOfCiru => "Convert 3 enemy units",
    _ => "",
  };

  public static string TileActionName(TileActionKind action) => action switch {
    TileActionKind.HarvestStarfish => "Collect Starfish",
    TileActionKind.Swarm => "Boost Others",
    TileActionKind.UpgradeScout or TileActionKind.UpgradeRammer or TileActionKind.UpgradeBomber =>
      TroopDisplayName(TileActions.UpgradeOf(action)),
    _ => Spaced(action.ToString()),
  };

  /// <summary>What an action does, with the numbers of the tile it is for.</summary>
  public static string TileActionHint(IMatch match, Vector2I position, TileActionKind action) {
    ArgumentNullException.ThrowIfNull(match);
    switch (action) {
      case TileActionKind.Disband: return "Send the unit home";
      case TileActionKind.GrowForest: return "Plant a forest on this field";
      case TileActionKind.BurnForest: return "Turn the forest into a field with crops";
      case TileActionKind.ClearForest: return "Cut the forest down for a coin";
      case TileActionKind.DestroyBuilding: return match.Grid[position].Ruin ? "Clear the ruin away, with whatever is inside" : "Tear the building down, with the population it brought";
      case TileActionKind.Decompose: return "Leave it to the microbes: it's gone at the end of the turn, and everything it has cost comes back";
      case TileActionKind.Fertilize: return "Crops grow on this flooded field";
      case TileActionKind.Flood: return "Let the water in below the unit; takes the turn";
      case TileActionKind.Drain: return "Get the water out from below the unit; takes the turn";
      case TileActionKind.Disembark: return "Leave the ship here; takes the turn";
      case TileActionKind.BreakIce: return "Turn the ice back into water; takes the turn of a unit nearby";
      case TileActionKind.Explode: return "Blow up: hurts and poisons the enemies around. There is always time for it, also after an attack";
      case TileActionKind.Recover:
        return match.GetTroopStatus(position).HasFlag(TroopStatusFlags.Poisoned)
          ? "Rest until the poison is gone; takes the turn"
          : $"Get {Math.Min(TileActions.RecoveryAt(match, position), match.MaxHpAt(position) - match.Troops[position].Hp)} health back; takes the turn. Units that do nothing all turn recover anyway.";
      case TileActionKind.Promote: return "Three kills make a veteran: all the health back, and 5 more. Doesn't take the turn";
      case TileActionKind.HealOthers: return "4 health back to the friendly units around; takes the turn";
      case TileActionKind.Swarm: return "+1 movement to the friendly units around, until somebody attacks them";
      case TileActionKind.ExamineRuin: return "Coins, a technology, people, an explorer or a veteran: something is inside";
      case TileActionKind.HarvestStarfish: return $"{TileActions.STARFISH_STARS} coins; takes the turn";
      case TileActionKind.EnchantAnimal: return "The animal becomes a Polytaur: 15 health, attack 3, needs no city";
      case TileActionKind.FreezeArea: return "Freeze the water, the land and the enemies around";
      case TileActionKind.UpgradeScout or TileActionKind.UpgradeRammer or TileActionKind.UpgradeBomber: {
        var ship = match.Troops[TileActions.UpgradeOf(action)];
        return $"{TroopNumbers(ship)}. The unit on board keeps its health, and its turn";
      }
      default: return "";
    }
  }

  /// <summary>The numbers of a unit, spelled out.</summary>
  public static string TroopNumbers(Troop troop) {
    ArgumentNullException.ThrowIfNull(troop);
    return $"Attack {Number(troop.Attack)}, defense {Number(troop.Defense)}, movement {troop.Movement}, range {troop.Range}";
  }

  /// <summary>A number as the rule book writes it, whatever the language of the computer.</summary>
  public static string Number(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);

  public static string RuinRewardText(RuinReward reward) => reward switch {
    RuinReward.Stars => $"+{TileActions.RUIN_STARS} coins",
    RuinReward.Tech => "a forgotten technology",
    RuinReward.Population => "people looking for a home: +3 population",
    RuinReward.Explorer => "an explorer who knows the way",
    RuinReward.Veteran => "a veteran who joins you",
    RuinReward.LostCity => "a sunken city",
    _ => "nothing",
  };

  public static string TribeName(TribeType tribe) => tribe switch {
    TribeType.XinXi => "Xin-Xi",
    TribeType.AiMo => "Ai-Mo",
    _ => tribe.ToString(),
  };

  /// <summary>What makes a tribe different from the others.</summary>
  public static string TribeStory(TribeType tribe) => tribe switch {
    TribeType.Imperius => "Fruit on every hill, and a city that grows from the first turn",
    TribeType.Bardur => "In their snow nothing grows but berries: the hunt feeds the first cities",
    TribeType.Oumaji => "A desert with nothing in the way, and a rider to cross it",
    TribeType.Kickoo => "Islands, palm trees and more fish than they can eat",
    TribeType.Vengir => "Barren rocks rich in ore, and a swordsman from the first turn",
    TribeType.Elyrion => "They never harm a forest: wild animals turn into Polytaurs, and eggs into dragons",
    TribeType.XinXi => "Cherry trees at the feet of high mountains that hide a lot of ore",
    TribeType.Zebasi => "An open savanna, and farmers who know what to do with it",
    TribeType.Hoodrick => "Autumn woods, and an archer behind the trees",
    TribeType.AiMo => "Quiet highlands, and a mind bender who has thought about it for a long time",
    TribeType.Quetzali => "A jungle rich in fruit, and a defender who guards it",
    TribeType.Yadakk => "Open plains and long roads, good for trade",
    TribeType.Polaris => "Whatever they take freezes, land and sea, and they slide over it while the others look for a boat",
    TribeType.Aquarion => "Their land is under water, and they like it that way: the whole army swims, and no ship is needed",
    TribeType.Cymanti => "Insects: poison, spores that grow like farms, and nothing that looks like a soldier",
    TribeType.Luxidoor => "They have never had to learn a thing: their palace is bigger than anybody else's",
    _ => "",
  };

  public static string TroopDisplayName(TroopType type) => Spaced(type.ToString());

  /// <summary>The skills of a unit with their meaning, in the order of the rule book.</summary>
  public static IEnumerable<(string Name, string Meaning)> SkillsOf(Troop troop) {
    ArgumentNullException.ThrowIfNull(troop);
    foreach (var (skill, name, meaning) in _skills) {
      if (troop.Skills.HasSkill(skill)) yield return (name, meaning);
    }
  }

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
    GameActionResult.NotEnoughStars => "Not enough coins.",
    GameActionResult.TechNotFound => "Technology not found.",
    GameActionResult.TechAlreadyResearched => "Technology is already researched.",
    GameActionResult.TechLocked => "Research the required technology first.",
    GameActionResult.InvalidBuilding => "Invalid building type.",
    GameActionResult.WrongTile => "That cannot be done on this tile.",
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
    GameActionResult.DiplomacyBlocked => "You cannot do that to them now.",
    GameActionResult.HiddenEnemy => "Something is hiding there!",
    GameActionResult.NothingToDo => "There is nothing to gain from it.",
    GameActionResult.NotEnoughKills => "That unit needs more victories first.",
    _ => $"Action failed ({result}).",
  };
}
