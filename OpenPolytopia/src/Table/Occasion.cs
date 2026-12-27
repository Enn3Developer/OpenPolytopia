namespace OpenPolytopia;

using System;

/// <summary>The days of the year for which the table is dressed.</summary>
[Flags]
internal enum Occasion {
  None = 0,
  Winter = 1,
  /// <summary>It comes on top of the winter.</summary>
  NewYear = 2,
  Halloween = 4,
  Spring = 8,
}

internal static class Occasions {
  /// <summary>The day before which nobody touches the presents.</summary>
  private const int OPENING_DAY = 25;
  /// <summary>One more present comes every four days, and on the eve they are all there.</summary>
  private const int FIRST_DAY = 8, DAYS_FOR_ONE = 4, ALL_PRESENTS = 5;

  public static Occasion On(DateTime day) => (day.Month, day.Day) switch {
    (12, 31) or (1, 1) => Occasion.Winter | Occasion.NewYear,
    (12, >= FIRST_DAY) or (1, <= 6) => Occasion.Winter,
    (10, >= 24) or (11, <= 2) => Occasion.Halloween,
    (3, >= 20) or (4, _) => Occasion.Spring,
    _ => Occasion.None,
  };

  /// <summary>How many presents there are under the fir.</summary>
  public static int Presents(DateTime day) =>
    !On(day).HasFlag(Occasion.Winter) ? 0 : day.Month == 1 ? ALL_PRESENTS : Math.Min(ALL_PRESENTS, 1 + ((day.Day - FIRST_DAY) / DAYS_FOR_ONE));

  /// <summary>Whether it's time to see what is in them.</summary>
  public static bool CanOpenPresents(DateTime day) => On(day).HasFlag(Occasion.Winter) && (day.Month == 1 || day.Day >= OPENING_DAY);
}
