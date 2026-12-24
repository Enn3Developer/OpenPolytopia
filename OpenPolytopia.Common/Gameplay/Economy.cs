namespace OpenPolytopia.Common.Gameplay;

using System;
using Godot;

/// <summary>Where a player's stars come from every turn.</summary>
public readonly record struct IncomeBreakdown(int Cities, int Markets, int Sanctuaries, int IceBank, int Diplomacy,
  int Bonus, int LostToSieges) {
  public int Total => Cities + Markets + Sanctuaries + IceBank + Diplomacy + Bonus;
}

/// <summary>Stars earned every turn.</summary>
public static class Economy {
  private const int CRAZY_BONUS = 2;
  private const int MAX_MARKET_STARS = 8;
  /// <summary>An ice bank has a level for this many frozen tiles, all over the world and whoever froze them.</summary>
  public const int TILES_PER_ICE_LEVEL = 20;
  private const int STARS_PER_ICE_LEVEL = 2;
  private const int MAX_ICE_LEVEL = 30;
  private const int FIRST_EMBASSY = 4;
  private const int NEXT_EMBASSY = 2;

  public static int Income(IMatch match, int playerId) => Breakdown(match, playerId).Total;

  public static IncomeBreakdown Breakdown(IMatch match, int playerId) {
    if (match.ProgressOf(playerId) is not { } player) return default;
    var (cities, lost, hasCapital) = (0, 0, false);
    foreach (var cityId in match.CityIdsOf(playerId)) {
      if (match.FindCity(cityId) is not { } city) continue;
      hasCapital |= city.Capital;
      if (match.IsBesieged(cityId)) lost += city.Stars;
      else cities += city.Stars;
    }

    var (markets, sanctuaries, hasIceBank, ice) = (0, 0, false, 0);
    var cells = match.Grid.Size * match.Grid.Size;
    for (var index = 0u; index < cells; index++) {
      var position = match.Grid.IndexToGridPosition(index);
      if (Construction.IsFrozen(match, position)) ice++;
      var tile = match.Grid[index];
      if (tile.Owner != playerId || tile.Building == 0) continue;
      hasIceBank |= Construction.IsIceBank(tile);
      var stars = Construction.StarsAt(match, position);
      if (stars == 0) continue;
      if (match.IsBesieged((uint)tile.City)) lost += stars;
      else if (Construction.TypeAt(match, position) == BuildingType.Sanctuary) sanctuaries += stars;
      else markets += stars;
    }

    return new IncomeBreakdown(cities, markets, sanctuaries,
      hasIceBank ? IceBankStars(ice) : 0,
      player.DiplomacyIncome, player.HasCrazyBonus && hasCapital ? CRAZY_BONUS : 0, lost);
  }

  /// <summary>Stars a single city brings in: its own, plus the markets and sanctuaries on its land.</summary>
  public static int YieldOf(IMatch match, uint cityId) {
    if (match.FindCity(cityId) is not { } city) return 0;
    var stars = city.Stars;
    var cells = match.Grid.Size * match.Grid.Size;
    for (var index = 0u; index < cells; index++) {
      var tile = match.Grid[index];
      if (tile.City == (int)cityId && tile.Owner == city.Owner && tile.Building != 0)
        stars += Construction.StarsAt(match, match.Grid.IndexToGridPosition(index));
    }
    return stars;
  }

  /// <summary>What somebody pays for another embassy: every one that they have already makes the next one dearer.</summary>
  /// <param name="embassies">How many they have.</param>
  public static int EmbassyCost(int embassies) => FIRST_EMBASSY + (NEXT_EMBASSY * embassies);

  /// <summary>What an ice bank gives every turn, wherever it is.</summary>
  public static int IceBankStars(IMatch match) {
    var ice = 0;
    for (var index = 0u; index < match.Grid.Size * match.Grid.Size; index++) {
      if (Construction.IsFrozen(match, match.Grid.IndexToGridPosition(index))) ice++;
    }
    return IceBankStars(ice);
  }

  private static int IceBankStars(int frozen) => Math.Min(frozen / TILES_PER_ICE_LEVEL, MAX_ICE_LEVEL) * STARS_PER_ICE_LEVEL;

  internal static int ClampMarket(int stars) => Math.Min(stars, MAX_MARKET_STARS);
}
