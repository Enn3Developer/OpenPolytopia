namespace OpenPolytopia.Common.Gameplay;

using System;

/// <summary>
/// What everything is worth. Nobody collects points: a score is what a player has right now, and whoever takes a city takes its
/// points along.
/// </summary>
public static class Points {
  /// <summary>A tile that has been turned over.</summary>
  public const int SEEN_TILE = 5;
  /// <summary>A tile inside the borders.</summary>
  public const int OWN_TILE = 20;
  /// <summary>Every star that a unit costs.</summary>
  public const int STAR_OF_UNIT = 5;
  public const int CITY = 100;
  public const int CITY_LEVEL = 50;
  /// <summary>Somebody who has moved into a city since it has grown the last time.</summary>
  public const int PERSON = 5;
  public const int PARK = 250;
  public const int MONUMENT = 400;
  public const int TEMPLE_LEVEL = 100;
  /// <summary>Times how many technologies one has to go through to get there.</summary>
  public const int TECHNOLOGY = 100;

  private const int STARS_OF_THE_BIGGEST = 10;
  private const int MOST_THOUSANDS = 5;

  /// <summary>Stars that a unit is worth. Nobody can buy the biggest ones, so somebody has to give them a price.</summary>
  public static int StarsOf(TroopManager troops, TroopType type) {
    ArgumentNullException.ThrowIfNull(troops);
    return type is TroopType.Giant or TroopType.BabyDragon or TroopType.FireDragon || troops[type].Replaces == TroopType.Giant
      ? STARS_OF_THE_BIGGEST
      : (int)troops[type].Cost;
  }

  /// <summary>Stars for who meets somebody for the first time: the better they are doing, the more there is to learn from them.</summary>
  public static int StarsForMeeting(int score) => 1 + (2 * Math.Clamp((score + 999) / 1000, 1, MOST_THOUSANDS));
}
