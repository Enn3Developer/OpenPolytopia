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
      Keywords = keywords, Sections = sections, Captions = id == VILLAGES ? ["Walk in", "Wait for a turn", "Take it"] : id == LEARNING ? ["Organization", "Farming", "Construction"] : [],
    };
    static Link To(BuildingType type, string note = "") => new(Almanac.IdOf(type), note);
    static Link Learn(string tech, string note = "") => new(Almanac.IdOfTech(tech), note);
    string Price(BuildingType type) => $"{book.Buildings[type]!.Cost}✪";
    static string Task(Wonder wonder) => TechCatalog.WonderTask(wonder) is var task ? char.ToLowerInvariant(task[0]) + task[1..] : "";
    var (blow, back) = new Duels().Blow(TroopType.Warrior, TroopType.Warrior);

    yield return Lesson(TURN, "Your turn", "Everybody plays in turn. On yours you can do as much as your coins and your units allow, in any order.", "start begin coins stars money income end",
      new Section("Coins", new Words("Coins pay for everything. From the second turn on, every city gives you as many as its level when your turn begins, and the capital one more. What you don't spend stays yours.")),
      new Section("Units", new Words("Each of them can move once and attack once, but after moving only the ones with Dash can still attack. When nobody has anything left to do the big button turns green: pass the turn on.")),
      new Section("Keys", new Keys((Shortcut.NextUnit, "Next unit that can act"), (Shortcut.EndTurn, "End the turn"))));

    yield return Lesson(MOVING, "Moving", "Click a unit to pick it up. The light rings around it are where it can go: click one of them.", "move walk select click unit camera zoom road mountain forest",
      new Section("What stops a unit",
        new Fact("Forests and mountains", "whoever goes in stays there until the next turn"),
        new Fact("Enemies", "nobody runs past them: a unit stops as soon as it's next to one"),
        new Fact("Face-down tiles", "nobody walks through what they can't see"),
        new Fact("Friends", "don't: they step aside")),
      new Section("What is below", new Words("Click the same tile again to see the ground under the unit, or the city it stands in.")),
      new Section("Keys", new Keys(("W A S D", "Look around"), (Shortcut.Capital, "Go to your capital"), ("Esc", "Put the unit down"))));

    yield return Lesson(FOG, "Into the fog", "Most of the tiles begin face down. A unit turns over the ones next to it, and from a mountain the ones two tiles away.", "explore discover hidden clouds map vision",
      new Section("What there is to find",
        new Fact("Villages", "waiting for somebody to rule them"),
        new Fact("Ruins", "start a turn on one and look inside"),
        new Fact("Lighthouses", "one in each corner: they bring people to your capital"),
        new Fact("Other tribes", $"whoever finds them first gets {Points.StarsForMeeting(0)}✪, up to {Points.StarsForMeeting(int.MaxValue / 2)}✪ if they are doing well")),
      new Section("Read about them", new Cards([new Link(Almanac.IdOf(Land.Village)), new Link(Almanac.IdOf(Land.Ruin)), new Link(Almanac.IdOf(Land.Lighthouse))], Small: true)),
      new Section("Keys", new Keys((Shortcut.Map, "The whole map"))));

    yield return Lesson(VILLAGES, "Villages and cities", "Walk into a village, wait for your next turn, and take it. Now it's a city of yours, with the land around it.", "capture conquer take city capital lose eliminated siege",
      new Section("Enemy cities", new Words("It works in the same way: beat whoever is inside, walk in, stay for a turn. Meanwhile that city gives them no coins.")),
      new Section("What it takes", new Words("The unit does nothing else in that turn, and from then on it lives there.")),
      new Section("The last city", new Words("Whoever loses it is out of the match, with all the units that are left.")),
      new Section("Read about them", new Cards([new Link(Almanac.IdOf(Land.Village)), new Link(Almanac.IdOf(Land.City))])) { Aside = true });

    yield return Lesson(GROWING, "Growing a city", "Everything next to a city belongs to it. What grows there can be harvested, and brings new people in.", "harvest population level people fruit food farm",
      new Section("Harvest", new Cards([To(BuildingType.Fruit, Price(BuildingType.Fruit)), To(BuildingType.Hunting, Price(BuildingType.Hunting)), To(BuildingType.Fishing, Price(BuildingType.Fishing))])),
      new Section("Build", new Cards([To(BuildingType.Farm, Price(BuildingType.Farm)), To(BuildingType.Mine, Price(BuildingType.Mine)), To(BuildingType.LumberHut, Price(BuildingType.LumberHut))])),
      new Section("Levels", new Words("For the next level a city needs one person more than its level is now. Every level brings one more coin each turn, room for one more unit, and a gift.")),
      new Section("When people leave", new Words("When what fed them is gone the city keeps its level, but earns a coin less for everybody who is missing.")));

    yield return Lesson(GIFTS, "The gifts of a city", "Every time a city grows you choose one of two gifts. If you forget, at the end of the turn you get the first.", "reward workshop explorer wall resources border population super unit giant park level",
      new Section("Level 2", new Figures([new Figure("gift/2/0", "Workshop", "+1✪ every turn"), new Figure("gift/2/1", "Explorer", "Finds new land")])),
      new Section("Level 3", new Figures([new Figure("gift/3/0", "City wall", "Units defend ×4"), new Figure("gift/3/1", "Resources", "+5✪ right now")])),
      new Section("Level 4", new Figures([new Figure("gift/4/0", "Borders", "5×5 tiles of land"), new Figure("gift/4/1", "Population", "3 more people")])),
      new Section("Level 5 and more", new Figures([new Figure("gift/5/0", "Super unit", "The biggest you have"), new Figure("gift/5/1", "Park", $"+1✪ every turn, {Points.PARK} points")])));

    yield return Lesson(LEARNING, "Technologies", "Each of them gives you something: units, buildings, new ways to use the land. There are five branches, and every card opens the ones below it.", "tech tree research learn branch price cost",
      new Section("What they cost", new Words("4✪, and 1, 2 or 3 more for every city you own: the farther down, the dearer. A small tribe learns fast. Whoever begins in the middle of a branch can learn what comes before as well.")),
      new Section("Where to begin", new Words("Look at what grows around your capital, and learn how to eat it."),
        new Cards([Learn(TechIds.ORGANIZATION, "For fruit"), Learn(TechIds.HUNTING, "For animals"), Learn(TechIds.FISHING, "For fish")])),
      new Section("Keys", new Keys((Shortcut.Technologies, "Open the technologies"))) { Aside = true });

    yield return Lesson(TRAINING, "New units", "Click a city of yours: the cards are the units it can train. A new one has to wait for the next turn.", "train recruit heal health recover veteran capacity room",
      new Section("Room", new Words("A city has room for one unit more than its level, and nobody can be trained while somebody stands in it. Click the city and its units light up: the empty stools on its card are the places left.")),
      new Section("Rest", new Words("A unit that does nothing all turn gets health back: 4 on your land, 2 anywhere else.")),
      new Section("Veterans", new Words($"After {TileActions.KILLS_TO_PROMOTE} victories a unit can become a veteran: all its health back, {TroopManager.VETERAN_HP} more than before, and a name of its own.")));

    yield return Lesson(FIGHTING, "Fighting", "Red rings mark the enemies in reach. Rest the pointer on one: the numbers say how it would end for both.", "attack defense damage combat war strike retaliation bonus cover health band",
      new Section("How hard it hits", new Words($"Attack against defense, and who is hurt does less of both. Whoever survives strikes back, if it can reach. Between two healthy Warriors, the first deals {blow} and gets {back} back.")),
      new Section("What protects",
        new Fact("×1.5", "in forests with Archery, on mountains with Climbing, on water with Aquatism"),
        new Fact("×1.5", "in a city of its own, for units that Fortify"),
        new Fact("×4", "in the same city, with a wall"),
        new Words("Two small shields next to a unit are the sign.")),
      new Section("After a victory", new Words("Whoever fights hand to hand and wins takes the place of the loser. Those who shoot stay where they are.")),
      new Section("Before it's too late", new Words("Click an enemy to see where it can go, and whom it can reach. The ivory band at its feet is the health it has left, with a notch every 5 points.")));

    yield return Lesson(TRADE, "Roads, ports and trade", "A city that is joined to your capital trades with it: one more person in both.", "road port outpost bridge connect ship embark raft market trade route",
      new Section("By land", new Words("From road to road units go twice as far, and forests don't stop them. Where goods travel to your capital the road is paved."), new Cards([To(BuildingType.Road, Price(BuildingType.Road)), To(BuildingType.Bridge, Price(BuildingType.Bridge))])),
      new Section("By sea", new Words($"Two ports are joined if there are no more than {TradeNetwork.SEA_REACH} tiles of water between them. Units that walk into one go aboard. Outposts do the same over the ice, without any ships."), new Cards([To(BuildingType.Port, Price(BuildingType.Port)), To(BuildingType.Outpost, Price(BuildingType.Outpost)), new Link(Almanac.IdOf(TroopType.Raft))])),
      new Section("For coins", new Cards([To(BuildingType.Market, Price(BuildingType.Market))])));

    yield return Lesson(PEACE, "Peace and embassies", "You can also talk. Learn Diplomacy, open Players in the menu, and click on somebody you have met.", "diplomacy treaty ally friend war embassy",
      new Section("What there is to say",
        new Fact("Peace", "if they accept, nobody attacks anybody, and both of you get 2✪ every turn"),
        new Fact("Embassy", $"for {Economy.EmbassyCost(0)}✪, and {Economy.EmbassyCost(1) - Economy.EmbassyCost(0)} more for every one you already have, it brings 2✪ every turn to both of you, and 4✪ in times of peace")),
      new Section("When it ends", new Words("If you break the peace your units go home, the embassies close, and you can't attack them for a turn. If somebody attacks, everything is off.")),
      new Section("Where to learn it", new Cards([Learn(TechIds.DIPLOMACY, "For both of them")])));

    yield return Lesson(MONUMENTS, "Monuments", "Seven of them, one for each deed. They cost nothing, and everybody can build each of them once.", "wonder task points",
      new Section($"{book.Buildings[BuildingType.EyeOfGod]!.Population} people and {Points.MONUMENT} points each",
        [.. Common.Gameplay.Monuments.All.Where(wonder => wonder != Wonder.CultOfCiru).Select(wonder => new Fact(TechCatalog.WonderName(wonder), Task(wonder))),
          new Words($"Cymanti don't believe in peace: they have the {TechCatalog.WonderName(Wonder.CultOfCiru)} instead of the {TechCatalog.WonderName(Wonder.AltarOfPeace)}. The task is to {Task(Wonder.CultOfCiru)}.")]),
      new Section("How far you are", new Words("Monuments, in the menu of the match, says it for each of them.")));

    yield return Lesson(WINNING, "How to win", "There are three ways to play. Whoever sets the table chooses one.", "victory mode might perfection glory score points",
      new Section("The three ways",
        new Fact("Might", "the last one standing wins"),
        new Fact("Perfection", $"the best score after {GameSettings.DEFAULT_PERFECTION_TURNS} turns wins"),
        new Fact("Glory", $"the first to {Thousands(GameSettings.DEFAULT_GLORY_SCORE_TARGET)} points wins")),
      new Section("Points for what you have", [.. Worth().Select(worth => new Fact($"{worth.Points}", worth.What))]));

    yield return Lesson(TABLES, "Tables and clocks", "Every match starts at a table. Press New match, change what you like, add some bots, or wait for somebody to sit down.", "lobby clock timer live hours bot team seat host",
      new Section("Clocks",
        new Fact("Live", "for those who are all there. You begin with a minute, and every turn adds 8 seconds, 12 for each city and 1 for each unit. Late three times, and you are out."),
        new Fact("24 hours each", "for those who also have a life. When somebody is late the others can skip the turn, or free the chair."),
        new Fact("No clock", "on this computer, where nobody is in a hurry.")),
      new Section("While you are away", new Words("The match goes on without you. It waits for you in the lobby, under Your games.")));

    yield return Lesson(HOUSE, "House rules", "Every family plays it a little differently. The host deals these cards, and everybody sees them before they say that they are ready.", "house rules custom cards option variant coins ruins peace crown",
      new Section("The cards", [.. LobbyScreen.HOUSE_RULES.Select(card => new Fact(card.Name, char.ToLowerInvariant(card.Meaning[0]) + card.Meaning[1..]))]),
      new Section("What they are worth", new Words("A good time. Medals and rankings are only for matches by the book.")));

    yield return Lesson(SET, "Make it yours", "Nobody should have to play with somebody else's pieces. Press Paint your set, in the lobby or in the menu of a match, and roll up your sleeves.", "paint color crest symbol stand cheer dance name city custom personal box key lock riddle special edition secret",
      new Section("On the workbench",
        new Fact("Paint", "whoever sits down later takes another one if yours is too much like theirs"),
        new Fact("Crest", "it hangs over your capital, for everybody to see"),
        new Fact("Stand", "your units look better on walnut, or on brass, or on marble"),
        new Fact("Party", "what they do when you win")),
      new Section("Boxes", new Words("There is one for every tribe, and each has a lock and a riddle on it. The key turns up in a match. What's in there isn't written in this book either.")),
      new Section("Names", new Words("Click a city of yours, then the pencil next to its name. Everybody who knows the city learns the new one.")));

    yield return Lesson(HOME, "On this computer", "No internet, no account, and always a bot who wants to play. Friends are even better, if they fit on the sofa.", "offline alone solo bots friends couch sofa pass chair lid daily today calendar",
      new Section("Who can sit down",
        new Fact("Bots", "each has a name, a temper and something to say"),
        new Fact("Friends", "press Add Friend at a table, and share the chair")),
      new Section("Passing the chair", new Words("When the turn goes to a friend the lid comes down on the board, so that nobody can peek. Whoever is next lifts it.")),
      new Section("Today's match", new Words("There is a new one every day, with a map and rivals of its own. You have one try, and Mondays are much kinder than Saturdays. Every server has one too, the same for everybody.")));

    yield return Lesson(COMPANY, "Good company", "Half of a match happens around the board, and nobody keeps the score of that half.", "tokens throw emote reaction laugh advice help hint picture photo screenshot missed news replay skip ping",
      new Section("What there is to do",
        new Fact("Tokens", "throw one on the table to say what you think. Bots throw back"),
        new Fact("Advice", "in a match against bots, one of them tells you what it would do"),
        new Fact("Pictures", "of the table as it is now, on good paper")),
      new Section("What you have missed", new Words("When you come back you see what the others did in the meantime. Space goes straight to now.")),
      new Section("Keys", new Keys((Shortcut.Token, "Choose a token"), (Shortcut.Advice, "Ask for advice"), (Shortcut.Picture, "Take a picture"), ("Alt + click", "Point at a tile for the others"))));
  }

  /// <summary>What a score is made of, the small things first.</summary>
  private static IEnumerable<(string Points, string What)> Worth() {
    yield return ($"{Points.SEEN_TILE}", "a tile that you have turned over");
    yield return ($"{Points.STAR_OF_UNIT}", "every coin that your units have cost");
    yield return ($"{Points.OWN_TILE}", "a tile inside your borders");
    yield return ($"{Points.CITY_LEVEL}", "a level of a city, a little for everybody who moves in");
    yield return ($"{Points.CITY}", "a city, or a level of a temple");
    yield return ($"{Points.TECHNOLOGY}–{Points.TECHNOLOGY * 3}", "a technology, the farther down the better");
    yield return ($"{Points.PARK}", "a park");
    yield return ($"{Points.MONUMENT}", "a monument");
  }

  private static string Thousands(int number) => number.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
}
