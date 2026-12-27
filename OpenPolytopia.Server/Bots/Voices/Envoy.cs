namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>The voice that knows how to get along with the others.</summary>
internal static class Envoy {
  /// <summary>Every how many turns a bot thinks about making peace with somebody.</summary>
  private const uint ROUND = 3;

  public static Outcome? Talk(BotTurn turn) {
    foreach (var other in turn.Game.Players) {
      if (!other.Alive || other.Id == turn.Id || turn.Game.AreTeammates(turn.Id, other.Id)) continue;
      if (Decide(turn, other) is { } action && turn.DoOnce(Attempt.Talk(other.Id, action)) is { } step) return step;
    }
    return null;
  }

  private static DiplomacyAction? Decide(BotTurn turn, PlayerState other) {
    var (game, me, trust) = (turn.Game, turn.Id, turn.Nature.Trust);
    var state = game.Diplomacy.StateOf(me, other.Id);
    // With nobody else left to fight, peace is only a way of never finishing.
    var isLast = !game.Players.Any(p => p.Alive && p.Id != me && p.Id != other.Id && !game.AreFriends(me, p.Id));
    if (state == DiplomacyState.PeacePending && game.Diplomacy.OffersTo(me).Contains((uint)other.Id)) {
      if (isLast) return DiplomacyAction.DeclinePeace;
      var fear = Math.Clamp((StrengthOf(game, other.Id) / Math.Max(1.0, StrengthOf(game, me))) - 1.0, -0.5, 1.0) * 0.3;
      return turn.Feels(trust + fear) ? DiplomacyAction.AcceptPeace : DiplomacyAction.DeclinePeace;
    }
    if (state == DiplomacyState.Peace) {
      if (isLast) return DiplomacyAction.BreakPeace;
      var isTempting = turn.Temper == Temper.Schemer && StrengthOf(game, me) > StrengthOf(game, other.Id) * 1.6;
      return isTempting && turn.Feels(0.12) ? DiplomacyAction.BreakPeace : null;
    }
    if (isLast || !turn.Bot.MetPlayers.Contains(other.Id) || (game.Turn + me) % ROUND != 0 || game.IsAttackLocked(me, other.Id)) return null;
    if (state == DiplomacyState.Neutral && !game.Diplomacy.HasEmbassy(me, other.Id) && trust > 0.2 &&
        turn.CanSpare((uint)game.Diplomacy.CostOf(turn.Bot, DiplomacyAction.EstablishEmbassy)))
      return DiplomacyAction.EstablishEmbassy;
    var isStrong = StrengthOf(game, other.Id) > StrengthOf(game, me) * 1.3;
    return turn.Feels(trust * (isStrong ? 0.8 : 0.35)) ? DiplomacyAction.OfferPeace : null;
  }

  /// <summary>What everybody can count on the table: cities, and the units with what is left of them.</summary>
  private static double StrengthOf(Game game, int playerId) =>
    (game.OwnedCities(playerId) * 5.0) + game.Troops.Troops().Where(e => e.Troop.Player == (uint)playerId)
      .Sum(e => (game.Troops[e.Troop.Type].Cost + 1.0) * e.Troop.Hp / Math.Max(1.0, game.MaxHpAt(game.Grid.IndexToGridPosition(e.Index))));
}
