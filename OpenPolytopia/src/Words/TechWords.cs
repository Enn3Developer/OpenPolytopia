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
    (TechIds.CLIMBING, "Walk on mountains, with a defense bonus up there", null, []),
    (TechIds.PHILOSOPHY, "All technologies cost 1/3 less", null, []),
    (TechIds.FISHING, "Units board ships at ports", null, [TribeType.Polaris, TribeType.Cymanti, TribeType.Aquarion]),
    (TechIds.SAILING, "Sail ocean tiles", null, [TribeType.Polaris]),
    (TechIds.NAVIGATION, "Collect starfish (8✪)", null, []),
    (TechIds.AQUATISM, "Defense bonus on water", null, [TribeType.Polaris]),
    (TechIds.AQUATISM, "On ice, all units move +1 tile and get a defense bonus", TribeType.Polaris, []),
    (TechIds.HUNTING, "Turn wild animals into Polytaurs", TribeType.Elyrion, []),
    (TechIds.ARCHERY, "Defense bonus in forests", null, []),
    (TechIds.FORESTRY, "Clear forests (+1✪)", null, [TribeType.Elyrion]),
    (TechIds.SPIRITUALISM, "Plant forests", null, []),
    (TechIds.ROADS, "Flood the tile under a unit", TribeType.Aquarion, []),
    (TechIds.ROADS, "Units swimming onto flooded land get a bubble (+1 movement)", TribeType.Aquarion, []),
    (TechIds.CONSTRUCTION, "Burn forests into crops", null, [TribeType.Elyrion, TribeType.Aquarion, TribeType.Cymanti]),
    (TechIds.CONSTRUCTION, "Fertilize flooded fields for crops without burning forests", TribeType.Aquarion, []),
    (TechIds.CONSTRUCTION, "Decompose buildings to get their full cost back", TribeType.Cymanti, []),
    (TechIds.CONSTRUCTION, "Fungi grow 1 level higher", TribeType.Cymanti, []),
    (TechIds.FREE_SPIRIT, "Disband units", null, []),
    (TechIds.CHIVALRY, "Destroy buildings", null, [TribeType.Cymanti]),
    (TechIds.DIPLOMACY, "Build embassies and make peace", null, []),
    (TechIds.DIPLOMACY, "See the capital of every player you've met", null, []),
  ];

  /// <summary>What the rulebook says about them, in a sentence.</summary>
  private static readonly Dictionary<string, string> _stories = new() {
    [TechIds.CLIMBING] = "Yesterday it was a wall. Today it's the best seat.",
    [TechIds.MINING] = "Hit a mountain hard enough and it politely empties its pockets.",
    [TechIds.MEDITATION] = "She went up to think of nothing and came down with plans for a temple.",
    [TechIds.SMITHERY] = "New forges keep the street awake, yet the army loves its iron swords.",
    [TechIds.PHILOSOPHY] = "Two elders argued about what a thought is, and every lesson got easier.",
    [TechIds.FISHING] = "Fish never trusted logs that floated with nets.",
    [TechIds.SAILING] = "Past the open sea live people with other hats.",
    [TechIds.RAMMING] = "Boats shaped like spears rarely stop to say hello.",
    [TechIds.NAVIGATION] = "Steer by the stars in the sky; collect the stars in the sea.",
    [TechIds.AQUATISM] = "Fight on the waves, stay afloat, and thank the sea before it changes its mind.",
    [TechIds.HUNTING] = "The woods are full of dinner, mostly with four fast legs.",
    [TechIds.ARCHERY] = "An archer behind a pine tree is mostly leaves and bad news.",
    [TechIds.FORESTRY] = "Every tree has two futures here: a lumber hut or pocket change.",
    [TechIds.SPIRITUALISM] = "At last, someone looked at a tree and reached for seeds instead of an axe.",
    [TechIds.MATHEMATICS] = "Triangles look dull on paper, until sawmills spin and heavy rocks start flying.",
    [TechIds.RIDING] = "Nobody asked the horse, which explains the first week.",
    [TechIds.ROADS] = "Cows made the path; we just added stones.",
    [TechIds.FREE_SPIRIT] = "Half the guard quit to chase clouds, and the other half built a temple.",
    [TechIds.TRADE] = "At the market, both sides leave sure they won the bargain.",
    [TechIds.CHIVALRY] = "Honor means gleaming steel, fine manners, and permission to wreck a farm.",
    [TechIds.ORGANIZATION] = "One clerk made a berry chart, and nobody went hungry all summer.",
    [TechIds.FARMING] = "Crops refuse to follow you, so we stopped walking.",
    [TechIds.STRATEGY] = "Let them charge; you already found the good hill.",
    [TechIds.CONSTRUCTION] = "Woods become fields, and even the wind gets a job.",
    [TechIds.DIPLOMACY] = "Sign a warm peace treaty at noon, while a cloaked guest counts the spoons in the kitchen.",
    [TechIds.FOREST_MAGIC] = "Whisper politely to a deer and it stands on two legs and asks for orders.",
    ["frostwork"] = "Why build boats when the ocean is only lazy ice?",
    ["sledding"] = "A sled is just losing your balance in the right direction.",
    ["ice_fishing"] = "You sit by an ice hole until the fish gets bored.",
    ["polar_warfare"] = "Our fort has runners, so it visits you.",
    ["polarism"] = "Frost teaches balance, mostly the hard way.",
    ["marine_life"] = "Most sailors avoid sharks; we offered them a snack and a uniform.",
    ["waterways"] = "Others pave roads; we just flood them.",
    ["spearing"] = "Adding two extra tips fixed our aim.",
    ["aquaculture"] = "Seaweed never swims away when you reach for it.",
    ["hydrology"] = "Still water turns green if you ignore it politely.",
    ["pescetism"] = "Our fleet never leaks, though it gets hungry.",
    ["inflation"] = "Prices are fine; worry when it doubles in size.",
    ["oceanology"] = "The lookout swears that island is new.",
    ["rituals"] = "Hard to argue when the fire roars and the drums keep beat.",
    ["mysticism"] = "Once you accept what cannot be understood, the rest of the book reads fast.",
    ["network"] = "Tell one mushroom a secret and the whole forest knows before lunch.",
    ["recycling"] = "Leftovers do not exist if you chew long enough.",
    ["shock_tactics"] = "Knights wear iron; our bugs grow their own.",
    ["synergy"] = "One low shared hum settles more than an embassy full of speeches.",
  };

  /// <summary>Free Spirit, for <c>free_spirit</c>.</summary>
  public static string NameOf(string id) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(string.Join(' ', id.Split(['_', '-', ' '], StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant());
  public static string StoryOf(string id) => _stories.GetValueOrDefault(id, "");

  /// <summary>Everything that a technology gives to a tribe.</summary>
  /// <param name="techId">Which one.</param>
  /// <param name="tribe">To whom.</param>
  /// <param name="tree">The tree of that tribe: what the others learn somewhere may have another name there.</param>
  public static TechGifts GiftsOf(string techId, TribeType tribe, TechTreeDefinition tree) {
    var (troops, buildings) = (GameData.Current.Troops, GameData.Current.Buildings);
    bool Gives(string? requiredTech) => requiredTech != null && tree.Resolve(requiredTech) == techId;
    // Some ships are never trained: another one becomes them, for a price.
    var hasPorts = buildings[BuildingType.Port]?.IsFor(tribe) == true;
    var units = Enum.GetValues<TroopType>().Where(type => troops.BelongsTo(tribe, type) && Gives(troops[type].RequiredTech))
      .Select(type => (Type: type, Troop: troops[type], Cost: troops[type].Cost > 0 ? troops[type].Cost : hasPorts ? troops[type].UpgradeCost : 0)).Where(unit => unit.Cost > 0);
    var works = Enum.GetValues<BuildingType>().Where(type => buildings[type] is { } building && building.IsFor(tribe) && Gives(building.TechFor(tribe))).Select(type => (type, buildings[type]!));
    var words = _techGifts.Where(gift => Gives(gift.Tech) && (gift.Tribe == null || gift.Tribe == tribe) && Array.IndexOf(gift.NotFor, tribe) < 0).Select(gift => gift.Gift);
    return new TechGifts([.. units], [.. works], [.. words]);
  }

  /// <summary>The same in a line.</summary>
  public static string GiftsInWords(string techId, TribeType tribe, TechTreeDefinition tree) {
    var gifts = GiftsOf(techId, tribe, tree);
    List<string> all = [
      .. gifts.Units.Select(unit => $"{UnitWords.NameOf(unit.Type)} ({unit.Cost}✪)"), .. gifts.Works.Select(work => $"{BuildingWords.NameOf(work.Type)} ({work.Building.Cost}✪)"), .. gifts.Words,
    ];
    return all.Count > 0 ? string.Join(" · ", all) : "Unlocks the next technologies";
  }
}
