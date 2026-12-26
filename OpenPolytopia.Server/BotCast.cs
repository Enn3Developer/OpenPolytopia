namespace OpenPolytopia.Server;

using OpenPolytopia.Common;

/// <summary>What a bot is like: it decides what it goes for, how it takes things, and what it says about it.</summary>
public enum Temper { Even, Brawler, Builder, Explorer, Diplomat, Schemer, Grump }

/// <summary>What a temper does to the plans of a bot. With 1 everywhere it's nobody in particular.</summary>
/// <param name="Nerve">How bad a fight can look and still be worth it: under 0 only the good ones are.</param>
/// <param name="Chase">How much it likes to be where the enemies are.</param>
/// <param name="Wander">How much it wants to see what is under the next tile.</param>
/// <param name="Thrift">What a technology that feeds the cities is worth.</param>
/// <param name="Drill">What a technology for the army is worth.</param>
/// <param name="Trust">How often it says yes to peace, from 0 to 1.</param>
public sealed record Nature(double Nerve = 0.0, double Chase = 1.0, double Wander = 1.0, double Thrift = 1.0, double Drill = 1.0, double Trust = 0.4) {
  private static readonly Dictionary<Temper, Nature> _natures = new() {
    [Temper.Even] = new(Thrift: 1.5, Drill: 0.8),
    [Temper.Brawler] = new(Nerve: 0.8, Chase: 1.35, Wander: 1.1, Thrift: 1.3, Drill: 1.4, Trust: 0.15),
    [Temper.Builder] = new(Nerve: -0.5, Chase: 0.85, Wander: 0.9, Thrift: 1.6, Drill: 0.8, Trust: 0.7),
    [Temper.Explorer] = new(Chase: 0.9, Wander: 1.6, Thrift: 1.3, Trust: 0.55),
    [Temper.Diplomat] = new(Nerve: -0.5, Chase: 0.9, Thrift: 1.4, Trust: 0.9),
    [Temper.Schemer] = new(Nerve: 0.2, Chase: 1.15, Wander: 1.2, Thrift: 1.4, Drill: 1.1, Trust: 0.6),
    [Temper.Grump] = new(Chase: 0.95, Wander: 1.0, Thrift: 1.5, Drill: 0.9, Trust: 0.25),
  };

  public static Nature Of(Temper temper) => _natures[temper];
}

/// <summary>Everybody who comes to play when there are free seats. They all come from the same workshop.</summary>
public static class BotCast {
  // cspell:disable
  private static readonly Dictionary<string, Temper> _cast = new() {
    ["Rusty Nail"] = Temper.Brawler, ["Big Splinter"] = Temper.Brawler, ["Hilda Hatchet"] = Temper.Brawler,
    ["Mallet Mike"] = Temper.Brawler, ["Crosscut Kate"] = Temper.Brawler, ["Tim Burr"] = Temper.Brawler,
    ["Patty O'Furniture"] = Temper.Builder, ["Dovetail Dora"] = Temper.Builder, ["Beth Bench"] = Temper.Builder,
    ["Mortimer Mortise"] = Temper.Builder, ["Carl Carpenter"] = Temper.Builder, ["Hazel Nutt"] = Temper.Builder,
    ["Compass Rose"] = Temper.Explorer, ["Willow Wander"] = Temper.Explorer, ["Drift Wood"] = Temper.Explorer,
    ["Maple Miles"] = Temper.Explorer, ["Captain Cork"] = Temper.Explorer, ["Fern Faraway"] = Temper.Explorer,
    ["Olive Branch"] = Temper.Diplomat, ["Madame Veneer"] = Temper.Diplomat, ["Count Coaster"] = Temper.Diplomat,
    ["Lady Lacquer"] = Temper.Diplomat, ["Ambrose Ash"] = Temper.Diplomat, ["Uncle Cedar"] = Temper.Diplomat,
    ["Knotty Norman"] = Temper.Schemer, ["Termite Tina"] = Temper.Schemer, ["Loose Screw Lou"] = Temper.Schemer,
    ["Baron Beetle"] = Temper.Schemer, ["Ivy Creeper"] = Temper.Schemer, ["Sly Woodrow"] = Temper.Schemer,
    ["Old Stump"] = Temper.Grump, ["Grandpa Gnarl"] = Temper.Grump, ["Prickly Pine"] = Temper.Grump,
    ["Mrs. Mahogany"] = Temper.Grump, ["Barnaby Bark"] = Temper.Grump, ["Sawdust Sam"] = Temper.Grump,
  };
  // cspell:enable

