namespace OpenPolytopia;

using System.Collections.Generic;
using Common;
using Common.Gameplay;

/// <summary>What there is to say about a building.</summary>
/// <param name="Name">What it's called, or what one does there.</param>
/// <param name="Hint">What it's for, when its card doesn't say it already.</param>
/// <param name="Story">What the rulebook says about it.</param>
internal sealed record BuildingSheet(string Name, string Hint, string Story);

/// <summary>Everything that can be built, in words: whoever adds a building adds a line here.</summary>
internal static class BuildingWords {
  private static readonly Dictionary<BuildingType, BuildingSheet> _sheets = new() {
    [BuildingType.Fruit] = new("Harvest Fruit", "",
      "They came for the fruit. The bush is bare now, yet nobody moved away."),
    [BuildingType.Hunting] = new("Hunt Animal", "",
      "One less beast in the trees, one more chair at the table."),
    [BuildingType.Fishing] = new("Fish", "",
      "Every big town smelled of fish once."),
    [BuildingType.Farm] = new("Farm", "",
      "Wheat stays put, unlike deer. Citizens prefer that."),
    [BuildingType.Mine] = new("Mine", "",
      "Nobody eats iron, yet a good seam draws more people than a whole orchard."),
    [BuildingType.LumberHut] = new("Lumber Hut", "",
      "Four walls, an axe, and a kettle. Put it under any tree and call it an industry."),
    [BuildingType.Port] = new("Port", "Units board ships. Ships trade up to 5 tiles away",
      "Units step in with dry boots and sail out seasick. Crates travel with far less fuss."),
    [BuildingType.Windmill] = new("Windmill", "+1 person per farm next to it",
      "Surround it with farms. A lonely miller just watches the sails spin and talks to pigeons."),
    [BuildingType.Sawmill] = new("Sawmill", "+1 person per lumber hut next to it",
      "Deep in the woods, surrounded by lumber huts, this blade earns its keep. Out on a bare field, it cuts air."),
    [BuildingType.Forge] = new("Forge", "+2 people per mine next to it",
      "Mines feed it stones; out come hammers. Neighbors wear earplugs."),
    [BuildingType.Temple] = new("Temple", "Worth more every 2 turns",
      "Brand new, it looks a bit plain. Wait a few centuries and visitors speak in whispers."),
    [BuildingType.ForestTemple] = new("Forest Temple", "Worth more every 2 turns",
      "Peace under the leaves, and at a price even the treasurer respects."),
    [BuildingType.MountainTemple] = new("Mountain Temple", "Worth more every 2 turns",
      "Three mules quit halfway up. The mason finished the stairs out of sheer spite."),
    [BuildingType.WaterTemple] = new("Water Temple", "Worth more every 2 turns",
      "Dry floor, wet basement, high praise. The builders left no drawings behind."),
    [BuildingType.Road] = new("Road", "Move twice as fast. Connects cities",
      "Flat stone between towns. Boots last longer, and news travels fast."),
    [BuildingType.Market] = new("Market", "+1 coin per level of mills and forges next to it",
      "Flour, planks, and nails go in; coins come out. Half the town comes just to argue."),
    [BuildingType.Sanctuary] = new("Sanctuary", "+1 coin per wild animal next to it",
      "No traps, no spears. The animals wander in and somehow pay rent."),
    [BuildingType.IceBank] = new("Ice Bank", "Pays coins for everything frozen",
      "Clerks wear mittens to count the coins. Whenever winter spreads anywhere on earth, they smile a little."),
    [BuildingType.Outpost] = new("Outpost", "Sleds trade up to 5 tiles away",
      "A harbor for sleds instead of ships. Links icy towns without a single oar."),
    [BuildingType.Fungi] = new("Fungi", "Grows by itself. Poisons enemy units",
      "You only plant it once. After that, it handles the farming while you try not to look too closely."),
    [BuildingType.Algae] = new("Algae", "Units can walk on it. Carries a fruit",
      "Part soup, part footpath. Bugs run over it without a thought; outsiders slow to a grumpy wade."),
    [BuildingType.Bridge] = new("Bridge", "",
      "Joins bank to bank so carts cross dry. The ferryman retired."),
    [BuildingType.AltarOfPeace] = new("Altar of Peace", "400 points",
      "Not a single punch thrown. Even the doves look smug."),
    [BuildingType.EmperorsTomb] = new("Emperor's Tomb", "400 points",
      "You can't take your coins with you, yet someone tried."),
    [BuildingType.EyeOfGod] = new("Eye of God", "400 points",
      "Honors scouts who walked to the edge just to be sure."),
    [BuildingType.GateOfPower] = new("Gate of Power", "400 points",
      "Tall arch for a victor. Neighbors now knock first."),
    [BuildingType.GrandBazaar] = new("Grand Bazaar", "400 points",
      "All roads lead here, and so do most of the carts."),
    [BuildingType.ParkOfFortune] = new("Park of Fortune", "400 points",
      "When a town grows this big, it deserves a nice lawn."),
    [BuildingType.TowerOfWisdom] = new("Tower of Wisdom", "400 points",
      "Full of people who know everything and argue anyway."),
    [BuildingType.Mycelium] = new("Mycelium", "Connects cities within 3 tiles. Heals units next to it",
      "Beneath the mud runs a pale web joining your cities. Wounded units rest here and leave oddly fresh."),
    [BuildingType.Clathrus] = new("Clathrus", "+1 coin per level of fungi next to it",
      "Smells like wet shoes left out for a week. Pulls coins from nearby fungi anyway."),
    [BuildingType.AquaFarm] = new("Aqua Farm", "Feeds windmills",
      "Kelp rows under the waves. The farmer threw away the watering can years ago."),
    [BuildingType.Atoll] = new("Atoll", "Connects cities within 3 tiles",
      "Swim through the open reef, trade a dry towel for gossip, then paddle on to the next harbor."),
    [BuildingType.IceTemple] = new("Ice Temple", "Worth more every 2 turns",
      "Icicles that have grown into an organ. The wind plays it, and whoever listens gets cold feet."),
    [BuildingType.CultOfCiru] = new("Cult of Ciru", "400 points",
      "Built by former enemies, now close friends."),
    [BuildingType.Lighthouse] = new("Lighthouse", "",
      ""),
  };

  /// <summary>What it takes to earn a monument.</summary>
  private static readonly Dictionary<Wonder, string> _tasks = new() {
    [Wonder.AltarOfPeace] = "Don't attack anyone for 5 turns",
    [Wonder.EmperorsTomb] = "Hold 100 coins",
    [Wonder.EyeOfGod] = "Find the 4 lighthouses in the corners of the map",
    [Wonder.GateOfPower] = "Defeat 10 enemy units",
    [Wonder.GrandBazaar] = "Connect 5 cities to your capital",
    [Wonder.ParkOfFortune] = "Grow a city to level 5",
    [Wonder.TowerOfWisdom] = "Learn every technology",
    [Wonder.CultOfCiru] = "Convert 3 enemy units",
  };

  public static string NameOf(BuildingType type) => _sheets.TryGetValue(type, out var sheet) ? sheet.Name : Phrases.Spaced(type.ToString());
  public static string HintOf(BuildingType type) => _sheets.TryGetValue(type, out var sheet) ? sheet.Hint : "";
  public static string StoryOf(BuildingType type) => _sheets.TryGetValue(type, out var sheet) ? sheet.Story : "";

  public static string NameOf(Wonder wonder) => NameOf(Monuments.BuildingOf(wonder));
  public static string TaskOf(Wonder wonder) => _tasks.GetValueOrDefault(wonder, "");
}
