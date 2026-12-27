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
      "The first thing that a hungry city does. The fruit is gone afterwards, the people stay."),
    [BuildingType.Hunting] = new("Hunt Animal", "",
      "One animal less in the woods, one family more in town."),
    [BuildingType.Fishing] = new("Fish", "",
      "A full net feeds a whole street."),
    [BuildingType.Farm] = new("Farm", "",
      "Crops become bread, and bread becomes people."),
    [BuildingType.Mine] = new("Mine", "",
      "What shines under the mountain gives work to more people than any harvest."),
    [BuildingType.LumberHut] = new("Lumber Hut", "",
      "It fits in any forest: one lumberjack, one door, and a lot of noise in the morning."),
    [BuildingType.Port] = new("Port", "Units go aboard. Ships trade up to 5 tiles away",
      "The door to the sea. Units that walk in sail away, and goods sail to your other ports."),
    [BuildingType.Windmill] = new("Windmill", "+1 person for every farm next to it",
      "It grinds for all the farms around it. Put it where it touches as many as possible."),
    [BuildingType.Sawmill] = new("Sawmill", "+1 person for every lumber hut next to it",
      "It cuts for all the lumber huts around it. One in the middle of the woods is worth a small war."),
    [BuildingType.Forge] = new("Forge", "+2 people for every mine next to it",
      "It turns ore into tools. Mines like to have one next door."),
    [BuildingType.Temple] = new("Temple", "Worth more with every other turn",
      "Built for those who will look at it in many turns: the older it is, the more it's worth."),
    [BuildingType.ForestTemple] = new("Forest Temple", "Worth more with every other turn",
      "A quiet place among the trees, and the cheapest of the temples."),
    [BuildingType.MountainTemple] = new("Mountain Temple", "Worth more with every other turn",
      "Far from everything and close to the sky. Think of who had to carry the bricks."),
    [BuildingType.WaterTemple] = new("Water Temple", "Worth more with every other turn",
      "It stands on the waves and nobody knows how. It's worth its points all the same."),
    [BuildingType.Road] = new("Road", "Twice as fast, and it connects cities",
      "The shortest way between two cities is the one that you pave."),
    [BuildingType.Market] = new("Market", "+1 coin for every level of the workshops next to it",
      "The workshops around it bring what they make, and it turns that into coins."),
    [BuildingType.Sanctuary] = new("Sanctuary", "+1 coin for every wild animal next to it",
      "Animals come here by themselves, and are grateful in coins."),
    [BuildingType.IceBank] = new("Ice Bank", "Coins for everything that is frozen",
      "It lends money against anything frozen. The colder the whole world gets, the better business goes."),
    [BuildingType.Outpost] = new("Outpost", "Sleds trade up to 5 tiles away",
      "The port of those who walk on the sea: it joins cities over the ice."),
    [BuildingType.Fungi] = new("Fungi", "Grows on its own. Poisons enemies",
      "Plant it once and leave it alone. It grows by itself, and brings somebody new every time."),
    [BuildingType.Algae] = new("Algae", "Can be walked on, and carries a fruit",
      "A green carpet over the water, with breakfast on top. The swarm runs across, all the others get tangled."),
    [BuildingType.Bridge] = new("Bridge", "",
      "Two shores and a tile of water in between: better than swimming."),
    [BuildingType.AltarOfPeace] = new("Altar of Peace", "400 points",
      "For those who kept their swords in the drawer."),
    [BuildingType.EmperorsTomb] = new("Emperor's Tomb", "400 points",
      "For those who had a fortune, and didn't spend it."),
    [BuildingType.EyeOfGod] = new("Eye of God", "400 points",
      "For those who have seen all the corners of the world."),
    [BuildingType.GateOfPower] = new("Gate of Power", "400 points",
      "For those whose enemies have learned to stay home."),
    [BuildingType.GrandBazaar] = new("Grand Bazaar", "400 points",
      "For those whose roads all lead to the capital."),
    [BuildingType.ParkOfFortune] = new("Park of Fortune", "400 points",
      "For those with a city that one can get lost in."),
    [BuildingType.TowerOfWisdom] = new("Tower of Wisdom", "400 points",
      "For those who know everything there is to know."),
    [BuildingType.Mycelium] = new("Mycelium", "Connects cities within 3 tiles, heals who is next to it",
      "Roots that run below the ground from one city to the next, and a soft place to lie down when it hurts."),
    [BuildingType.Clathrus] = new("Clathrus", "+1 coin for every level of the fungi next to it",
      "It feeds on the fungi around it, gives coins back, and smells of trouble."),
    [BuildingType.AquaFarm] = new("Aqua Farm", "Feeds windmills",
      "Kelp in straight rows, and a farmer who has never had to water anything."),
    [BuildingType.Atoll] = new("Atoll", "Connects cities within 3 tiles",
      "A ring of coral with a door in it. Whoever swims from one city to the next stops here for the news."),
    [BuildingType.IceTemple] = new("Ice Temple", "Worth more with every other turn",
      "Icicles that have grown into an organ. The wind plays it, and whoever listens gets cold feet."),
    [BuildingType.CultOfCiru] = new("Cult of Ciru", "400 points",
      "For those who can be very convincing."),
    [BuildingType.Lighthouse] = new("Lighthouse", "",
      ""),
  };

  /// <summary>What it takes to earn a monument.</summary>
  private static readonly Dictionary<Wonder, string> _tasks = new() {
    [Wonder.AltarOfPeace] = "Don't attack anybody for 5 turns",
    [Wonder.EmperorsTomb] = "Put 100 coins aside",
    [Wonder.EyeOfGod] = "Find the 4 lighthouses in the corners of the map",
    [Wonder.GateOfPower] = "Take down 10 enemy units",
    [Wonder.GrandBazaar] = "Connect 5 cities to your capital",
    [Wonder.ParkOfFortune] = "Grow a city to level 5",
    [Wonder.TowerOfWisdom] = "Research every technology",
    [Wonder.CultOfCiru] = "Convert 3 enemy units",
  };

  public static string NameOf(BuildingType type) => _sheets.TryGetValue(type, out var sheet) ? sheet.Name : Phrases.Spaced(type.ToString());
  public static string HintOf(BuildingType type) => _sheets.TryGetValue(type, out var sheet) ? sheet.Hint : "";
  public static string StoryOf(BuildingType type) => _sheets.TryGetValue(type, out var sheet) ? sheet.Story : "";

  public static string NameOf(Wonder wonder) => NameOf(Monuments.BuildingOf(wonder));
  public static string TaskOf(Wonder wonder) => _tasks.GetValueOrDefault(wonder, "");
}
