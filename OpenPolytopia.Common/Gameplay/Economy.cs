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
  private const int ICE_PER_STEP = 5;
  private const int STARS_PER_ICE_STEP = 2;
  private const int MAX_ICE_BANK_STARS = 30;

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
      if (match.GetOverlay(position) == TileOverlay.Ice) ice++;
      var tile = match.Grid[index];
      if (tile.Owner != playerId || tile.Building == 0) continue;
      hasIceBank |= Construction.IsIceBank(tile);
      var stars = Construction.StarsAt(match, position);
      if (stars == 0) continue;
      if (match.IsBesieged((uint)tile.City)) lost += stars;
      else if (Construction.IsMarket(tile) || Construction.IsClathrus(tile)) markets += stars;
      else sanctuaries += stars;
    }

    return new IncomeBreakdown(cities, markets, sanctuaries,
      hasIceBank ? Math.Min(ice / ICE_PER_STEP * STARS_PER_ICE_STEP, MAX_ICE_BANK_STARS) : 0,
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

  internal static int ClampMarket(int stars) => Math.Min(stars, MAX_MARKET_STARS);
}
