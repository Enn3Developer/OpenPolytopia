namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>The voice that knows where everybody should go.</summary>
internal static class Pathfinder {
  /// <summary>What a wound and a death weigh against the rest, and a fight that can be picked right away.</summary>
  private const double RISK = 0.5, DOOM = 0.5, STRIKE = 1.2;
  /// <summary>Nobody gets up for less than this.</summary>
  private const double WORTH_IT = 0.1;

  public static Outcome? Walk(BotTurn turn) {
    var game = turn.Game;
    var (best, most) = (default(Attempt), WORTH_IT);
    foreach (var (from, troop) in turn.Units) {
      if (!game.CanStillMove(from) || IsNeededHere(turn, from, troop)) continue;
      var unit = game.Troops[troop.Type];
      var duels = DuelsOf(turn, from);
      var here = turn.Sights.WorthOf(from, unit) - RiskAt(turn, duels, from, from, false);
      foreach (var to in game.ReachableTiles(turn.Id, from)) {
        var attempt = Attempt.Move(from, to);
        if (turn.HasFailed(attempt)) continue;
        var gain = turn.Sights.WorthOf(to, unit) - RiskAt(turn, duels, from, to, !troop.Attacked) - here;
        if (gain > most) (best, most) = (attempt, gain);
      }
    }
    return most > WORTH_IT ? turn.Do(best) : null;
  }

  /// <summary>
  /// Whether a unit stays: to take what it stands on next turn, to open a ruin, to get back on its feet, or because somebody would walk in.
  /// </summary>
  private static bool IsNeededHere(BotTurn turn, Vector2I at, TroopData unit) =>
    turn.IsPrize(at) ||
    (!unit.Attacked && (turn.Game.Grid[at].Ruin || (turn.IsWounded(at) && turn.EnemiesNear(at, 2) == 0))) ||
    (Guard.IsGuarding(turn, at) && !Guard.CanReplace(turn, at));

  /// <summary>What a unit and an enemy can do to each other as they are now, and from how far away.</summary>
  private readonly record struct Duel(Vector2I Enemy, int Reach, double Gain, double Blow);

  private static List<Duel> DuelsOf(BotTurn turn, Vector2I from) {
    if (!turn.IsCareful) return [];
    var game = turn.Game;
    List<Duel> duels = [];
    foreach (var enemy in turn.Sights.Enemies) {
      var type = game.Troops[game.Troops[enemy].Type];
      var reach = (int)type.Range + (type.Skills.HasSkill(Skill.Dash) ? (int)type.Movement : 0);
      var blow = Combat.Forecast(game, enemy, from, Math.Max(1, (int)type.Range)).Damage;
      duels.Add(new Duel(enemy, reach, Captain.WorthOf(turn, from, enemy), blow));
    }
    return duels;
  }

  /// <summary>
  /// How bad it is to stand somewhere: whatever can get there hits, and a unit that would not come out of it alive has to be
  /// there for a good reason. The best fight that it could pick from there is one.
  /// </summary>
  private static double RiskAt(BotTurn turn, List<Duel> duels, Vector2I from, Vector2I to, bool canStrike) {
    if (duels.Count == 0) return 0.0;
    var troop = turn.Game.Troops[from];
    var type = turn.Game.Troops[troop.Type];
    var worth = 2.0 + type.Cost;
    var (blows, gain) = (0.0, 0.0);
    foreach (var duel in duels) {
      var distance = MatchExtensions.Distance(to, duel.Enemy);
      if (distance <= duel.Reach) blows += duel.Blow;
      if (canStrike && distance <= (int)type.Range && type.Skills.HasSkill(Skill.Dash)) gain = Math.Max(gain, duel.Gain);
    }
    var share = blows / Math.Max(1.0, troop.Hp);
    return (worth * Math.Min(share, 1.0) * RISK) + (share >= 1.0 ? worth * DOOM : 0.0) - (gain * STRIKE);
  }
}
