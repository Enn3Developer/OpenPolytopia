namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>The voice that keeps the cities that a bot has. A city without anybody in it is a city for anybody.</summary>
internal static class Guard {
  /// <summary>What a guard that falls counts against one that doesn't.</summary>
  private const double FALLS = 100.0;
  /// <summary>What it's worth to have somebody sturdy inside, next to what they leave behind to get there.</summary>
  private const double STURDY = 2.0;
  /// <summary>How close an enemy has to be to a city for it to call for help.</summary>
  private const int NEARBY = 3;

  /// <summary>First things first: whoever stands in a city has to go, and no city is left to whoever comes by.</summary>
  public static Outcome? Defend(BotTurn turn) {
    var cities = CitiesToKeep(turn);
    foreach (var city in cities) {
      // Whoever stands in a city takes it on their next turn.
      if (turn.HoldsEnemy(city) && Captain.GoFor(turn, city, isAllOrNothing: false) is { } step) return step;
    }
    var open = cities.Where(city => !turn.Game.Troops[city].IsValid() && turn.Lookout.ComersTo(city).Count > 0).ToList();
    for (var i = 0; i < open.Count; i++) {
      if ((TrainOne(turn, open[i], citiesLeft: open.Count - i - 1) ?? CallOne(turn, open[i])) is { } step) return step;
    }
    if (!turn.IsCareful) return null;
    foreach (var city in cities) {
      if (GoOut(turn, city) is { } step) return step;
    }
    return null;
  }

  // Which cities ---------------------------------------------------------------------------------------------------------------

  /// <summary>The bot's cities, the ones that it would miss the most first.</summary>
  private static List<Vector2I> CitiesToKeep(BotTurn turn) => [
    .. turn.Cities.Where(city => IsKept(turn, city.Id))
      .OrderByDescending(city => turn.Game.Cities[city.Id].Capital).ThenByDescending(city => turn.Game.Cities[city.Id].Level)
      .Select(city => city.At)
  ];

  /// <summary>Everybody thinks of their capital, but beginners may forget about a village that they have taken.</summary>
  private static bool IsKept(BotTurn turn, uint city) =>
    !turn.IsBeginner || turn.Game.Cities[city].Capital || turn.ThinksOf($"keep:{city}", 1.0 - turn.Slip);

  /// <summary>
  /// Cities that can't help themselves when somebody comes: either they are already inside, or there is no room for one more
  /// unit. Where there is, a new guard is quicker than whoever is far away.
  /// </summary>
  public static List<Vector2I> CitiesInNeed(BotTurn turn) => [
    .. CitiesToKeep(turn).Where(city => turn.HoldsEnemy(city) ||
      (!turn.Game.Troops[city].IsValid() && !HasRoom(turn, city) && turn.EnemiesNear(city, NEARBY) > 0))
  ];

  private static bool HasRoom(BotTurn turn, Vector2I at) => turn.Game.CityAt(at) is { } city && city.Troops < Training.CapacityOf(city);

  /// <summary>Whether a unit is all that keeps an enemy from walking into the city where it is.</summary>
  public static bool IsGuarding(BotTurn turn, Vector2I at) => turn.Game.CityAt(at) is { } city && city.Owner == turn.Id &&
    IsKept(turn, (uint)turn.Game.Grid[at].City) && turn.Lookout.ComersTo(at).Count > 0;

  /// <summary>Whether a new unit could take the place of the one that leaves a city, in the same turn.</summary>
  public static bool CanReplace(BotTurn turn, Vector2I at) => HasRoom(turn, at) &&
    turn.Bot.Stars >= (int)turn.Game.Troops[turn.Game.Troops.VariantFor(turn.Bot.Tribe, TroopType.Warrior)].Cost;

  /// <summary>Whether an attack would leave a city to the others: whoever wins next to the gates goes out after the enemy.</summary>
  public static bool LeavesOpen(BotTurn turn, Vector2I from, Vector2I target) {
    if (!IsGuarding(turn, from) || CanReplace(turn, from)) return false;
    var forecast = Combat.Forecast(turn.Game, from, target);
    return forecast.Dies || (Captain.MovesIn(turn, from, target, forecast) && turn.Lookout.IsOpenAfter(from, target));
  }

