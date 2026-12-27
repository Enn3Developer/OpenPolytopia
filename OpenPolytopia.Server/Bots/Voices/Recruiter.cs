namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>The voice that wants more people around.</summary>
internal static class Recruiter {
  /// <summary>Until which turn that comes first, and how many of them are enough for that.</summary>
  private const int HURRY = 10, BAND = 5, SMALL_BAND = 3;
  /// <summary>What it counts against a unit that everybody else is one, too: an army of one kind is easy to beat.</summary>
  private const double SAMENESS = 5.0;
  private static readonly TroopType[] _types = Enum.GetValues<TroopType>();

  /// <summary>Land belongs to whoever gets there first: in the first turns feet count more than fields.</summary>
  public static Outcome? Hurry(BotTurn turn) {
    if (turn.IsBeginner || turn.Game.Turn > HURRY) return null;
    return turn.Units.Count() < Math.Min(turn.Game.OwnedCities(turn.Id) + 1, turn.IsCareful ? BAND : SMALL_BAND) ? Train(turn) : null;
  }

  public static Outcome? Train(BotTurn turn) {
    var (best, most) = (default(Attempt), double.NegativeInfinity);
    foreach (var (_, city) in turn.Cities) {
      if (turn.Game.Troops[city].IsValid()) continue;
      var isFrontline = turn.EnemiesNear(city, 4) > 0;
      foreach (var type in WhoCanJoin(turn, city)) {
        var worth = WorthOf(turn, type, isFrontline);
        if (worth > most) (best, most) = (Attempt.Train(city, type), worth);
      }
    }
    return double.IsNegativeInfinity(most) ? null : turn.Do(best);
  }

  /// <summary>The units that can be trained in a city right now.</summary>
  public static IEnumerable<TroopType> WhoCanJoin(BotTurn turn, Vector2I city) => _types.Where(type =>
    !turn.HasFailed(Attempt.Train(city, type)) && Training.Check(turn.Game, turn.Id, city, type) == GameActionResult.Ok);

  public static double WorthOf(BotTurn turn, TroopType type, bool isFrontline) {
    var unit = turn.Game.Troops[type];
    var worth = (unit.Attack * 2.0) + (unit.Movement * 1.5) + unit.Range + (isFrontline ? 5.0 : 0.0) - (unit.Cost * 0.2);
    if (isFrontline && unit.Defense >= 3f) worth += 2.0;
    if (!isFrontline && unit.Movement >= 2 && turn.Game.Turn <= 6) worth += 3.0;
    var army = turn.Units.Select(entry => entry.Unit.Type).ToList();
    worth -= army.Count(other => other == type) * SAMENESS / Math.Max(3.0, army.Count);
    // Helpers and agents are for armies that already have somebody to help.
    if (unit.Skills.HasSkill(Skill.Heal) || unit.Skills.HasSkill(Skill.Boost) || unit.Skills.HasSkill(Skill.Infiltrate))
      worth += army.Count >= 5 && turn.Feels(0.3) ? 4.0 : -4.0;
    // Swimmers only pay off with a real sea in front of them.
    if (unit.Skills.HasSkill(Skill.Water)) worth -= turn.Game.OwnedCities(turn.Id) >= 2 ? 1.0 : 5.0;
    return worth;
  }
}
