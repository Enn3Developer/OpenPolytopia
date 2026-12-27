namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;

/// <summary>
/// The first chapter: how to play, from the first turn to the last, a little at a time. Whoever changes one of the rules
/// finds here the words to change, and a test that says so.
/// </summary>
internal static class Lessons {
  public const string TURN = "rules/turn", MOVING = "rules/moving", FOG = "rules/fog", VILLAGES = "rules/villages", GROWING = "rules/growing", GIFTS = "rules/gifts", LEARNING = "rules/learning",
    TRAINING = "rules/training", FIGHTING = "rules/fighting", TRADE = "rules/trade", PEACE = "rules/peace", MONUMENTS = "rules/monuments", WINNING = "rules/winning", TABLES = "rules/tables",
    HOME = "rules/home", COMPANY = "rules/company", HOUSE = "rules/house", SET = "rules/set";

  public static IEnumerable<RuleEntry> All(Almanac book) {
    static RuleEntry Lesson(string id, string name, string story, string keywords, params Section[] sections) => new(id, Chapter.Rules, name, "How to play", story) {
      Keywords = keywords, Sections = sections, Captions = id == VILLAGES ? ["Walk in", "Wait one turn", "Take it"] : id == LEARNING ? ["Organization", "Farming", "Construction"] : [],
    };
    static Link To(BuildingType type, string note = "") => new(Almanac.IdOf(type), note);
    static Link Learn(string tech, string note = "") => new(Almanac.IdOfTech(tech), note);
    string Price(BuildingType type) => $"{book.Buildings[type]!.Cost}✪";
    static string Task(Wonder wonder) => BuildingWords.TaskOf(wonder) is var task ? char.ToLowerInvariant(task[0]) + task[1..] : "";
    var (blow, back) = new Duels().Blow(TroopType.Warrior, TroopType.Warrior);

    yield return Lesson(TURN, "Your turn", "Players take turns. On yours, do as much as you want, in any order, as long as you have coins and units.", "start begin coins stars money income end",
      new Section("Coins", new Words("Everything costs coins. From turn 2 on, each city gives you its level in coins when your turn starts, plus 1 extra from your capital. You keep any coins you don't spend.")),
      new Section("Units", new Words("Each unit can move once and attack once per turn. Only units with Dash can attack after moving. When no unit can act anymore, the big button turns green to end your turn.")),
      new Section("Keys", new Keys((Shortcut.NextUnit, "Next ready unit"), (Shortcut.EndTurn, "End the turn"))));

    yield return Lesson(MOVING, "Moving", "Click a unit to select it. Light rings show where it can go. Click a ring to move there.", "move walk select click unit camera zoom road mountain forest",
      new Section("What stops you",
        new Fact("Forests and mountains", "end your move for the turn when you step in"),
        new Fact("Enemies", "block your path, and stepping next to one stops your move"),
        new Fact("Face-down tiles", "won't let you move through while hidden"),
        new Fact("Friends", "let you pass right by")),
      new Section("What is below", new Words("Click the tile again to peek under the unit at the terrain or city beneath it.")),
      new Section("Keys", new Keys(("W A S D", "Look around"), (Shortcut.Capital, "Jump to your capital"), ("Esc", "Deselect unit"))));

    yield return Lesson(FOG, "Into the fog", "Most of the board starts face-down. Your units reveal the tiles right beside them, or two tiles out from a mountain.", "explore discover hidden clouds map vision",
      new Section("What hides in the fog",
        new Fact("Villages", "belong to nobody, ready to capture"),
        new Fact("Ruins", "start your turn on one to examine it"),
        new Fact("Lighthouses", "one per corner; finding one adds a person to your capital"),
        new Fact("Other tribes", $"meet one first for {Points.StarsForMeeting(0)}✪, or up to {Points.StarsForMeeting(int.MaxValue / 2)}✪ if that tribe is doing well")),
      new Section("Read about them", new Cards([new Link(Almanac.IdOf(Land.Village)), new Link(Almanac.IdOf(Land.Ruin)), new Link(Almanac.IdOf(Land.Lighthouse))], Small: true)),
      new Section("Keys", new Keys((Shortcut.Map, "The whole map"))));

    yield return Lesson(VILLAGES, "Villages and cities", "Step into a village, wait until next turn, and capture it. It becomes your city, and the land around it is yours.", "capture conquer take city capital lose eliminated siege",
      new Section("Enemy cities", new Words("Works the same way: beat the unit inside, step in, and hold a turn. While you stand there, they get no coins from it.")),
      new Section("What it takes", new Words("Capturing takes the unit's whole turn, and it belongs to that city for good.")),
      new Section("The last city", new Words("Lose your last city and you're out of the match, along with every unit you have left.")),
      new Section("Read about them", new Cards([new Link(Almanac.IdOf(Land.Village)), new Link(Almanac.IdOf(Land.City))])) { Aside = true });

    yield return Lesson(GROWING, "Growing a city", "The tiles around a city belong to it. Harvest resources there to add more people to your city.", "harvest population level people fruit food farm",
      new Section("Harvest", new Cards([To(BuildingType.Fruit, Price(BuildingType.Fruit)), To(BuildingType.Hunting, Price(BuildingType.Hunting)), To(BuildingType.Fishing, Price(BuildingType.Fishing))])),
      new Section("Build", new Cards([To(BuildingType.Farm, Price(BuildingType.Farm)), To(BuildingType.Mine, Price(BuildingType.Mine)), To(BuildingType.LumberHut, Price(BuildingType.LumberHut))])),
      new Section("Levels", new Words("Each level needs one more person than the last: level 1 needs 2, level 2 needs 3. Every level adds 1 coin a turn, room for 1 more unit, and a gift.")),
      new Section("When people leave", new Words("If a city loses people, it keeps its level but earns 1 coin less a turn for each one missing.")));

    yield return Lesson(GIFTS, "The gifts of a city", "Each time a city levels up, pick one of two gifts. If you don't choose by turn's end, you get the first one.", "reward workshop explorer wall resources border population super unit giant park level",
      new Section("Level 2", new Figures([new Figure("gift/2/0", "Workshop", "+1✪ every turn"), new Figure("gift/2/1", "Explorer", "Finds new land")])),
      new Section("Level 3", new Figures([new Figure("gift/3/0", "City wall", "×4 for units that Fortify"), new Figure("gift/3/1", "Resources", "+5✪ right now")])),
      new Section("Level 4", new Figures([new Figure("gift/4/0", "Borders", "Borders grow to 5×5"), new Figure("gift/4/1", "Population", "3 more people")])),
      new Section("Level 5 and up", new Figures([new Figure("gift/5/0", "Super unit", "Your biggest unit"), new Figure("gift/5/1", "Park", $"+1✪ a turn, {Points.PARK} points")])));

    yield return Lesson(LEARNING, "Technologies", "Each technology unlocks new units, buildings, or ways to work the land. There are five branches; learning a card opens the cards beneath it.", "tech tree research learn branch price cost",
      new Section("What they cost", new Words("A card costs 4✪ plus 1, 2, or 3✪ per city, rising deeper in a branch. Fewer cities mean cheaper learning. If your tribe starts partway down a branch, you can still learn earlier cards.")),
      new Section("Where to begin", new Words("See what sits around your capital, and learn how to harvest it."),
        new Cards([Learn(TechIds.ORGANIZATION, "For fruit"), Learn(TechIds.HUNTING, "For animals"), Learn(TechIds.FISHING, "For fish")])),
      new Section("Keys", new Keys((Shortcut.Technologies, "Open the technologies"))) { Aside = true });

    yield return Lesson(TRAINING, "New units", "Click your city to see the unit cards you can train. A brand-new unit waits until next turn to act.", "train recruit heal health recover veteran capacity room",
      new Section("Room", new Words("A city can support one more unit than its level, and you can't train while a unit stands on it. Click a city to highlight its units; empty stools on its card show the spots left.")),
      new Section("Rest", new Words("A unit that does nothing for a whole turn heals: 4 health inside your borders, 2 anywhere else.")),
      new Section("Veterans", new Words($"After {TileActions.KILLS_TO_PROMOTE} victories, a unit can become a veteran. It heals completely, has {TroopManager.VETERAN_HP} more health than before, and earns a name of its own.")));

    yield return Lesson(FIGHTING, "Fighting", "Red rings mark enemies in reach. Hover over one to preview the damage to both sides before you strike.", "attack defense damage combat war strike retaliation bonus cover health band",
      new Section("How damage works", new Words($"Damage weighs attack against defense, and wounded units are weaker at both. Whoever survives hits back, if they're in range. Two healthy Warriors: the attacker deals {blow} and takes {back} back.")),
      new Section("What protects",
        new Fact("×1.5", "defense in forests with Archery, mountains with Climbing, or water with Aquatism"),
        new Fact("×1.5", "for a unit with Fortify defending your city"),
        new Fact("×4", "the same, behind a city wall"),
        new Words("Look for two little shields beside the unit.")),
      new Section("After a victory", new Words("Win up close and your unit steps onto the enemy's tile. Attack from a distance and it stays put.")),
      new Section("Check an enemy first", new Words("Click any enemy to see how far it can move and strike. The ivory band at its base is the health it has left, with a notch every 5.")));

    yield return Lesson(TRADE, "Roads, ports, and trade", "Connect a city to your capital and they trade, adding 1 person to both cities.", "road port outpost bridge connect ship embark raft market trade route",
      new Section("By land", new Words("Follow road to road to move twice as far and skip the forest stop. Roads linking a city to your capital show up paved."), new Cards([To(BuildingType.Road, Price(BuildingType.Road)), To(BuildingType.Bridge, Price(BuildingType.Bridge))])),
      new Section("By sea", new Words($"Two ports link up if they sit at most {TradeNetwork.SEA_REACH} water tiles apart. Step into a port to board a ship. Outposts connect the same way across ice, no ships needed."), new Cards([To(BuildingType.Port, Price(BuildingType.Port)), To(BuildingType.Outpost, Price(BuildingType.Outpost)), new Link(Almanac.IdOf(TroopType.Raft))])),
      new Section("For coins", new Cards([To(BuildingType.Market, Price(BuildingType.Market))])));

    yield return Lesson(PEACE, "Peace and embassies", "You can also talk. Learn Diplomacy, open Players in the menu, and click someone you've met.", "diplomacy treaty ally friend war embassy",
      new Section("Deals on the table",
        new Fact("Peace", "if they accept, neither side can attack the other, and both earn +2✪ a turn"),
        new Fact("Embassy", $"costs {Economy.EmbassyCost(0)}✪ plus {Economy.EmbassyCost(1) - Economy.EmbassyCost(0)}✪ for each embassy you already have; pays +2✪ a turn to both sides, or +4✪ during peace")),
      new Section("When it ends", new Words("Break peace and your units go home, embassies close, and you can't attack that player for 1 turn. Any attack ends every deal.")),
      new Section("What to learn first", new Cards([Learn(TechIds.DIPLOMACY, "For both")])));

    yield return Lesson(MONUMENTS, "Monuments", "Seven monuments, one for each big deed. Every one is free to build, and you can build each once.", "wonder task points",
      new Section($"{book.Buildings[BuildingType.EyeOfGod]!.Population} people and {Points.MONUMENT} points each",
        [.. Common.Gameplay.Monuments.All.Where(wonder => wonder != Wonder.CultOfCiru).Select(wonder => new Fact(BuildingWords.NameOf(wonder), Task(wonder))),
          new Words($"Cymanti don't believe in peace: for them, the {BuildingWords.NameOf(Wonder.CultOfCiru)} replaces the {BuildingWords.NameOf(Wonder.AltarOfPeace)}. To earn it: {Task(Wonder.CultOfCiru)}.")]),
      new Section("How close you are", new Words("Open Monuments in the match menu to track each one.")));

    yield return Lesson(WINNING, "How to win", "Three ways to win, and the host picks which one you play.", "victory mode might perfection glory score points",
      new Section("The three ways",
        new Fact("Might", "last player standing wins"),
        new Fact("Perfection", $"highest score after {GameSettings.DEFAULT_PERFECTION_TURNS} turns wins"),
        new Fact("Glory", $"first to reach {Thousands(GameSettings.DEFAULT_GLORY_SCORE_TARGET)} points wins")),
      new Section("Where points come from", [.. Worth().Select(worth => new Fact($"{worth.Points}", worth.What))]));

    yield return Lesson(TABLES, "Tables and clocks", "Matches start at a table in the lobby. Press New match, pick your settings, add bots, or wait for players to sit down.", "lobby clock timer live hours bot team seat host",
      new Section("Clocks",
        new Fact("Live", "for when everybody is at the table. You start with 1 minute, and every turn adds 8 seconds, 12 per city, and 1 per unit. Run out 3 times and you're out."),
        new Fact("24 hours each", "for people who also have a life. When you run out of time, the others can skip your turn or free your seat."),
        new Fact("No clock", "on this computer, where nobody is in a hurry.")),
      new Section("When you step away", new Words("The match goes on without you. Come back to it in the lobby under Your games.")));

    yield return Lesson(HOUSE, "House rules", "The host can lay custom rule cards on the table. Everyone sees them before readying up, so there are no surprises.", "house rules custom cards option variant coins ruins peace crown",
      new Section("The cards", [.. HouseCards.All.Select(card => new Fact(card.Name, char.ToLowerInvariant(card.Meaning[0]) + card.Meaning[1..]))]),
      new Section("Medals and rankings", new Words("Just for fun. Medals and rankings only count in standard matches.")));

    yield return Lesson(SET, "Make it yours", "Give your tribe your own look. Open Paint your set in the lobby or the match menu.", "paint color crest symbol stand cheer dance name city custom personal box key lock riddle special edition secret",
      new Section("On the workbench",
        new Fact("Paint", "your color; if two are too close, whoever joined later gets a different one"),
        new Fact("Crest", "an emblem above your capital for everyone to see"),
        new Fact("Stand", "what your units stand on: walnut, brass, marble, and more"),
        new Fact("Party", "how you celebrate a win")),
      new Section("Boxes", new Words("Each tribe has one locked box with a riddle on the lid. The key turns up during a match. What is inside? Not a word from this book.")),
      new Section("Names", new Words("Click your city, then the pencil beside its name, to rename it. Anyone who has found it sees the new name.")));

    yield return Lesson(HOME, "On this computer", "No internet, no account. Bots are always ready to play, and friends can share the computer with you.", "offline alone solo bots friends couch sofa pass chair lid daily today calendar",
      new Section("Who you can play",
        new Fact("Bots", "come with a name, a personality, and plenty to say"),
        new Fact("Friends", "press Add Friend at the table to play on one device")),
      new Section("Passing the chair", new Words("A lid covers the board between human turns so nobody peeks. The next player lifts it.")),
      new Section("Today's match", new Words("Each day brings a fresh map, new opponents, and one try. It gets harder all week, so Monday is kinder than Saturday. Servers also run a daily match everyone shares.")));

    yield return Lesson(COMPANY, "Good company", "None of this earns points. Some things are just for the fun of sharing a table.", "tokens throw emote reaction laugh advice help hint picture photo screenshot missed news replay skip ping",
      new Section("Around the board",
        new Fact("Tokens", "toss one on the table to react, and bots toss one back"),
        new Fact("Advice", "in bot matches, a bot shows you the move it would make"),
        new Fact("Pictures", "save a crisp print of the board right now")),
      new Section("While you were away", new Words("When you return, the board replays what others did. Press Space to skip straight to now.")),
      new Section("Keys", new Keys((Shortcut.Token, "Choose a token"), (Shortcut.Advice, "Ask for advice"), (Shortcut.Picture, "Take a picture"), ("Alt + click", "Point out a tile to others"))));
  }

  /// <summary>What a score is made of, the small things first.</summary>
  private static IEnumerable<(string Points, string What)> Worth() {
    yield return ($"{Points.SEEN_TILE}", "for every tile you uncover");
    yield return ($"{Points.STAR_OF_UNIT}", "per coin spent on your units");
    yield return ($"{Points.OWN_TILE}", "each tile inside your borders");
    yield return ($"{Points.CITY_LEVEL}", "for each city level, plus a few points per person you add");
    yield return ($"{Points.CITY}", "each city, or each temple level");
    yield return ($"{Points.TECHNOLOGY}–{Points.TECHNOLOGY * 3}", "per technology, worth more deeper in a branch");
    yield return ($"{Points.PARK}", "a park");
    yield return ($"{Points.MONUMENT}", "a monument");
  }

  private static string Thousands(int number) => number.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
}
