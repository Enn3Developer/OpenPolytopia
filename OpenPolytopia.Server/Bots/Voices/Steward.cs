namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>The voice that looks after what a bot has: its cities, and what grows on its land.</summary>
internal static class Steward {
  /// <summary>What it counts against a building that something is under it that somebody could eat.</summary>
  private const double WASTE = 0.15;
  private static readonly BuildingType[] _buildings = Enum.GetValues<BuildingType>();

  public static Outcome? ChooseGift(BotTurn turn) {
    var (game, size) = (turn.Game, turn.Game.Grid.Size);
    var known = (double)turn.Visible.Count / (size * size);
    foreach (var (id, city) in turn.Cities) {
      var level = game.Cities[id].PendingRewardLevel;
      if (level < CityGifts.FIRST_LEVEL) continue;
      var choice = level switch {
        2 when !turn.IsBeginner && known < 0.25 => 1u,
        3 when turn.EnemiesNear(city, 3) == 0 => 1u,
        _ => 0u
      };
      if (turn.Do(Attempt.Gift(city, choice)) is { } step) return step;
    }
    return null;
  }

  /// <summary>Nobody gets more for three coins than a polytaur, and it doesn't even need a city: that comes before anything one could build.</summary>
  public static Outcome? Enchant(BotTurn turn) {
    if (!turn.Bot.Tribe.FeelsMagic()) return null;
    foreach (var index in turn.Visible) {
      if (turn.Game.Grid[index].Owner != turn.Id) continue;
      if (turn.Act(turn.Game.Grid.IndexToGridPosition(index), TileActionKind.EnchantAnimal) is { } step) return step;
    }
    return null;
  }

  public static Outcome? Build(BotTurn turn) {
    if (turn.Forgets("building")) return null;
    var game = turn.Game;
    var (best, most) = (default(Attempt), 0.0);
    foreach (var index in turn.Visible) {
      var tile = game.Grid[index];
      if (tile.Owner != turn.Id || tile.City == 0 || tile.Building != 0 || tile.Kind == TileKind.Village) continue;
      var at = game.Grid.IndexToGridPosition(index);
      foreach (var type in _buildings) {
        // Bots leave roads and bridges to people who know where they are going.
        if (type is BuildingType.Road or BuildingType.Bridge) continue;
        var attempt = Attempt.Build(at, type);
        if (turn.HasFailed(attempt) || Construction.Check(game, turn.Id, at, type) != GameActionResult.Ok) continue;
        var worth = WorthOf(turn, at, type);
        if (worth > most) (best, most) = (attempt, worth);
      }
    }
    return most > 0.0 ? turn.Do(best) : null;
  }

  private static double WorthOf(BotTurn turn, Vector2I at, BuildingType type) {
    var game = turn.Game;
    var building = game.Buildings[type]!;
    var city = game.Cities[(uint)game.Grid[at].City];
    // Fungi start small, but not for long.
    var population = type == BuildingType.Fungi ? Construction.MaxFungiLevel(game, turn.Id) : Construction.PopulationOf(game, at, type);
    var worth = (population / Math.Max(1.0, building.Cost)) + (city.Population + population > city.Level ? 3.0 : 0.0);
    if (building.RequiresResource == ResourceType.None && game.Grid[at].Modifier != 0) worth -= WASTE;
    return type switch {
      _ when building.Wonder != Wonder.None => 100.0 + worth,
      BuildingType.Market => Construction.MarketStars(game, at) * 0.6,
      BuildingType.Sanctuary => Construction.SanctuaryStars(game, at) * 0.6,
      BuildingType.Clathrus => Construction.ClathrusStars(game, turn.Id, at) * 0.6,
      BuildingType.Mycelium => !city.Connected && HasCityNear(turn, at) ? 1.5 : 0.0,
      BuildingType.Atoll => worth + (!city.Connected && HasCityNear(turn, at) ? 1.5 : 0.0),
      BuildingType.IceBank => Economy.IceBankStars(game) * 0.25,
      // There is a fruit on top, for whoever knows how to pick it, and the roots of a mycelium go through.
      BuildingType.Algae when !city.Connected && HasCityNear(turn, at) => 0.8,
      BuildingType.Algae => turn.CanSpare(building.Cost) && game.Unlocks(turn.Id, TechIds.ORGANIZATION) ? 0.12 : 0.0,
      _ when building.IsTemple => turn.CanSpare(building.Cost) ? worth : 0.0,
      BuildingType.Windmill or BuildingType.Sawmill or BuildingType.Forge when population == 0 => 0.0,
      BuildingType.Port or BuildingType.Outpost when game.OwnedCities(turn.Id) >= 2 => worth + 0.4,
      _ => worth
    };
  }

  /// <summary>
  /// Whether the roots of a mycelium, or the currents around an atoll, could find a city of the bot other than the one whose land they are on.
  /// </summary>
  private static bool HasCityNear(BotTurn turn, Vector2I at) =>
    turn.Cities.Any(city => city.Id != (uint)turn.Game.Grid[at].City && MatchExtensions.Distance(at, city.At) <= TradeNetwork.ROOT_REACH);
}
