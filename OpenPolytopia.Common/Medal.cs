namespace OpenPolytopia.Common;

/// <summary>What can hang on somebody's shelf. The numbers are in every database: new ones go at the end.</summary>
public enum Medal : byte {
  // For everybody, sooner or later
  OutOfTheBox, BeginnersLuck, CapitalGains, MonumentalEgo, NoHardFeelings,
  // These take some work
  ChoppingBoard, FriendsInHighPlaces, NoTileUnturned, TechTreeHugger, HomeByDinner, NotAScratch, NobodyGotHurt, BackToTheDrawingBoard,
  // And these some time
  SaturdayKnight, SevenDayItch, PartOfTheFurniture, IdentityCrisis,
  // Nobody knows about them until it happens
  WoodenSpoon, Quack, NiceRoundNumber,
}

/// <summary>How much is enough. The hints on the shelf say the same numbers in words.</summary>
public static class MedalRules {
  /// <summary>A match that ends before this turn never really began: it doesn't count for the Elo either.</summary>
  public const uint SHORTEST_MATCH = 4;
  public const uint MANY_KILLS = 30;
  public const uint MANY_GIANTS = 5;
  /// <summary>Turns to conquer everybody and still be home in time.</summary>
  public const uint DINNER_TURN = 15;
  /// <summary>Without a war there is nothing special about losing nobody.</summary>
  public const uint A_REAL_WAR = 5;
  /// <summary>Turns that make being peaceful difficult.</summary>
  public const uint LONG_PEACE = 15;
  public const uint DAYS_IN_A_ROW = 7;
  public const uint MANY_MATCHES = 50;
  /// <summary>Players that it takes for the last place to mean something.</summary>
  public const int A_CROWD = 4;
  public const int MANY_DUCKS = 10;
  public const int ROUND = 500;

  /// <summary>Whether nobody has to know that it exists, until somebody earns it.</summary>
  public static bool IsSecret(Medal medal) => medal is Medal.WoodenSpoon or Medal.Quack or Medal.NiceRoundNumber;
}
