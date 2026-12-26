namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>What there is to know about a medal, for whoever looks at the shelf.</summary>
/// <param name="Medal">Which one.</param>
/// <param name="Name">What it's called.</param>
/// <param name="Hint">How to earn it. Nobody gets to read the ones of the secrets.</param>
/// <param name="Words">What there is to say to who has earned it.</param>
/// <param name="Ribbon">The pattern of its ribbon: <c>a</c>, <c>b</c> or <c>c</c>.</param>
/// <param name="Color">The color of its ribbon.</param>
public sealed record MedalSheet(Medal Medal, string Name, string Hint, string Words, char Ribbon, Color Color) {
  /// <summary>The model, below <c>assets/models</c>.</summary>
  public string Model { get; init; } = "medals/" + string.Concat(Medal.ToString().Select((letter, i) => i > 0 && char.IsUpper(letter) ? $"_{letter}" : $"{letter}")).ToLowerInvariant();
}

/// <summary>All the medals, in the order in which they hang. How much is enough for each is in <see cref="MedalRules"/>.</summary>
public static class MedalCatalog {
  private static readonly Color _red = Color.FromHtml("#BE4639"), _blue = Color.FromHtml("#2F75A1"), _green = Color.FromHtml("#4F8D37"), _gold = Color.FromHtml("#D9A034"),
    _purple = Color.FromHtml("#80509F"), _teal = Color.FromHtml("#2D8989"), _orange = Color.FromHtml("#D9752C"), _navy = Color.FromHtml("#34487A"), _rose = Color.FromHtml("#D8748B");

  public static IReadOnlyList<MedalSheet> All { get; } = [
    new(Medal.OutOfTheBox, "Out of the Box", "Finish a match without leaving early, whatever the score.", "The lid is off, the pieces are out, and you saw it through. Pull up a chair.", 'a', _blue),
    new(Medal.BeginnersLuck, "Beginner's Luck", "Win a match.", "Nobody needs to know how much of that you planned.", 'b', _gold),
    new(Medal.CapitalGains, "Capital Gains", "Capture an opponent's capital.", "They left the front door unlocked. You moved the furniture in.", 'c', _purple),
    new(Medal.MonumentalEgo, "Monumental Ego", "Build a monument.", "Nothing says humble leadership like carving your own name in stone.", 'a', _red),
    new(Medal.NoHardFeelings, "No Hard Feelings", "Beat another person in a match.", "You won, and hopefully you are still on speaking terms. Offer them a cup of tea.", 'b', _navy),
    new(Medal.ChoppingBoard, "Chopping Board", "Take down thirty units in one match.", "You sent thirty carved pieces back to the box. Somebody else can sweep the table.", 'c', _green),
    new(Medal.FriendsInHighPlaces, "Friends in High Places", "Have five giants, or your tribe's equivalent, on the board at once.", "You brought five big friends to a quiet evening. The table is creaking.", 'a', _teal),
    new(Medal.NoTileUnturned, "No Tile Unturned", "Uncover every tile of a map that began in the fog.", "Not a single square left in the dark. You even checked behind the sofa.", 'b', _orange),
    new(Medal.TechTreeHugger, "Tech Tree Hugger", "Learn every technology in one match.", "You studied the whole tree from roots to twigs. Nobody can say you skipped a page.", 'c', _red),
    new(Medal.HomeByDinner, "Home by Dinner", "Defeat every opponent in fifteen turns or fewer.", "Whole world settled and the soup is still hot. Go wash your hands.", 'a', _navy),
    new(Medal.NotAScratch, "Not a Scratch", "Win with zero units lost in a match where you defeat at least five.", "Everyone you sent out made it back home. Cannot say the same for the neighbors.", 'c', _gold),
    new(Medal.NobodyGotHurt, "Nobody Got Hurt", "Win a match lasting fifteen turns or more without attacking anyone.", "You smiled, built roads, and walked away with the trophy. The cat approves.", 'a', _green),
    new(Medal.BackToTheDrawingBoard, "Back to the Drawing Board", "Lose your capital and still win the match.", "Most people fold the board right there. You just moved house and kept going.", 'b', _red),
    new(Medal.SaturdayKnight, "Saturday Knight", "Win the match of the day on a Saturday.", "Some people go out on Saturday night. You conquered a tabletop in your socks.", 'c', _navy),
    new(Medal.SevenDayItch, "Seven-Day Itch", "Play the match of the day seven days in a row.", "A whole week of daily boards. At this point, you might as well leave the table set.", 'b', _teal),
    new(Medal.PartOfTheFurniture, "Part of the Furniture", "Finish fifty matches.", "Fifty boards played to the end. Even the cat does not look up when you walk in.", 'a', _orange),
    new(Medal.IdentityCrisis, "Identity Crisis", "Win with every tribe in the game.", "You have worn every hat in the box. Good luck remembering whose side you are on.", 'c', _purple),
    new(Medal.WoodenSpoon, "The Wooden Spoon", "", "Dead last, and you never flipped the board. Honestly, that takes character.", 'b', _red),
    new(Medal.Quack, "Quack", "", "That is ten ducks on the cloth. Your diplomacy is loud, yellow, and squeaky.", 'a', _blue),
    new(Medal.NiceRoundNumber, "A Nice Round Number", "", "Look at those tidy zeros on the tally. You probably line up the coasters too.", 'c', _rose),
  ];

  /// <summary>Keys aren't on the list, because they never hang on the shelf.</summary>
  public static MedalSheet Of(Medal medal) => Editions.IsKey(medal) ? EditionCatalog.KeyTo(Editions.TribeOf(medal)) : All.First(sheet => sheet.Medal == medal);

  /// <summary>How far somebody is with the ones that take more than a match; empty for all the others.</summary>
  public static string ProgressOf(Medal medal, MedalsPacket shelf) => medal switch {
    Medal.PartOfTheFurniture => $"{shelf.Matches} of {MedalRules.MANY_MATCHES} so far",
    Medal.IdentityCrisis => $"{shelf.Tribes.Count} of {System.Enum.GetValues<TribeType>().Length} so far",
    Medal.SevenDayItch when shelf.Streak > 1 => $"{shelf.Streak} days so far",
    _ => "",
  };
}
