namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>
/// What happens if the selected unit goes for a tile; <c>Imagined</c> when it can't right now, and it is only good to know, and
/// <c>Drenches</c> when there is nobody there and only the ground gets wet.
/// </summary>
public readonly record struct AttackTargetInfo(
  Vector2I Position, uint ExpectedDamage, uint RetaliationDamage, bool KillsTarget, bool KillsAttacker, bool Converts = false, bool Imagined = false, bool Drenches = false) {
  internal static AttackTargetInfo Of(Vector2I target, CombatForecast forecast, bool isImagined = false) =>
    new(target, forecast.Damage, forecast.Retaliation, forecast.Kills, forecast.Dies, forecast.Converts, isImagined);
}

/// <summary>What an enemy could do in its next turn: where it could go, and who it could hit.</summary>
public sealed record Threat(HashSet<Vector2I> Reach, List<Vector2I> Targets);

/// <summary>What would happen, as far as the player can tell: how fights end, and what the others could do next.</summary>
public static class Foresight {
  private static Troop? StatsAt(this ClientGameState state, Vector2I pos) => state.IsInside(pos) && state.Troops[pos] is var troop && troop.IsValid() ? state.Troops[troop.Type] : null;
  /// <summary>Whether a unit fights at all.</summary>
  private static bool Fights(this Troop stats) => stats.Range > 0 && (stats.Attack > 0f || stats.Skills.HasSkill(Skill.Convert));

  public static List<AttackTargetInfo> GetAttackableTargets(this ClientGameState state, Vector2I from) {
    if (!state.IsMyTurn || state.StatsAt(from) is not { } stats) return [];
    var me = (int)state.MyPlayerId;
    // Whoever slips into a city doesn't come back.
    var targets = Combat.TargetsOf(state, me, from).Where(state.IsTileExplored).Select(target =>
      stats.Skills.HasSkill(Skill.Infiltrate) ? new AttackTargetInfo(target, 0u, 0u, false, true) : AttackTargetInfo.Of(target, Combat.Forecast(state, from, target)));
    // Land that somebody could flood from where they are.
    var ground = !stats.Skills.HasSkill(Skill.Drench) || Combat.CheckReady(state, me, from) != GameActionResult.Ok ? []
      : state.TilesAround(from, (int)stats.Range).Where(tile => Combat.CanDrench(state, me, from, tile) && Combat.Check(state, me, from, tile) == GameActionResult.Ok);
    return [.. ground.Select(tile => new AttackTargetInfo(tile, 0u, 0u, false, false, Drenches: true)), .. targets];
  }

  /// <summary>
  /// How a fight between any two units would end if the first one attacked right now, from as close as it needs to be: it
  /// doesn't matter whose turn it is. Null when the two would never fight.
  /// </summary>
  public static AttackTargetInfo? ImagineDuel(this ClientGameState state, Vector2I from, Vector2I target) {
    if (from == target || !state.IsTileExplored(from) || !state.IsTileExplored(target) || state.StatsAt(from) is not { } stats || state.StatsAt(target) == null) return null;
    var (attacker, defender) = (state.Troops[from].Player, state.Troops[target].Player);
    if (attacker == defender || state.AreTeammates(attacker, defender) || !stats.Fights() || stats.Skills.HasSkill(Skill.Infiltrate)) return null;
    return AttackTargetInfo.Of(target, Combat.Forecast(state, from, target, Math.Min(MatchExtensions.Distance(from, target), (int)stats.Range)), isImagined: true);
  }

  /// <summary>
  /// What an enemy unit could do in its next turn if nobody else moved, as far as I can tell: where it could go, and which of
  /// my people it could reach. Null for whoever is no danger.
  /// </summary>
  public static Threat? ImagineThreat(this ClientGameState state, Vector2I from) {
    if (state.IsSpectator || state.MyPlayerId == 0 || !state.IsTileExplored(from) || state.StatsAt(from) is not { } stats) return null;
    var owner = state.Troops[from].Player;
    if (state.AreFriends((int)state.MyPlayerId, (int)owner)) return null;
    var reach = state.ImagineReach(state.Movement, from, state.Overlays, state.Statuses, state.IsTileExplored);
    if (!stats.Fights()) return new Threat(reach, []);
    // Only who has dash hits after a walk.
    List<Vector2I> spots = stats.Skills.HasSkill(Skill.Dash) ? [from, .. reach] : [from];
    return new Threat(reach, [.. state.Troops.Troops().Where(unit => unit.Troop.Player == state.MyPlayerId || state.AreTeammates(unit.Troop.Player, state.MyPlayerId))
      .Select(unit => state.Grid.IndexToGridPosition(unit.Index)).Where(pos => spots.Exists(spot => MatchExtensions.Distance(spot, pos) <= (int)stats.Range))]);
  }

  /// <summary>What an agent would get out of an enemy city.</summary>
  public static (int StealStars, int RebelCount, string RebelKind)? GetInfiltratePreview(this ClientGameState state, Vector2I agent, Vector2I city) {
    if (!state.IsMyTurn || state.StatsAt(agent) is not { } stats || !stats.Skills.HasSkill(Skill.Infiltrate) || Combat.Check(state, (int)state.MyPlayerId, agent, city) != GameActionResult.Ok) return null;
    var revolt = Combat.ForecastRevolt(state, city);
    return (revolt.Stars, revolt.Rebels, UnitWords.RebelsOf(stats));
  }
}
