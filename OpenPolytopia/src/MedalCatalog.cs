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
    new(Medal.OutOfTheBox, "Out of the Box", "Finish a match. How it goes doesn't matter, as long as you stay until it's over.", "You finished a match. The pieces will never fit in the box again.", 'a', _blue),
    new(Medal.BeginnersLuck, "Beginner's Luck", "Win a match.", "Your first victory. Everybody else says that it was luck.", 'b', _gold),
    new(Medal.CapitalGains, "Capital Gains", "Take somebody's capital.", "You took a capital. The previous owner is writing a very long letter.", 'c', _purple),
    new(Medal.MonumentalEgo, "Monumental Ego", "Build a monument.", "You built a monument. The statue on top looks a lot like you.", 'a', _red),
    new(Medal.NoHardFeelings, "No Hard Feelings", "Win a match against another person.", "You beat a friend. They say that it's fine. It isn't.", 'b', _navy),
    new(Medal.ChoppingBoard, "Chopping Board", "Take down thirty units in one match.", "Thirty units in one match. The board has seen things.", 'c', _green),
    new(Medal.FriendsInHighPlaces, "Friends in High Places", "Have five giants at the same time, or whatever your tribe has in their place.", "Five giants at once. This is what one sees of them from down here.", 'a', _teal),
    new(Medal.NoTileUnturned, "No Tile Unturned", "See every single tile of a map that began in the fog.", "You turned over every single tile. There was nothing under the last one.", 'b', _orange),
    new(Medal.TechTreeHugger, "Tech Tree Hugger", "Learn every technology there is in one match.", "You know everything. Please don't explain it to the others.", 'c', _red),
    new(Medal.HomeByDinner, "Home by Dinner", "Conquer everybody within fifteen turns.", "Everybody conquered, and the soup is still warm.", 'a', _navy),
    new(Medal.NotAScratch, "Not a Scratch", "Win without losing a single unit, in a match where you take down at least five.", "You won a war without losing anybody. The varnish is still perfect.", 'c', _gold),
    new(Medal.NobodyGotHurt, "Nobody Got Hurt", "Win a match of fifteen turns or more without ever attacking anybody.", "You won without hurting a fly. The others are still looking for the trick.", 'a', _green),
    new(Medal.BackToTheDrawingBoard, "Back to the Drawing Board", "Win a match after losing your capital.", "You lost your capital, and won all the same. It was part of the plan, of course.", 'b', _red),
    new(Medal.SaturdayKnight, "Saturday Knight", "Win the match of the day on a Saturday.", "You won on a Saturday, when the bots have had real coffee.", 'c', _navy),
    new(Medal.SevenDayItch, "Seven-Day Itch", "Play the match of the day for seven days in a row.", "Seven days in a row. Don't scratch: it only gets worse.", 'b', _teal),
    new(Medal.PartOfTheFurniture, "Part of the Furniture", "Finish fifty matches.", "Fifty matches. That chair is yours now, and it has your shape.", 'a', _orange),
    new(Medal.IdentityCrisis, "Identity Crisis", "Win with every tribe there is.", "You have won with every tribe. Who are you, really?", 'c', _purple),
    new(Medal.WoodenSpoon, "The Wooden Spoon", "", "You came last, and stayed. It takes courage, and it makes good soup.", 'b', _red),
    new(Medal.Quack, "Quack", "", "You threw ten ducks on the table in one match. Quack.", 'a', _blue),
    new(Medal.NiceRoundNumber, "A Nice Round Number", "", "A perfectly round number of points. Nobody will ever believe it.", 'c', _rose),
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
