namespace OpenPolytopia;

using Common;
using Common.Gameplay;

/// <summary>What a city offers when it has grown: two gifts for every level, and it takes one of them.</summary>
internal static class GiftWords {
  /// <param name="level">How far the city has got. From level 5 on the gifts are always the same.</param>
  /// <param name="choice">0 for the first gift, 1 for the second one.</param>
  /// <param name="giant">The biggest unit of whoever owns the city.</param>
  /// <returns>What is written on the gift.</returns>
  public static (string Name, string Meaning) Of(uint level, uint choice, TroopType giant) => (level, choice) switch {
    (2, 0) => ("Workshop", "+1 coin per turn"),
    (2, _) => ("Explorer", "Clears the nearby fog"),
    (3, 0) => ("City Wall", $"{Combat.WALL_BONUS}× defense with Fortify"),
    (3, _) => ("Resources", $"+{CityGifts.COINS} coins right away"),
    (4, 0) => ("Border Growth", $"Pushes borders to {(2 * CityGifts.BORDERS) + 1}×{(2 * CityGifts.BORDERS) + 1}"),
    (4, _) => ("New People", $"+{CityGifts.PEOPLE} people right away"),
    (_, 0) => ("Super Unit", $"A {UnitWords.NameOf(giant)} joins you"),
    _ => ("Park", $"+1 coin per turn, +{Points.PARK} points"),
  };
}
