namespace OpenPolytopia.Server;

/// <summary>
/// The names of the tables. Each one comes out of a hat when the table is set, and stays with its match for as long as
/// somebody remembers it.
/// </summary>
public static class TableNames {
  /// <summary>What fits on the sign.</summary>
  public const int MAX_LENGTH = 32;

  // cspell:words Rulebook Overcaffeinated Meeples Kickoo Hoodrick Hoodrick's Luxidoors Vengir Cymanti Yadakk Zebasi Quetzali's Elyrion Aquarion Oumaji Bardur's
  /// <summary>The ones that somebody had to think of.</summary>
  private static readonly string[] _titles = [
    // Wood
    "We the Meeple", "Village Meeple", "Power to the Meeple", "Meeple Are Strange", "All the Lonely Meeple", "Meeple's Republic",
    "Other Meeple's Problems", "Let My Meeple Go", "Shiny Happy Meeple", "The Secret Life of Meeples", "No Country for Old Meeples",
    "The Good, the Bad and the Meeple", "We Come in Pieces", "Rest in Pieces", "Missing One Piece", "Splinters and Glory",
    "Knock on Wood", "Dead Wood Society", "Chairman of the Board", "Board to Death", "Back to the Drawing Board",
    "Contains Small Parts", "Batteries Not Included", "Some Assembly Required", "The Cat Is on the Board",
    "Somebody Bumped the Table", "The Table Flips at Dawn", "Who Spilled the Ocean", "Snacks Before Strategy",
    "Nobody Read the Rulebook", "The Rulebook Is on Fire", "House Rules Apply", "Lord of the Dice", "The Dice Must Flow",
    "The Dice Are Innocent", "Roll for Regret", "Whose Turn Is It Anyway", "Just One More Turn", "Around the Board in Eighty Turns",
    "Once Upon a Tile", "Tile Be Back", "The Fellowship of the Tile", "Knights of the Square Table",
    // Tribes
    "Bardur's Gate", "Polaris Express", "Oumaji Goodness", "Kickoo and the Gang", "Hoodrick's Eleven",
    "Vengir Danger", "The Cymanti Code", "Yadakk Attack", "Ai-Mo Money, Ai-Mo Problems", "Zebasi Come, Zebasi Go",
    "Imperius Business", "Quetzali's Angels", "Elyrion in Wonderland", "It's Not a Bug, It's Cymanti",
    "Twenty Leagues under Aquarion", "Xin-Xi, Not Sorry", "Knocking on Luxidoor", "The Luxidoors of Perception",
    // Units
    "Raft Punk", "Archer Enemies", "Trial and Arrow", "Defender Bender", "Cloak and Stagger", "Crouching Rider, Hidden Cloak",
    "Trust Me, I'm a Cloak", "The Rider Who Cried Fog", "Who Let the Riders Out", "Twelve Angry Riders", "Rider on the Storm",
    "Centipede Shoe Sale", "The Centipede Always Rings Twice", "How to Train Your Centipede", "One Small Step for a Giant",
    "Honey, I Shrunk the Giant", "My Giant, Your Problem", "Let Sleeping Giants Lie", "Do Not Feed the Giant",
    "Dude, Where's My Giant", "Planes, Trains and Catapults", "Catapult First, Ask Later", "Rebel Without a Catapult",
    "Interview with a Mind Bender", "Mind Bender's Day Off", "The Old Man and the Crab", "Release the Crab",
    "Here Be Dragons, Probably", "Dragon My Feet", "Gone with the Raft", "Grand Theft Raft", "Bring Your Own Boat",
    "Whale, Whale, Whale", "Swords and Sandwiches", "Hold My Shield", "Axe Me Later",
    // Land and buildings
    "Siege the Day", "A Raid of Sunshine", "Raid Between the Lines", "Raiders of the Lost Ruins", "All Roads Lead to Ruins",
    "Ruined Again", "A Series of Unfortunate Raids", "Eat, Sleep, Raid, Repeat", "Capital Gains", "Not the Capital Again",
    "How to Lose a City in Ten Turns", "Monumental Mistakes", "Forge Ahead", "Windmills of Your Mind", "The Sawmill Is Haunted",
    "The Ice Bank Robbery", "One Flew over the Lighthouse", "The Fog Awakens", "Fog, Sweet Fog", "The Fog Ate My Homework",
    "Objects in Fog Are Closer", "Bridge over Troubled Fog", "Ice Ice Maybe", "Shore Thing", "Barking Up the Tech Tree",
    "Tech Tree Huggers", "Research and Destroy", "The Fruit Is a Lie", "Much Ado About Fruit", "Fruit Salad Diplomacy",
    "A Fistful of Coins", "For a Few Coins More", "Coins Don't Grow on Trees", "Spore Losers", "Not Mushroom Left",
    "There's a Fungus Among Us", "The Floor Is Algae",
    // Friends and enemies
    "Trick or Treaty", "War and Peace Treaties", "It Was Only a Peace Treaty", "Peace Was Never an Option",
    "An Embassy Is Not a Hug", "Sir, This Is an Embassy", "The Embassy of Errors", "Love Thy Neighbor's Land",
    "Good Fences, Bad Neighbors", "Friendship Ends Here", "This Means War, Probably", "The Importance of Being First",
    "The Art of Not Losing", "Keep Calm and Blame the Dice", "Undo Is for Cowards", "Definitely Not a Trap",
    "Works on My Board", "Bug Report", "The Bot Started It", "Bots Have Feelings Too", "Lag Is Not a Strategy", "Loading Excuses",
  ];

