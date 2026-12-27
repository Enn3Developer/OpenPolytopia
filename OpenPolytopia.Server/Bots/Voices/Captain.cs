namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>The voice that wants to fight, and to have what belongs to the others.</summary>
internal static class Captain {
  /// <summary>How often somebody who isn't that good sees that a city could be taken together.</summary>
  private const double DARE = 0.35;
  /// <summary>How close somebody is who is at the gates.</summary>
  private const int GATES = 1;

  public static Outcome? Capture(BotTurn turn) {
    foreach (var (at, _) in turn.Units) {
      if (turn.Game.IsFresh(at) && turn.IsPrize(at) && turn.Do(Attempt.Capture(at)) is { } step) return step;
    }
    return null;
  }

  // One against one ------------------------------------------------------------------------------------------------------------

  /// <summary>The best fight that there is, if it's worth it.</summary>
  public static Outcome? Attack(BotTurn turn) {
    var enough = -turn.Nature.Nerve;
    var (best, most) = (default(Attempt), enough);
    foreach (var (from, _) in turn.Units) {
      // Whoever isn't that good forgets about some of their units.
      if (turn.Slip > 0.0 && !turn.ThinksOf($"attack:{from}", 1.0 - turn.Slip)) continue;
      foreach (var target in Combat.TargetsOf(turn.Game, turn.Id, from)) {
        var attempt = Attempt.Attack(from, target);
        if (!turn.Sees(target) || turn.HasFailed(attempt) || Guard.LeavesOpen(turn, from, target)) continue;
        var worth = WorthOf(turn, from, target);
        if (worth > most) (best, most) = (attempt, worth);
      }
    }
    return most > enough ? turn.Do(best) : null;
  }

  /// <summary>What a fight is worth: what the other one loses, less what one loses oneself.</summary>
  public static double WorthOf(BotTurn turn, Vector2I from, Vector2I target) {
    var game = turn.Game;
    var skills = game.Troops[game.Troops[from].Type].Skills;
    if (skills.HasSkill(Skill.Infiltrate)) {
      var revolt = Combat.ForecastRevolt(game, target);
      return 10.0 + (revolt.Rebels * 2.0) + revolt.Stars;
    }

    var defender = game.Troops[target];
    var unit = game.Troops[defender.Type];
    var forecast = Combat.Forecast(game, from, target);
    if (forecast.Converts) return 12.0 + unit.Cost;
    var worth = (double)Math.Min(forecast.Damage, defender.Hp);
    worth -= Math.Min(forecast.Retaliation, game.Troops[from].Hp) * (forecast.Dies ? 2.5 : 1.0);
    if (forecast.Freezes && !game.GetTroopStatus(target).HasFlag(TroopStatusFlags.Frozen)) worth += 3.0 + unit.Attack;
    if (forecast.Poisons) worth += 1.0;
    if (forecast.Kills) {
      worth += turn.IsCareful ? 20.0 : 12.0;
      if (skills.HasSkill(Skill.Persist)) worth += 15.0;
    }
    if (skills.HasSkill(Skill.Splash)) worth += turn.EnemiesNear(target, 1) * 2.0;
    // Whoever is at the gates comes first.
    if (turn.IsCareful && turn.Cities.Any(city => MatchExtensions.Distance(target, city.At) <= GATES)) worth += 5.0;
    return worth;
  }

  /// <summary>Whether a unit takes the ground of the enemy that it beats.</summary>
  public static bool MovesIn(BotTurn turn, Vector2I from, Vector2I target, CombatForecast forecast) {
    var (game, type) = (turn.Game, turn.Game.Troops[from].Type);
    return forecast.Kills && game.Troops[type].Range == 1 && (game.CanStand(turn.Id, type, target) || game.EmbarksAt(turn.Id, type, target));
  }

  // All together ---------------------------------------------------------------------------------------------------------------

  /// <summary>Cities fall when everybody goes for them together.</summary>
  public static Outcome? Storm(BotTurn turn) {
    foreach (var index in turn.Game.Cities.Cities) {
      var city = turn.Game.Grid.IndexToGridPosition(index);
      if (!turn.IsPrize(city) || !turn.HoldsEnemy(city)) continue;
      if (!turn.IsCareful && !turn.ThinksOf($"storm:{city}", DARE)) continue;
      if (GoFor(turn, city, isAllOrNothing: true) is { } step) return step;
    }
    return null;
  }

