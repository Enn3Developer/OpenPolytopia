namespace OpenPolytopia.Common;

using System;

/// <summary>
/// What a table can agree on before a match. None of them only changes a number: something happens on the board that doesn't happen by the book. The
/// numbers are saved with the matches: new ones go to the end.
/// </summary>
[Flags]
public enum HouseRules : uint {
  None = 0,
  /// <summary>Every blow is rolled: a one misses, and a six hits twice as hard.</summary>
  RollForIt = 1,
  /// <summary>Whoever falls goes off, and hurts everybody around, friends too.</summary>
  Fireworks = 2,
  /// <summary>Whoever is beaten changes sides instead of leaving the board.</summary>
  FindersKeepers = 4,
  /// <summary>Every few rounds a parcel falls on the board, for whoever gets there first.</summary>
  SpecialDelivery = 8,
  /// <summary>Everybody begins with a super unit.</summary>
  BigBrother = 16,
  /// <summary>Whoever loses the capital is out, whatever else they have.</summary>
  Checkmate = 32,
}

public static class House {
  public const HouseRules ALL = HouseRules.RollForIt | HouseRules.Fireworks | HouseRules.FindersKeepers | HouseRules.SpecialDelivery | HouseRules.BigBrother | HouseRules.Checkmate;
  /// <summary>What it says on the die when a blow goes wide, and when it couldn't be better.</summary>
  public const int MISS = 1, BULLSEYE = 6;
  /// <summary>The health that a piece costs everybody next to it when it goes off.</summary>
  public const uint BANG = 4;
  /// <summary>Every how many rounds the post comes.</summary>
  public const uint POST = 3;

  public static bool Has(this HouseRules rules, HouseRules one) => (rules & one) != 0;
  public static bool IsValid(this HouseRules rules) => (rules & ~ALL) == 0;
}
