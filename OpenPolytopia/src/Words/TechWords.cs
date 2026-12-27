namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Common;
using Common.Gameplay;

/// <summary>What a technology gives to a tribe: units and buildings with their price, and everything else in words.</summary>
public sealed record TechGifts(IReadOnlyList<(TroopType Type, Troop Stats, uint Cost)> Units, IReadOnlyList<(BuildingType Type, Building Building)> Works, IReadOnlyList<string> Words);

/// <summary>What there is to say about the technologies.</summary>
internal static class TechWords {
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

  /// <summary>What the rulebook says about them, in a sentence.</summary>
  private static readonly Dictionary<string, string> _stories = new() {
    [TechIds.CLIMBING] = "Mountains stop being walls and become watchtowers.",
    [TechIds.MINING] = "Somebody hits a mountain with a hammer, and the mountain answers.",
    [TechIds.MEDITATION] = "Somebody climbs up there, sits down, and comes back with the plans of a temple.",
    [TechIds.SMITHERY] = "Fire, iron and patience: swords for the army, a forge for the city.",
    [TechIds.PHILOSOPHY] = "Thinking about thinking. After that, all the rest is easier to learn.",
    [TechIds.FISHING] = "Wet feet, full nets, and the first boats.",
    [TechIds.SAILING] = "There is a whole world after the last wave.",
    [TechIds.RAMMING] = "A pointed ship, and the courage to go straight.",
    [TechIds.NAVIGATION] = "Reading the stars above, and picking up the ones below.",
    [TechIds.AQUATISM] = "How to float, how to fight afloat, and how to thank whoever keeps us afloat.",
    [TechIds.HUNTING] = "The woods are full, and soon the plates will be too.",
    [TechIds.ARCHERY] = "Somebody with a bow behind a tree is hard to get out of there.",
    [TechIds.FORESTRY] = "Trees become huts, or small change when they are in the way.",
    [TechIds.SPIRITUALISM] = "A forest is more than wood. It can be planted, and it can be listened to.",
    [TechIds.MATHEMATICS] = "Angles and weights: good for sawmills, and for throwing stones very far.",
    [TechIds.RIDING] = "Somebody looks at a horse and has the right idea.",
    [TechIds.ROADS] = "Everybody was walking there anyway.",
    [TechIds.FREE_SPIRIT] = "Whoever wants to leave can leave. Whoever stays builds a temple.",
    [TechIds.TRADE] = "Buy low, sell high, and put a market in the middle.",
    [TechIds.CHIVALRY] = "Shining armor, good manners, and permission to tear things down.",
    [TechIds.ORGANIZATION] = "Somebody makes a list, and suddenly there is fruit for everybody.",
    [TechIds.FARMING] = "Stay in one place long enough, and things grow.",
    [TechIds.STRATEGY] = "The art of standing still in the right place.",
    [TechIds.CONSTRUCTION] = "Wheels that turn with the wind, and fields where there were trees.",
    [TechIds.DIPLOMACY] = "Smiles, treaties and embassies. And somebody in a cloak, in case smiles are not enough.",
    [TechIds.FOREST_MAGIC] = "You talk to the animals of the woods. They stand up and follow you.",
    ["frostwork"] = "The sea is only land that nobody has frozen yet.",
    ["sledding"] = "Why walk on ice, when one can fall forward on purpose?",
    ["ice_fishing"] = "A hole, a stool, and a lot of time to think.",
    ["polar_warfare"] = "Take a castle. Now put it on runners.",
    ["polarism"] = "The cold has a wisdom of its own, and it's slippery.",
    ["marine_life"] = "You have asked around, and somebody with a lot of teeth has said yes.",
    ["waterways"] = "Others pave the way. You flood it.",
    ["spearing"] = "Three points are better than one.",
    ["aquaculture"] = "Why run after dinner, when one can plant it?",
    ["hydrology"] = "Look long enough at a pond, and it turns green.",
    ["pescetism"] = "Why build a ship, when one can raise it?",
    ["inflation"] = "Prices have nothing to do with it. Stand back.",
    ["oceanology"] = "That island wasn't there yesterday.",
    ["rituals"] = "A drum, a fire, and a neighbor who has begun to nod.",
    ["mysticism"] = "Nobody can explain it, and that makes everything else easier to explain.",
    ["network"] = "One mushroom talks to another. By the evening everybody knows.",
    ["recycling"] = "Nothing is thrown away. Everything is eaten.",
    ["shock_tactics"] = "Some knights wear armor. Yours grow it.",
    ["synergy"] = "One hums, all of them understand. The others call it diplomacy.",
  };

  /// <summary>Free Spirit, for <c>free_spirit</c>.</summary>
  public static string NameOf(string id) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(string.Join(' ', id.Split(['_', '-', ' '], StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant());
  public static string StoryOf(string id) => _stories.GetValueOrDefault(id, "");

  public static TechGifts GiftsOf(string techId, TribeType tribe, TechTreeDefinition tree, BuildingCatalog buildings, TroopManager troops) {
    bool Gives(string? requiredTech) => requiredTech != null && tree.Resolve(requiredTech) == techId;
    var units = new List<(TroopType, Troop, uint)>();
    foreach (var type in Enum.GetValues<TroopType>()) {
      if (!troops.IsRegistered(type) || !troops.BelongsTo(tribe, type) || !Gives(troops[type].RequiredTech)) continue;
      // Some ships are never trained: another one becomes them, for a price.
      var troop = troops[type];
      if (troop.Cost > 0) units.Add((type, troop, troop.Cost));
      else if (troop.UpgradeCost > 0 && buildings[BuildingType.Port]?.IsFor(tribe) == true) units.Add((type, troop, troop.UpgradeCost));
    }
    var works = new List<(BuildingType, Building)>();
    foreach (var type in Enum.GetValues<BuildingType>()) {
      if (buildings[type] is { } building && building.IsFor(tribe) && Gives(building.TechFor(tribe))) works.Add((type, building));
    }
    var words = new List<string>();
    foreach (var (tech, gift, only, notFor) in _techGifts) {
      if (Gives(tech) && (only == null || only == tribe) && Array.IndexOf(notFor, tribe) < 0) words.Add(gift);
    }
    return new TechGifts(units, works, words);
  }

  /// <summary>Everything a technology gives to a tribe, in a line.</summary>
  public static string GiftsInWords(string techId, TribeType tribe, TechTreeDefinition tree, BuildingCatalog buildings, TroopManager troops) {
    var gifts = GiftsOf(techId, tribe, tree, buildings, troops);
    var all = new List<string>();
    foreach (var (type, _, cost) in gifts.Units) all.Add($"{UnitWords.NameOf(type)} ({cost}✪)");
    foreach (var (type, building) in gifts.Works) all.Add($"{BuildingWords.NameOf(type)} ({building.Cost}✪)");
    all.AddRange(gifts.Words);
    return all.Count > 0 ? string.Join(" · ", all) : "Opens the way to what comes next";
  }
}