  // Who does it ----------------------------------------------------------------------------------------------------------------

  /// <summary>Trains the best guard for a city that can be paid for, and keeps something for the cities that come after it.</summary>
  private static Outcome? TrainOne(BotTurn turn, Vector2I city, int citiesLeft) {
    int CostOf(TroopType type) => (int)turn.Game.Troops[type].Cost;
    var recruits = Recruiter.WhoCanJoin(turn, city).ToList();
    if (recruits.Count == 0) return null;
    var cheapest = recruits.Min(CostOf);
    var purse = Math.Max(cheapest, turn.Bot.Stars - (citiesLeft * cheapest));
    return turn.Do(Attempt.Train(city, recruits.Where(type => CostOf(type) <= purse).MaxBy(type => WorthOf(turn, city, type))));
  }

  /// <summary>Whoever lives through what is coming will do; among those, the one that is of more use afterwards.</summary>
  private static double WorthOf(BotTurn turn, Vector2I city, TroopType type) {
    var (game, unit) = (turn.Game, turn.Game.Troops[type]);
    var shelter = !unit.Skills.HasSkill(Skill.Fortify) ? 1f : game.CityAt(city) is { Wall: true } ? Combat.WALL_BONUS : Combat.TERRAIN_BONUS;
    var blows = turn.Lookout.ComersTo(city).Sum(enemy => DamageCalculator.ComputeRangedDamage(Combat.AttackOf(game, enemy),
      game.Troops[enemy].Hp, game.MaxHpAt(enemy), unit.Defense, unit.MaxHp, unit.MaxHp, shelter));
    return Recruiter.WorthOf(turn, type, isFrontline: true) - (blows < unit.MaxHp ? 0.0 : FALLS * blows / unit.MaxHp);
  }

  /// <summary>Without coins, or without room for one more, somebody has to come back: whoever is missed the least.</summary>
  private static Outcome? CallOne(BotTurn turn, Vector2I city) {
    var game = turn.Game;
    var isCapital = game.CityAt(city) is { Capital: true };
    var (best, most) = (default(Attempt), double.NegativeInfinity);
    foreach (var (from, troop) in turn.Units) {
      var attempt = Attempt.Move(from, city);
      if (!game.CanStillMove(from) || Captain.HasBetterToDo(turn, from, city) || turn.HasFailed(attempt)) continue;
      if (!game.ReachableTiles(turn.Id, from).Contains(city)) continue;
      // Nobody opens a door to close another one, unless it's the one of the capital.
      if (IsGuarding(turn, from) && !isCapital && !CanReplace(turn, from)) continue;
      var unit = game.Troops[troop.Type];
      var worth = (SturdinessOf(unit, troop.Hp) * STURDY) - turn.Sights.WorthOf(from, unit);
      if (worth > most) (best, most) = (attempt, worth);
    }
    return double.IsNegativeInfinity(most) ? null : turn.Do(best);
  }

  /// <summary>How long somebody holds out inside a city; a warrior in good health is worth 3.</summary>
  private static double SturdinessOf(Troop unit, uint hp) => hp * unit.Defense * (unit.Skills.HasSkill(Skill.Fortify) ? Combat.TERRAIN_BONUS : 1.0) / 10.0;

  /// <summary>While there are coins for a new guard, the old one can go out and beat whoever is in front of the gates.</summary>
  private static Outcome? GoOut(BotTurn turn, Vector2I city) {
    if (!IsGuarding(turn, city)) return null;
    var prey = Combat.TargetsOf(turn.Game, turn.Id, city)
      .Where(target => !turn.HasFailed(Attempt.Attack(city, target)) && Combat.Forecast(turn.Game, city, target).Kills)
      .Where(target => !LeavesOpen(turn, city, target)).ToList();
    return prey.Count == 0 ? null : turn.Do(Attempt.Attack(city, prey.MaxBy(target => Captain.WorthOf(turn, city, target))));
  }
}
