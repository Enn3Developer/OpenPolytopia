namespace OpenPolytopia.Common;

using System;

/// <summary>
/// Small changes to the rules that a table can agree on. Without them everything goes the way it always does. The numbers are saved with the
/// matches: new ones go to the end.
/// </summary>
[Flags]
public enum HouseRules : uint {
  None = 0,
  /// <summary>Everybody starts with some more coins.</summary>
  FullPockets = 1,
  /// <summary>Everybody can see what the others know.</summary>
  OpenBooks = 2,
  /// <summary>Nobody attacks anybody in the first turns.</summary>
  SlowMorning = 4,
  /// <summary>There are twice as many ruins.</summary>
  TreasureHunt = 8,
  /// <summary>Technologies cost a third less, as if everybody had studied Philosophy.</summary>
  CheapLessons = 16,
  /// <summary>Whoever loses the capital is out, whatever else they have.</summary>
  CrownJewels = 32,
}

public static class House {
  public const HouseRules ALL = HouseRules.FullPockets | HouseRules.OpenBooks | HouseRules.SlowMorning | HouseRules.TreasureHunt | HouseRules.CheapLessons | HouseRules.CrownJewels;
  /// <summary>Coins on top of what every tribe brings along.</summary>
  public const int POCKET_MONEY = 10;
  /// <summary>The last turn in which everybody has to behave.</summary>
  public const uint MORNING = 5;

  public static bool Has(this HouseRules rules, HouseRules one) => (rules & one) != 0;
  public static bool IsValid(this HouseRules rules) => (rules & ~ALL) == 0;
}
