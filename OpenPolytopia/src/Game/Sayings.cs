namespace OpenPolytopia;

using System;
using System.Collections.Generic;

/// <summary>
/// What is written on the cards that lie on the table. Half of them give good advice, and it has to be true: a test compares
/// it with the rules. The others have no such duty.
/// </summary>
internal static class Sayings {
  internal static readonly string[] Advice = [
    "A wounded unit hits as softly as it looks. Attack with the ones that feel well.",
    "Strike from two tiles away, and a sword has nothing to answer with.",
    "Who does nothing for a whole turn gets better: four points at home, two everywhere else.",
    "Walk into a village today, and it's yours tomorrow. Bring something to read.",
    "The more cities you have, the more it costs to learn. Study first, or conquer so much that it doesn't matter.",
    "Philosophy makes everything else a third cheaper to learn. Philosophers never mention it.",
    "Behind a wall, a warrior defends himself four times as well. A swordsman doesn't: he is too proud to hide.",
    "From the top of a mountain you can see twice as far. Nobody goes up there for the food.",
    "Horses stop next to an enemy. One warrior in the right place can hold a whole army of them.",
    "On a road every step counts half. Your boots will thank you.",
    "Connect a city to your capital, and somebody moves into both. Cut the road, and they leave again.",
    "Three victories make a veteran: healthy again, and with five more points of life.",
    "Windmills like farms, sawmills like huts and forges like mines. Build them where they have many around.",
    "A market lives on the mills and forges around it, and earns up to eight stars a turn. Not bad for some shouting.",
    "A city can keep one unit more than its level. After that, they have to sleep somewhere else.",
    "There is one star in every forest you clear. It won't change your life, but it can change a turn.",
    "Whoever finds the others first gets stars for good manners: three, or more if they are doing well.",
    "An embassy pays both sides two stars a turn, and four if they are at peace. The snacks are included.",
    "A city earns nothing while an enemy stands in it. Show him the door before you do anything else.",
    "A catapult has no defense at all. Somebody should stand in front of it, and it shouldn't be your favorite.",
    "Riders can strike and run away in the same turn. Nobody said it was elegant.",
    "A knight goes on as long as he wins. Leave him a row of tired warriors and enjoy the view.",
    "Forests only protect who has learned Archery, and mountains who has learned Climbing. The others just stand there.",
    "A temple gets better every three turns, five levels in all. It's the only building that is paid to be patient.",
  ];

  internal static readonly string[] Humor = [
    "I would tell you what your opponent is planning, but I'm a card.",
    "Everybody has a plan until a giant walks in.",
    "The dice on this table have never decided anything. Please don't tell them.",
    "That wasn't a mistake. It was a long explanation of what not to do.",
    "Peace is what one offers when the catapults are in the wrong place.",
    "Somewhere a farmer is wondering why his field is on the news again.",
    "It's only a game, said the one who was winning.",
    "The coffee is not part of the strategy. The strategy is not part of the coffee either.",
    "Everything here is made of wood, including some of the excuses.",
    "The fish have asked to be left out of this.",
    "Nobody remembers who came second. The replay does.",
    "Bots don't hold a grudge. They write it down.",
    "Silence at the table means that somebody is about to attack, or has gone to look for snacks.",
    "Just one more turn, as the great philosophers used to say at two in the morning.",
    "The compass knows where the north is. What you want to do there is your business.",
    "Every meeple thinks that this story is about him.",
    "Your capital is lovely at this time of the year. It would be a shame to leave it alone.",
    "The mountains were here first, and they are not impressed.",
    "Shuffled by hand, by somebody without hands.",
    "If you hear a knock, it's only the opportunity. Or a rider.",
  ];

  private static readonly Queue<string> _deck = [];

  /// <summary>The next card: none of them comes twice until all of them have been seen.</summary>
  public static string Next() {
    if (_deck.Count == 0) {
      string[] cards = [.. Advice, .. Humor];
      Random.Shared.Shuffle(cards);
      foreach (var card in cards) _deck.Enqueue(card);
    }
    return _deck.Dequeue();
  }
}
