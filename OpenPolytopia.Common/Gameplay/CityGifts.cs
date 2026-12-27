namespace OpenPolytopia.Common.Gameplay;

/// <summary>What a city gives to its people when it reaches a level: one of two things, and they choose.</summary>
public static class CityGifts {
  /// <summary>A brand new city has nothing to give yet.</summary>
  public const int FIRST_LEVEL = 2;
  /// <summary>From here on it's always the same: a super unit or a park.</summary>
  public const int LAST_LEVEL = 5;

  public const int COINS = 5;
  public const uint PEOPLE = 3;
  /// <summary>How many tiles away from the city its borders are once they have grown.</summary>
  public const int BORDERS = 2;
}
