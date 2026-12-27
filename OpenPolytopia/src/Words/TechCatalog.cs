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
    (Skill.AutoFreeze, "Auto-Freeze", "freezes everything around it wherever it goes"),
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
    (Skill.Carry, "Carry", "lands on shore or ice as the unit on board"),
    (Skill.Skate, "Skate", "goes a tile farther on ice, and one at a time on land"),
    (Skill.Creep, "Creep", "forests don't stop it, roads don't help it"),
    (Skill.Sneak, "Sneak", "enemies nearby don't stop it"),
    (Skill.Independent, "Independent", "takes up no room in a city"),
    (Skill.Static, "Static", "never becomes a veteran"),
  ];

  /// <summary>
  /// The color of a seat where nobody has chosen one: in the menus, in the rulebook, and in matches from before there was a shelf full of paint.
  /// In a match ask <see cref="ClientGameState.ColorOf"/>.
  /// </summary>
  public static Color SeatColor(uint seat) => PaintColor((byte)(seat <= SEATS ? seat : (seat % SEATS) + 1));
  private const uint SEATS = 16;

  /// <summary>The color of a player who may have chosen one, and may not.</summary>
  public static Color ColorOf(uint seat, byte paint) => paint > 0 ? PaintColor(paint) : SeatColor(seat);

  public static Color PaintColor(byte paint) => Paints.All[Math.Min(paint, Paints.COUNT)] is var pot ? new Color(pot.Red, pot.Green, pot.Blue) : default;

  /// <summary>Color of the four teams, on the board and on the signs.</summary>
  public static Color TeamColor(byte team) => team switch {
    1 => Color.FromHtml("#3FA7D6"),
    2 => Color.FromHtml("#E9A23B"),
    3 => Color.FromHtml("#4DB37E"),
    4 => Color.FromHtml("#DE6480"),
    _ => Colors.White,
  };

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
    BuildingType.Lighthouse => "Lighthouse",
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
    BuildingType.Windmill => "+1 person for every farm next to it",
    BuildingType.Sawmill => "+1 person for every lumber hut next to it",
    BuildingType.Forge => "+2 people for every mine next to it",
    BuildingType.Market => "+1 coin for every level of the workshops next to it",
    BuildingType.Sanctuary => "+1 coin for every wild animal next to it",
    BuildingType.IceBank => "Coins for everything that is frozen",
    BuildingType.Port => "Units go aboard. Ships trade up to 5 tiles away",
    BuildingType.Outpost => "Sleds trade up to 5 tiles away",
    BuildingType.Road => "Twice as fast, and it connects cities",
    BuildingType.Bridge => "",
    BuildingType.Algae => "Can be walked on, and carries a fruit",
    BuildingType.Fungi => "Grows on its own. Poisons enemies",
    BuildingType.Mycelium => "Connects cities within 3 tiles, heals who is next to it",
    BuildingType.Clathrus => "+1 coin for every level of the fungi next to it",
    BuildingType.AquaFarm => "Feeds windmills",
    BuildingType.Atoll => "Connects cities within 3 tiles",
    BuildingType.Temple or BuildingType.ForestTemple or BuildingType.MountainTemple or BuildingType.WaterTemple or BuildingType.IceTemple =>
      "Worth more with every other turn",
    BuildingType.AltarOfPeace or BuildingType.EmperorsTomb or BuildingType.EyeOfGod or BuildingType.GateOfPower or
      BuildingType.GrandBazaar or BuildingType.ParkOfFortune or BuildingType.TowerOfWisdom or BuildingType.CultOfCiru => "400 points",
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
      case TileActionKind.Disband: return "";
      case TileActionKind.GrowForest: return "";
      case TileActionKind.BurnForest: return "Leaves a field with crops";
      case TileActionKind.ClearForest: return "";
      case TileActionKind.DestroyBuilding: return match.Grid[position].Ruin ? "With whatever is inside" : "The people it brought leave with it";
      case TileActionKind.Decompose: return "Gone at the end of the turn, and its price comes back";
      case TileActionKind.Fertilize: return "Crops for this field";
      case TileActionKind.Flood: return "";
      case TileActionKind.Drain: return "";
      case TileActionKind.Disembark: return "";
      case TileActionKind.BreakIce: return "All of it, around the unit";
      case TileActionKind.Explode: return "Hurts and poisons every enemy next to it";
      case TileActionKind.Recover:
        return match.GetTroopStatus(position).HasFlag(TroopStatusFlags.Poisoned)
          ? "No more poison"
          : $"+{Math.Min(TileActions.RecoveryAt(match, position), match.MaxHpAt(position) - match.Troops[position].Hp)} health";
      case TileActionKind.Promote: return "All the health back, and 5 more";
      case TileActionKind.HealOthers: return "+4 health for the units next to it";
      case TileActionKind.Swarm: return "+1 movement for the units next to it";
      case TileActionKind.ExamineRuin: return "";
      case TileActionKind.HarvestStarfish: return "";
      case TileActionKind.EnchantAnimal: return "A Polytaur takes its place";
      case TileActionKind.FreezeArea: return "Water, land and enemies next to it";
      case TileActionKind.UpgradeScout or TileActionKind.UpgradeRammer or TileActionKind.UpgradeBomber: {
        var ship = match.Troops[TileActions.UpgradeOf(action)];
        return TroopNumbers(ship);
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
