// cspell:ignore Mossbacks
namespace OpenPolytopia;

using System.Collections.Generic;
using Common;
using Godot;

/// <summary>What there is to say about a special edition.</summary>
/// <param name="Name">What it's called. Nobody gets to know before the box is open.</param>
/// <param name="Riddle">What is written on the box.</param>
/// <param name="Words">What the leaflet in the box says.</param>
public sealed record EditionSheet(string Name, string Riddle, string Words);

/// <summary>The words that belong to the special editions. What the riddles mean is only known to the server.</summary>
public static class EditionCatalog {
  private static readonly Dictionary<TribeType, EditionSheet> _all = new() {
    [TribeType.Imperius] = new("Sacred Geese", "Count your capital, then count six more beside it on the same turn. Only then will the senate look up.", "They saved the capital by yelling at midnight. Nobody has dared take the armor back."),
    [TribeType.Bardur] = new("Mossbacks", "The stew pot is big and winter is long. Bring back eight dinners from the woods before the board is cleared.", "If a hill gets up and walks toward the fire, offer it soup. That is probably your uncle."),
    [TribeType.Oumaji] = new("Three Wishes", "Foot soldiers lose their shoes in the dunes. Put eight saddles on the sand at the same time, and hear the lid click.", "They come out of brass jars and grant three wishes, each one worse than the last."),
    [TribeType.Kickoo] = new("The Ones Who Walked", "Let the waves lap at three walled towns flying your colors at the same time. Sandcastles do not count.", "Our elders swear the stone heads walked here. The flowers are for luck; the fish is a joke."),
    [TribeType.Vengir] = new("Nobody Home", "Why spread a grudge across a whole week? Clear four enemies off the board before you hand the turn over.", "The first Vengir wore out, so the armor kept going without them. Hardly anyone noticed."),
    [TribeType.Elyrion] = new("Star Signs", "Patience is rare in a forest full of sparks. Wait until two eggs have grown wings and fire at the same time.", "Someone connected the dots in the night sky, and the shapes climbed down to play."),
    [TribeType.XinXi] = new("Year of the Lion", "The view is never the same twice. Put your boots on ten different peaks before the match is done.", "Our fiercest guardian has four legs, two pairs of boots, and constant arguments inside."),
    [TribeType.Zebasi] = new("The Council", "Swords win the afternoon, but grain wins the year. Tend twelve plots of golden crop at the same time.", "They swore an oath never to eat a neighbor. Meetings still end early whenever someone yawns."),
    [TribeType.Hoodrick] = new("The Masked Ones", "Stay under the leaves where nobody looks. Drop five foes with bowshots from the shade of the trees.", "A bear, a badger, and too many hooded raccoons. Do not leave your coins on the stump."),
    [TribeType.AiMo] = new("Later", "Win the match after five turns in a row without moving a foot or lifting a hand. Haste is noisy.", "They climbed down to start an empire, got halfway across the road, and took a nap."),
    [TribeType.Quetzali] = new("Not Quite Extinct", "Keep one stubborn piece standing after seven blows hit its shield. Rudeness works both ways.", "Every bird remembers being bigger. These ones simply refused to get any smaller."),
    [TribeType.Yadakk] = new("The Golden Hoard", "Finish the game with five towns linked together by road. A merchant hates walking through grass.", "They store the treasury in their cheeks. Auditing them takes patience and sunflower seeds."),
    [TribeType.Polaris] = new("Before the Thaw", "Turn more than half the board to ice, and a generous bit past that. Spring can wait its turn.", "The ice kept them fresh for ten thousand years. They are still grumpy about waking up."),
    [TribeType.Aquarion] = new("Below the Light", "Sink the whole yard around five towns you hold at the same time. Not one dry patch left to wipe your feet.", "Down where the sun gives up, they carry their own lamps. Do not follow the friendly light."),
    [TribeType.Cymanti] = new("What Lies Beneath", "If one crawler eats its way to four segments, the box will stop pretending to be locked.", "They look like a whole army of mushrooms. Underground, it is just one very busy neighbor."),
    [TribeType.Luxidoor] = new("The Clockwork Court", "Walk a simple pawn straight onto a rival throne. Sometimes the cheapest piece on the table gets the last laugh.", "Polished brass, spotless manners, and a ticking sound during speeches. Never lose the key."),
  };

  public static EditionSheet Of(TribeType tribe) => _all[tribe];

  /// <summary>What hangs from the ribbon at the end of a match in which somebody has done what the riddle asks for. It doesn't say what for.</summary>
  public static MedalSheet KeyTo(TribeType tribe) => new(Editions.KeyOf(tribe), "A small key", "", "It doesn't say what it opens. But something on your workbench has begun to knock.", 'a', Color.FromHtml("#6B4A9B")) { Model = "medals/key" };
}
