namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>A pot of paint: red, green and blue go from 0 to 1.</summary>
public readonly record struct Paint(string Name, float Red, float Green, float Blue);

/// <summary>All the paints on the shelf. Nobody can have the same one as somebody else at the table, or one that looks like it.</summary>
public static class Paints {
  /// <summary>How many there are, bare wood excluded: more than there are seats at the largest table.</summary>
  public const byte COUNT = 20;
  /// <summary>How far apart two of them have to be, in the eyes of who looks at the board.</summary>
  private const float ALIKE = 0.112f;

  /// <summary>By number; 0 is bare wood, for what belongs to nobody. The numbers are saved with accounts and matches.</summary>
  public static IReadOnlyList<Paint> All { get; } = [
    new("Bare Wood", 0.55f, 0.58f, 0.62f),
    new("Window Cleaner", 0.20f, 0.45f, 0.92f),
    new("Ketchup", 0.88f, 0.22f, 0.26f),
    new("Tree Frog", 0.16f, 0.72f, 0.38f),
    new("Rubber Duck", 0.95f, 0.70f, 0.14f),
    new("Grape Soda", 0.58f, 0.28f, 0.88f),
    new("Swimming Pool", 0.12f, 0.78f, 0.86f),
    new("Traffic Cone", 0.96f, 0.44f, 0.18f),
    new("Dragon Fruit", 0.90f, 0.24f, 0.70f),
    new("Tennis Ball", 0.55f, 0.84f, 0.22f),
    new("Peacock Feather", 0.12f, 0.52f, 0.55f),
    new("Beet Juice", 0.76f, 0.20f, 0.42f),
    new("Brand New Jeans", 0.36f, 0.34f, 0.86f),
    new("Peanut Butter", 0.82f, 0.58f, 0.30f),
    new("Toothpaste", 0.32f, 0.72f, 0.62f),
    new("Lavender Soap", 0.72f, 0.44f, 0.96f),
    new("Piggy Bank", 0.96f, 0.58f, 0.66f),
    new("Burnt Toast", 0.23f, 0.24f, 0.27f),
    new("Mashed Potato", 0.94f, 0.91f, 0.84f),
    new("Hot Chocolate", 0.54f, 0.32f, 0.19f),
    new("Broccoli", 0.18f, 0.42f, 0.24f),
  ];

  private static readonly (float L, float A, float B)[] _seen = [.. All.Select(See)];

  /// <summary>Whether two paints are the same, or so close that nobody could tell the pieces apart.</summary>
  public static bool AreAlike(byte one, byte other) {
    if (one == other) return true;
    var (a, b) = (_seen[one], _seen[other]);
    return MathF.Sqrt(((a.L - b.L) * (a.L - b.L)) + ((a.A - b.A) * (a.A - b.A)) + ((a.B - b.B) * (a.B - b.B))) < ALIKE;
  }

  /// <summary>The paint for somebody who sits down: the one they want if nobody has anything like it, or else the first on the shelf that is free.</summary>
  public static byte Pick(byte wanted, IReadOnlyCollection<byte> taken) {
    ArgumentNullException.ThrowIfNull(taken);
    if (wanted is > 0 and <= COUNT && !taken.Any(other => AreAlike(wanted, other))) return wanted;
    var free = Enumerable.Range(1, COUNT).Select(i => (byte)i).Where(paint => !taken.Contains(paint)).ToList();
    // At a really large table some of them have to look a little like each other.
    return free.Where(paint => !taken.Any(other => AreAlike(paint, other))).Concat(free).First();
  }

  /// <summary>
  /// Makes the paints at a table agree. Whoever has one keeps it, whoever comes gets their favorite if it's free, and bots take what is left.
  /// </summary>
  public static void Settle(IReadOnlyList<LobbyPlayerData> seats) {
    ArgumentNullException.ThrowIfNull(seats);
    var taken = new List<byte>(seats.Count);
    foreach (var seat in seats.OrderBy(seat => (seat.IsBot, seat.Paint == 0))) {
      if (seat.Paint is 0 or > COUNT || taken.Any(other => AreAlike(seat.Paint, other))) seat.Paint = Pick(seat.Kit.Paint, taken);
      taken.Add(seat.Paint);
    }
  }

  /// <summary>What an eye makes of a color: distances in there are the ones that people see (OKLab).</summary>
  private static (float L, float A, float B) See(Paint paint) {
    static float Linear(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    var (r, g, b) = (Linear(paint.Red), Linear(paint.Green), Linear(paint.Blue));
    var l = MathF.Cbrt((0.4122214708f * r) + (0.5363325363f * g) + (0.0514459929f * b));
    var m = MathF.Cbrt((0.2119034982f * r) + (0.6806995451f * g) + (0.1073969566f * b));
    var s = MathF.Cbrt((0.0883024619f * r) + (0.2817188376f * g) + (0.6299787005f * b));
    return ((0.2104542553f * l) + (0.7936177850f * m) - (0.0040720468f * s), (1.9779984951f * l) - (2.4285922050f * m) + (0.4505937099f * s),
      (0.0259040371f * l) + (0.7827717662f * m) - (0.8086757660f * s));
  }
}
