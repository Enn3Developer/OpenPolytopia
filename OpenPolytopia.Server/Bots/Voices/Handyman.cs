namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>The voice that knows what a unit can do right where it is.</summary>
internal static class Handyman {
  /// <summary>How close something worth taking has to be for a bot to bring the water there.</summary>
  private const int SHORE = 4;

  /// <summary>What is always worth doing.</summary>
  public static Outcome? DoChores(BotTurn turn) {
    foreach (var (at, unit) in turn.Units) {
      var step = turn.Act(at, TileActionKind.Promote) ?? turn.Act(at, TileActionKind.ExamineRuin) ?? turn.Act(at, TileActionKind.HarvestStarfish) ??
                 (unit.Type == TroopType.Raft ? FitOut(turn, at) : null);
      if (step != null) return step;
    }
    return null;
  }

  /// <summary>Enemies around call for a warship, open water for eyes.</summary>
  private static Outcome? FitOut(BotTurn turn, Vector2I raft) => turn.EnemiesNear(raft, 4) > 0
    ? turn.Act(raft, TileActionKind.UpgradeRammer) ?? turn.Act(raft, TileActionKind.UpgradeBomber) ?? turn.Act(raft, TileActionKind.UpgradeScout)
    : turn.Act(raft, TileActionKind.UpgradeScout) ?? turn.Act(raft, TileActionKind.UpgradeRammer);

  /// <summary>Skills that take a unit's turn, once there is nothing better to hit.</summary>
  public static Outcome? UseSkills(BotTurn turn) {
    foreach (var (at, unit) in turn.Units) {
      var skills = turn.Game.Troops[unit.Type].Skills;
      foreach (var (skill, action, isUseful) in _skills) {
        if (skills.HasSkill(skill) && isUseful(turn, at) && turn.Act(at, action) is { } step) return step;
      }
    }
    return null;
  }

  private static readonly (Skill Skill, TileActionKind Action, Func<BotTurn, Vector2I, bool> IsUseful)[] _skills = [
    (Skill.Explode, TileActionKind.Explode, (turn, at) => turn.EnemiesNear(at, 1) >= 2),
    (Skill.FreezeArea, TileActionKind.FreezeArea, (turn, at) => turn.EnemiesNear(at, 1) >= 2),
    (Skill.Heal, TileActionKind.HealOthers, (turn, at) => ComradesOf(turn, at).Any(turn.IsWounded)),
    (Skill.Boost, TileActionKind.Swarm, (turn, at) => turn.EnemiesNear(at, 4) > 0 && ComradesOf(turn, at).Any()),
    // The crew is of more use ashore when there is somebody around the corner. Into a village they can sail.
    (Skill.Carry, TileActionKind.Disembark, (turn, at) => turn.Game.NeighborsOf(at).Any(turn.HoldsEnemy))
  ];

  private static IEnumerable<Vector2I> ComradesOf(BotTurn turn, Vector2I at) =>
    turn.Game.NeighborsOf(at).Where(near => TileActions.IsComrade(turn.Game, at, near));

  /// <summary>
  /// What to do with a turn that nobody has a better use for: Aquarion bring the water closer to what they want, and everybody else gets
  /// it out of their land again.
  /// </summary>
  public static Outcome? ShapeLand(BotTurn turn) {
    foreach (var (at, unit) in turn.Units) {
      if (turn.IsWounded(at) || turn.IsPrize(at)) continue;
      var step = turn.Bot.Tribe.LivesInWater() ? BringWater(turn, at, unit)
        : turn.Game.Grid[at].Owner == turn.Id ? turn.Act(at, TileActionKind.Drain) : null;
      if (step != null) return step;
    }
    return null;
  }

  private static Outcome? BringWater(BotTurn turn, Vector2I at, TroopData unit) {
    var game = turn.Game;
    var wanted = game.TilesAround(at, SHORE).Where(near => near != at && (turn.IsPrize(near) || turn.HoldsEnemy(near))).ToList();
    if (wanted.Count == 0) return null;
    var dry = Combat.CheckReady(game, turn.Id, at) != GameActionResult.Ok ? [] : game.TilesAround(at, (int)game.Troops[unit.Type].Range)
      .Where(near => near != at && Combat.CanDrench(game, turn.Id, at, near) && !turn.HasFailed(Attempt.Attack(at, near))).ToList();
    var drench = dry.Count == 0 ? null : turn.Do(Attempt.Attack(at, dry.MinBy(near => wanted.Min(want => MatchExtensions.Distance(near, want)))));
    return drench ?? turn.Act(at, TileActionKind.Flood);
  }
}