  public static IReadOnlyCollection<string> Names => _cast.Keys;

  /// <summary>Whoever the name belongs to. Bots of older matches are nobody in particular.</summary>
  public static Temper TemperOf(string name) => _cast.GetValueOrDefault(name);

  /// <summary>What they like to carve on their crests.</summary>
  private static readonly Dictionary<Temper, CrestSymbol[]> _symbols = new() {
    [Temper.Even] = [CrestSymbol.Star, CrestSymbol.Sun, CrestSymbol.Leaf],
    [Temper.Brawler] = [CrestSymbol.Axe, CrestSymbol.Sword, CrestSymbol.Bear, CrestSymbol.Flame, CrestSymbol.Bow],
    [Temper.Builder] = [CrestSymbol.Hammer, CrestSymbol.Wheel, CrestSymbol.Key, CrestSymbol.Wheat, CrestSymbol.Tree],
    [Temper.Explorer] = [CrestSymbol.Ship, CrestSymbol.Anchor, CrestSymbol.Mountain, CrestSymbol.Whale, CrestSymbol.Bird],
    [Temper.Diplomat] = [CrestSymbol.Heart, CrestSymbol.Cup, CrestSymbol.Flower, CrestSymbol.Crown, CrestSymbol.Tower],
    [Temper.Schemer] = [CrestSymbol.Fox, CrestSymbol.Moon, CrestSymbol.Die, CrestSymbol.Mushroom, CrestSymbol.Owl],
    [Temper.Grump] = [CrestSymbol.Snail, CrestSymbol.Crab, CrestSymbol.Fish, CrestSymbol.Tree, CrestSymbol.Wave],
  };

  /// <summary>The set of a bot: always the same one, and they are proud of it. Which paint they get depends on who else is there.</summary>
  public static Kit KitOf(string name) {
    var seed = 17u;
    foreach (var letter in name) seed = unchecked((seed * 31) + letter);
    byte Draw(int howMany, int salt) => (byte)((unchecked((seed ^ ((uint)salt * 0x9E3779B1u)) * 0x85EB_CA77u) >> 8) % (uint)howMany);
    var symbols = _symbols[TemperOf(name)];
    var second = (byte)(1 + Draw(Paints.COUNT, 1));
    var ink = (byte)(1 + Draw(Paints.COUNT, 2));
    // Nobody carves something that can't be seen.
    while (Paints.AreAlike(ink, second)) ink = (byte)(1 + (ink % Paints.COUNT));
    return new Kit {
      Stand = (StandWood)Draw(Enum.GetValues<StandWood>().Length, 3), Shape = (CrestShape)Draw(Enum.GetValues<CrestShape>().Length, 4),
      Pattern = (CrestPattern)(1 + Draw(Enum.GetValues<CrestPattern>().Length - 1, 5)), SecondPaint = second, Ink = ink,
      Symbol = symbols[Draw(symbols.Length, 6)], Cheer = (Cheer)Draw(Enum.GetValues<Cheer>().Length, 7)
    };
  }

  /// <summary>Somebody who isn't sitting there yet.</summary>
  public static string Invite(Func<string, bool> isThere) {
    var free = _cast.Keys.Where(name => !isThere(name)).ToList();
    return free.Count > 0 ? free[Random.Shared.Next(free.Count)] : "Bot";
  }
}
