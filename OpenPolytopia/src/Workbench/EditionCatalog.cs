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
    [TribeType.Imperius] = new("Sacred Geese", "An empire is a nest with six more around it. Somebody has to sit on all of them at the same time.", "They saved the Capitol once. Nobody has been allowed to forget it."),
    [TribeType.Bardur] = new("Mossbacks", "Whoever lives under the mountain doesn't ask for much. Eight plates, and on each of them something that had legs this morning.", "They were here before the trees. Some of the trees are on them."),
    [TribeType.Oumaji] = new("Three Wishes", "Rub it, and ask for wind. Eight saddles in the air at the same moment, and whoever is on foot hasn't seen a thing.", "This was the first one."),
    [TribeType.Kickoo] = new("The Ones Who Walked", "Three of them stand by the water and look out, each with a wall at its back. They are waiting for you to do the same.", "They say that they came down to the sea by themselves. They say nothing about it."),
    [TribeType.Vengir] = new("Nobody Home", "In a single night it knocked on four doors. In the morning all of them stood open, and there was no one left to ask.", "The armor still fights. Somebody should tell it."),
    [TribeType.Elyrion] = new("Star Signs", "Keep two eggs warm, and both of the little ones in one piece. One evening they light up the whole sky together.", "You will meet somebody tall, dark and a long way off."),
    [TribeType.XinXi] = new("Year of the Lion", "The dance goes up before it comes down. Ten summits, and never the same one twice.", "Two people in one costume, and neither of them wants to be the back."),
    [TribeType.Zebasi] = new("The Council", "When everybody comes to the waterhole, everybody is hungry. Twelve fields, all of them at the same time, or they start with each other.", "In the great drought they swore not to eat one another. That was a while ago."),
    [TribeType.Hoodrick] = new("The Masked Ones", "Five of them never knew what hit them, or which tree it came from.", "They take from the rich. The poor have already been seen to."),
    [TribeType.AiMo] = new("Later", "For five turns nobody takes a step. And when it's all over, everything is still theirs.", "They will conquer the Square. There is no hurry."),
    [TribeType.Quetzali] = new("Not Quite Extinct", "Seven times the sky fell down, always on the same one. It's still standing there, looking up.", "The reports were written by somebody who ran very fast."),
    [TribeType.Yadakk] = new("The Golden Hoard", "In at the first gate, out at the fifth, and never off the road. The wheel has to turn until the very end.", "The Horde was feared from sea to sea. This is the other one."),
    [TribeType.Polaris] = new("Before the Thaw", "The last ones to see this much ice had trunks. Half of the square is not enough.", "They want the ice age back. They have kept the best parts."),
    [TribeType.Aquarion] = new("Below the Light", "What lives down there doesn't come up. The water has to go and get them: five cities, and not one dry spot left.", "If you see something shine down there, swim the other way."),
    [TribeType.Cymanti] = new("What Lies Beneath", "It grows in a row, and each holds on to the one in front. Four are enough, if the first one is hungry.", "The largest living thing in the world is a mushroom. It has noticed you."),
    [TribeType.Luxidoor] = new("The Clockwork Court", "Kings look out for queens, for towers and for horses. Nobody ever looks at the pawn.", "Wind them up once a week, and never ask about the last owner."),
  };

  public static EditionSheet Of(TribeType tribe) => _all[tribe];

  /// <summary>What hangs from the ribbon at the end of a match in which somebody has done what the riddle asks for. It doesn't say what for.</summary>
  public static MedalSheet KeyTo(TribeType tribe) => new(Editions.KeyOf(tribe), "A small key", "", "It doesn't say what it opens. But something on your workbench has begun to knock.", 'a', Color.FromHtml("#6B4A9B")) { Model = "medals/key" };
}