  /// <summary>The Vegetarian Dragon.</summary>
  private static readonly string[] _moods = [
    "Barefoot", "Crimson", "Cross-Eyed", "Dancing", "Diplomatic", "Fearless", "Forbidden", "Golden", "Grumpy", "Homesick", "Howling",
    "Invisible", "Left-Handed", "Legendary", "Melodramatic", "Misunderstood", "Moonlit", "Nearsighted", "Offended",
    "Overcaffeinated", "Overconfident", "Philosophical", "Reluctant", "Retired", "Runaway", "Seasick", "Sleepwalking", "Sneezing",
    "Snoring", "Suspicious", "Thirsty", "Thundering", "Ticklish", "Time-Traveling", "Tipsy", "Undefeated", "Underpaid", "Unemployed",
    "Unimpressed", "Vegetarian", "Well-Dressed", "Wooden",
  ];
  private static readonly string[] _regulars = [
    "Ambassador", "Archer", "Bear", "Blacksmith", "Catapult", "Centipede", "Crab", "Dragon", "Duck", "Elephant", "Emperor", "Explorer",
    "Farmer", "Fox", "Giant", "Goose", "Hexapod", "Knight", "Lumberjack", "Meeple", "Mind Bender", "Mushroom", "Owl", "Pirate",
    "Rabbit", "Rider", "Shaman", "Swordsman", "Turtle", "Walrus", "Whale",
  ];

  /// <summary>The League of Sore Winners.</summary>
  private static readonly string[] _places = [
    "Academy", "Bridge", "Brotherhood", "Council", "Embassy", "Festival", "Fortress", "Harbor", "House", "Island", "Kingdom", "League",
    "Library", "Lighthouse", "Museum", "Order", "Swamp", "Tavern", "Temple", "Valley",
  ];
  private static readonly string[] _reasons = [
    "Angry Geese", "Bad Decisions", "Borrowed Giants", "Broken Treaties", "Burnt Bridges", "Cold Coffee", "Eternal Fog",
    "Excellent Hats", "Last Resorts", "Loaded Dice", "Lost Meeples", "Lucky Guesses", "Missing Pieces", "Overdue Taxes",
    "Questionable Loot", "Second Thoughts", "Secret Handshakes", "Sore Winners", "Stolen Fruit", "Terrible Ideas",
    "Thunder and Cheese", "Unfinished Business", "Unread Rules", "Wet Socks", "Wobbly Chairs",
  ];

  /// <summary>Three Knights and One Umbrella.</summary>
  private static readonly string[] _numbers = ["Two", "Three", "Four", "Five", "Six", "Seven"];
  private static readonly string[] _crowds = [
    "Archers", "Bears", "Catapults", "Dragons", "Emperors", "Explorers", "Giants", "Knights", "Meeples", "Pirates", "Riders", "Shamans",
    "Swordsmen",
  ];
  private static readonly string[] _luggage = [
    "a Bad Idea", "a Canoe", "a Goose", "a Kazoo", "a Leaky Raft", "a Piano", "a Sofa", "a Very Small Axe", "Half a Map", "No Plan",
    "No Regrets", "No Shoes", "No Witnesses", "One Arrow", "One Chair", "One Sandwich", "One Umbrella", "the Last Cookie",
  ];

  /// <summary>A name that nobody else has right now.</summary>
  public static string Draw(Func<string, bool> isTaken) {
    for (var tries = 0; ; tries++) {
      var name = Draw(Random.Shared);
      // There are thousands of them. Should they all be taken one day, two tables with the same name are not the end of the world.
      if (tries > 1000 || !isTaken(name)) return name;
    }
  }

  /// <summary>Whatever comes out of the hat: the same seed always finds the same name.</summary>
  public static string Draw(Random random) {
    string Any(string[] hat) => hat[random.Next(hat.Length)];
    while (true) {
      var name = random.Next(20) switch {
        < 10 => Any(_titles),
        < 15 => $"The {Any(_moods)} {Any(_regulars)}",
        < 18 => $"The {Any(_places)} of {Any(_reasons)}",
        _ => $"{Any(_numbers)} {Any(_crowds)} and {Any(_luggage)}",
      };
      if (name.Length <= MAX_LENGTH) return name;
    }
  }
}