  /// <summary>
  /// Goes for the enemy in a city. When the units around are enough they do it together, the archers first and whoever moves in
  /// last; when they aren't, they can still make sure that it doesn't come for free.
  /// </summary>
  public static Outcome? GoFor(BotTurn turn, Vector2I city, bool isAllOrNothing) {
    var blows = BlowsOn(turn, city);
    var last = blows.Where(b => b.Settles).ToList();
    var isEnough = last.Count > 0 || blows.Sum(b => b.Forecast.Damage) >= turn.Game.Troops[city].Hp;
    if (isAllOrNothing && !isEnough) return null;
    var next = last.Count > 0
      ? last.MaxBy(b => (b.MovesIn ? 2 : 0) + (b.IsNear ? 1 : 0))
      : blows.Where(b => isEnough || (b.IsNear && WorthOf(turn, b.From, city) > -turn.Nature.Nerve))
        .OrderBy(b => b.Forecast.Retaliation).ThenByDescending(b => b.Forecast.Damage).FirstOrDefault();
    return next == default ? null : turn.Do(next.IsNear ? Attempt.Attack(next.From, city) : Attempt.Move(next.From, next.At));
  }

  /// <summary>What a unit can do to an enemy, from where it is or after a few steps.</summary>
  private readonly record struct Blow(Vector2I From, Vector2I At, CombatForecast Forecast, bool MovesIn) {
    /// <summary>Whether the enemy won't give any orders on its next turn.</summary>
    public bool Settles => Forecast.Kills || Forecast.Converts || Forecast.Freezes;
    public bool IsNear => From == At;
  }

  /// <summary>Everybody who can hit the enemy in a city this turn, and live.</summary>
  private static List<Blow> BlowsOn(BotTurn turn, Vector2I city) {
    List<Blow> blows = [];
    foreach (var (from, _) in turn.Units) {
      if (HasBetterToDo(turn, from, city) || turn.HasFailed(Attempt.Attack(from, city))) continue;
      if (FindStand(turn, from, city) is not { } at) continue;
      var forecast = Combat.Forecast(turn.Game, from, city, MatchExtensions.Distance(at, city));
      var blow = new Blow(from, at, forecast, MovesIn(turn, from, city, forecast));
      // The others need their guards too.
      var isMissed = (blow.MovesIn || !blow.IsNear) && Guard.IsGuarding(turn, from) && !Guard.CanReplace(turn, from);
      if (!forecast.Dies && !isMissed && (forecast.Damage > 0 || blow.Settles)) blows.Add(blow);
    }
    return blows;
  }

  /// <summary>Whether a unit is about to take a city, and shouldn't be called away for another one. For the capital it should.</summary>
  public static bool HasBetterToDo(BotTurn turn, Vector2I from, Vector2I city) =>
    turn.IsPrize(from) && turn.Game.IsFresh(from) && turn.Game.CityAt(city) is not { Capital: true };

  /// <summary>Where a unit would hit an enemy from: right here, or the best place that it can get to first.</summary>
  private static Vector2I? FindStand(BotTurn turn, Vector2I from, Vector2I target) {
    var (game, unit) = (turn.Game, turn.Game.Troops[turn.Game.Troops[from].Type]);
    if (Combat.Check(game, turn.Id, from, target) == GameActionResult.Ok) return from;
    if (!unit.Skills.HasSkill(Skill.Dash) || Combat.CheckReady(game, turn.Id, from) != GameActionResult.Ok ||
        MatchExtensions.Distance(from, target) > Lookout.StridesOf(game, from) + (int)unit.Range)
      return null;
    var stands = game.ReachableTiles(turn.Id, from).Where(to => MatchExtensions.Distance(to, target) <= (int)unit.Range &&
      !turn.HasFailed(Attempt.Move(from, to)) && ArrivesReady(turn, game.Troops[from].Type, to)).ToList();
    return stands.Count == 0 ? null : stands.MaxBy(to => (MatchExtensions.Distance(to, target) * 2) - turn.EnemiesNear(to, 1));
  }

  /// <summary>Whether a unit can still fight when it gets to a tile: going aboard, ashore or off the ice takes a whole turn.</summary>
  private static bool ArrivesReady(BotTurn turn, TroopType type, Vector2I to) {
    var (skills, isWater) = (turn.Game.Troops[type].Skills, TroopMovement.IsWater(turn.Game.Grid[to]));
    if (skills.HasSkill(Skill.Carry)) return isWater;
    if (skills.HasSkill(Skill.Skate)) return isWater && turn.Game.GetOverlay(to) == TileOverlay.Ice;
    return !turn.Game.EmbarksAt(turn.Id, type, to);
  }
}
