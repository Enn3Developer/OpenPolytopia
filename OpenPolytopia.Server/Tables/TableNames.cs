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
    "A Fistful of Coins", "A Knight to Remember", "A Raid of Sunshine", "A Series of Unfortunate Raids", "A Tale of Two Villages",
    "Ai-Mo Inner Peace, Outer War", "Ai-Mo Money, Ai-Mo Problems", "All Roads Lead to Ruins", "All the Lonely Meeple",
    "All's Fair in Dice and War", "Allies Until Turn Five", "An Embassy Is Not a Hug", "Any Port in a Siege",
    "Aquarion Forgot Their Towels", "Archer Enemies", "Around the Board in Eighty Turns", "Axe Me Later", "Bardur Sweater Weather",
    "Bardur's Gate", "Barking Up the Tech Tree", "Battle Sled Parking Only", "Beauty and the Battle Sled", "Behind Closed Luxidoors",
    "Board to Death", "Bridge over Troubled Fog", "Bring a Sword to a Dice Fight", "Build It and They Will Raid", "Capital Gains",
    "Careful, the Glue Is Wet", "Catapult First, Ask Later", "Centipede Shoe Sale", "Centipede Traffic Jam", "Chairman of the Board",
    "Check the Carpet for Archers", "Cloak and Stagger", "Closed for Rebuilding", "Contains Small Parts", "Crab Walk to Victory",
    "Crouching Rider, Hidden Cloak", "Crumbs on the Border", "Dead Wood Society", "Definitely Not a Trap", "Do Not Feed the Giant",
    "Dragon My Feet", "Dude, Where's My Giant", "Elyrion Animal Shelter", "Elyrion in Wonderland", "Express Delivery by Catapult",
    "For a Few Coins More", "Four Weddings and a Siege", "Fresh Paint, Do Not Touch", "Friendship Ends Here", "Fruit Salad Diplomacy",
    "Goldilocks and the Three Giants", "Gone with the Windmill", "Good Fences, Bad Neighbors", "Grand Theft Raft",
    "Here Be Dragons, Probably", "Honey, I Shrunk the Giant", "Hoodrick's Eleven", "How to Lose a City in Ten Turns",
    "How to Train Your Centipede", "I Meant to Do That", "I Swear That's Legal", "Ice Ice Maybe", "Imperius Strikes Back",
    "Interview with a Mind Bender", "It Was Only a Peace Treaty", "It's Not a Bug, It's Cymanti", "Jack and the Tech Tree",
    "Journey to the Center Tile", "Kickoo All-Inclusive Raid", "Kickoo and the Gang", "Knight Shift at the Castle",
    "Knights of the Square Table", "Knock Before Raiding", "Let My Meeple Go", "Little Red Riding Hoodrick", "Lord of the Dice",
    "Love in the Time of Fog", "Market Forces, Literally", "Meeple's Republic", "Mind Bender Made Me Do It", "Missing One Piece",
    "Monumental Mistakes", "Much Ado About Fruit", "My Army Is Just Sightseeing", "My Kingdom for a Road", "Never Tickle a Wooden Dragon",
    "No Country for Old Meeples", "No Elbows on the Kingdom", "Nobody Read the Rulebook", "Not Mushroom Left",
    "Objects in Fog Are Closer", "Once Upon a Tile", "One Flew over the Lighthouse", "One Small Step for a Giant",
    "Other Meeple's Problems", "Oumaji Rush Hour", "Out of Arrows, Send Help", "Painted by an Amateur", "Pass the Salt and the Dice",
    "Paws Off the Capital", "Peace Treaty, Terms Apply", "Planes, Trains and Catapults", "Please Do Not Eat the Pieces",
    "Polar Bear Necessities", "Polaris Express", "Polite Invasion in Progress", "Power to the Meeple", "Quetzali's Angels", "Raft Punk",
    "Raiders of the Lost Ruins", "Rebel Without a Catapult", "Release the Crab", "Research and Destroy", "Rest in Pieces",
    "Rider on the Storm", "Roll for Regret", "Rome Wasn't Built in One Turn", "Rule Four Is Missing", "Sawmill and Order",
    "Shake Well Before Rolling", "Sharks in the Living Room", "Shiny Happy Meeple", "Shore Thing", "Siege the Day", "Slightly Used Ruins",
    "Slippery When Polaris", "Snacks Before Strategy", "Somebody Bumped the Table", "Sorry About Your Village", "Splinters and Glory",
    "Spore Losers", "Spy With My Little Eye", "Strike While the Forge Is Hot", "Swords and Sandwiches", "Tea Ring on the Map",
    "Temple of Mild Doom", "The Art of Not Losing", "The Bot Started It", "The Cat Is on the Board", "The Centipede Always Rings Twice",
    "The Cymanti Code", "The Dice Are Innocent", "The Dice Must Flow", "The Early Bird Gets the Ruin", "The Embassy of Errors",
    "The Emperor's New Cloak", "The Fellowship of the Tile", "The Floor Is Algae", "The Fog Ate My Homework", "The Fog Awakens",
    "The Good, the Bad and the Meeple", "The Ice Bank Robbery", "The Importance of Being First", "The Luxidoors of Perception",
    "The Needle Skipped My Turn", "The Old Man and the Crab", "The Rider Who Cried Fog", "The Road Nobody Built",
    "The Sawmill Is Haunted", "The Secret Life of Meeples", "The Silence of the Clams", "The Table Flips at Dawn",
    "The Table Is Slightly Tilted", "Tile Be Back", "Tilting at Windmills", "Trespassers Will Be Sieged", "Trial and Arrow",
    "Trick or Treaty", "Twelve Angry Riders", "Twenty Leagues under Aquarion", "Undo Is for Cowards", "Vengir Needs More Spikes",
    "Victory by Pure Accident", "War and Peace Treaties", "We Come in Pieces", "We Need a Bigger Raft", "We the Meeple",
    "Welcome to My Former City", "Whale, Whale, Whale", "Who Spilled the Ocean", "Whose Turn Is It Anyway", "Works on My Board",
    "Xin-Xi High Altitude Drama", "Xin-Xi, Not Sorry", "Yadakk Toll Road Ahead", "Zebasi Farm to Table",
  ];

  /// <summary>The Vegetarian Dragon.</summary>
  private static readonly string[] _moods = [
    "Apologetic", "Clumsy", "Competitive", "Confused", "Cross-Eyed", "Diplomatic", "Distracted", "Forgetful", "Frostbitten", "Grumpy",
    "Homesick", "Impatient", "Invisible", "Left-Handed", "Melodramatic", "Misunderstood", "Nearsighted", "Offended", "Overcaffeinated",
    "Overconfident", "Painted", "Philosophical", "Polite", "Punctual", "Reluctant", "Retired", "Runaway", "Sarcastic", "Seasick", "Shy",
    "Sleepwalking", "Sneezing", "Snoring", "Stubborn", "Sunburned", "Suspicious", "Thirsty", "Thundering", "Ticklish", "Time-Traveling",
    "Tipsy", "Undefeated", "Underpaid", "Unemployed", "Unimpressed", "Uninvited", "Unlucky", "Vegetarian", "Well-Dressed", "Whispering",
    "Wobbly", "Wooden",
  ];
  private static readonly string[] _regulars = [
    "Ambassador", "Archer", "Beetle", "Blacksmith", "Captain", "Cat", "Catapult", "Centipede", "Crab", "Dragon", "Duck", "Elephant",
    "Emperor", "Explorer", "Farmer", "Fox", "Frog", "Giant", "Goat", "Goose", "Hedgehog", "Knight", "Lumberjack", "Meeple", "Merchant",
    "Mermaid", "Mind Bender", "Mushroom", "Otter", "Owl", "Penguin", "Pirate", "Polar Bear", "Rabbit", "Rider", "Seagull", "Shaman",
    "Shark", "Spy", "Swordsman", "Turtle", "Viking", "Walrus", "Whale",
  ];

  /// <summary>The League of Sore Winners.</summary>
  private static readonly string[] _places = [
    "Academy", "Archive", "Bridge", "Brotherhood", "Castle", "Club", "Council", "Embassy", "Festival", "Fortress", "Guild", "Harbor",
    "Island", "Kingdom", "League", "Library", "Lighthouse", "Market", "Museum", "Order", "Palace", "Society", "Swamp", "Tavern", "Temple",
    "Tower", "Valley", "Village", "Workshop",
  ];
  private static readonly string[] _reasons = [
    "Angry Geese", "Awkward Silence", "Bad Decisions", "Borrowed Giants", "Broken Treaties", "Burnt Bridges", "Cat Hair", "Cold Coffee",
    "Crooked Roads", "Eternal Fog", "Excellent Hats", "Fake Maps", "Last Resorts", "Leaky Rafts", "Loaded Dice", "Lost Meeples",
    "Lucky Guesses", "Mild Panic", "Missing Pieces", "Overdue Taxes", "Polite Betrayal", "Poor Excuses", "Rogue Catapults",
    "Second Thoughts", "Secret Handshakes", "Sore Winners", "Stale Crackers", "Stolen Fruit", "Suspicious Soup", "Terrible Ideas",
    "Thunder and Cheese", "Tiny Splinters", "Unfinished Business", "Unread Rules", "Wet Socks", "Wobbly Chairs", "Wrong Turns",
  ];

  /// <summary>Three Knights and One Umbrella.</summary>
  private static readonly string[] _numbers = ["Two", "Three", "Four", "Five", "Six", "Seven"];
  private static readonly string[] _crowds = [
    "Archers", "Catapults", "Centipedes", "Crabs", "Dragons", "Emperors", "Explorers", "Giants", "Knights", "Meeples", "Mermaids",
    "Mind Benders", "Pirates", "Polar Bears", "Riders", "Shamans", "Spies", "Swordsmen", "Vikings",
  ];
  private static readonly string[] _luggage = [
    "a Bad Idea", "a Borrowed Crown", "a Bucket of Fish", "a Canoe", "a Fancy Teapot", "a Goose", "a Gramophone", "a Kazoo",
    "a Leaky Raft", "a Loud Trumpet", "a Piano", "a Picnic Basket", "a Sleeping Cat", "a Sofa", "a Tiny Boat", "a Torn Rulebook",
    "a Very Small Axe", "a Wooden Spoon", "Half a Map", "No Plan", "No Regrets", "No Shoes", "No Witnesses", "One Arrow", "One Chair",
    "One Sandwich", "One Umbrella", "the Last Cookie",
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
