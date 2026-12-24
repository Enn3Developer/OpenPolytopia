namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>How bots get along with the others, and how they look after what is theirs.</summary>
public static partial class BotBrain {
  /// <summary>Every how many turns a bot thinks about making peace with somebody.</summary>
  private const uint DIPLOMACY_ROUND = 3;
  private const int GATES = 1, NEARBY = 3;
  /// <summary>From this difficulty on they look before they leap.</summary>
  private const byte CAREFUL = 3;
  /// <summary>What a wound and a death weigh against the rest, and a fight that can be picked right away.</summary>
  private const double RISK = 0.5, DOOM = 0.5, STRIKE = 1.2;
  /// <summary>Until when the first thing to do is to have more people around, and how many.</summary>
  private const int HURRY = 10, FIRST_BAND = 5;

  private static bool TryDiplomacy(BotTurn turn, out BotStepResult step) {
    step = default;
    var game = turn.Game;
    foreach (var other in game.Players) {
      if (!other.Alive || other.Id == turn.BotId || game.AreTeammates(turn.BotId, other.Id)) continue;
      if (Decide(turn, other) is not { } action) continue;
      var key = $"diplomacy:{other.Id}:{action}";
      if (turn.HasFailed(key)) continue;
      // Whatever comes out of it, once a turn is enough.
      turn.Fail(key);
      if (game.PerformDiplomacyAction(turn.BotId, other.Id, action) != GameActionResult.Ok) continue;
      var state = (byte)game.GetDiplomacyState(turn.BotId, other.Id);
      step = turn.Step((_, update) => new DiplomacyActionSuccessPacket {
        GameId = turn.Session.Id, PlayerId = (uint)turn.BotId, TargetPlayerId = (uint)other.Id, Action = (byte)action, NewState = state, Update = update
      });
      return true;
    }
    return false;
  }

  /// <summary>Land belongs to whoever gets there first: in the first turns feet count more than fields.</summary>
  private static bool TryRecruit(BotTurn turn, out BotStepResult step) {
    step = default;
    if (turn.Difficulty == 1 || turn.Game.Turn > HURRY) return false;
    return turn.Units.Count() < Math.Min(turn.Game.OwnedCities(turn.BotId) + 1, turn.Difficulty < CAREFUL ? FIRST_BAND - 2 : FIRST_BAND) && TryTrain(turn, out step);
  }

  private static DiplomacyAction? Decide(BotTurn turn, PlayerState other) {
    var (game, me, trust) = (turn.Game, turn.BotId, turn.Nature.Trust);
    var state = game.GetDiplomacyState(me, other.Id);
    bool Feels(double chance) => turn.Context.Rng.NextDouble() < chance;
    // With nobody else left to fight, peace is only a way of never finishing.
    var isLast = !game.Players.Any(p => p.Alive && p.Id != me && p.Id != other.Id && !game.AreFriends(me, p.Id));
    if (state == DiplomacyState.PeacePending && game.PendingPeaceFromOf(me).Contains((uint)other.Id)) {
      if (isLast) return DiplomacyAction.DeclinePeace;
      var fear = Math.Clamp((StrengthOf(game, other.Id) / Math.Max(1.0, StrengthOf(game, me))) - 1.0, -0.5, 1.0) * 0.3;
      return Feels(trust + fear) ? DiplomacyAction.AcceptPeace : DiplomacyAction.DeclinePeace;
    }
    if (state == DiplomacyState.Peace) {
      if (isLast) return DiplomacyAction.BreakPeace;
      var isTempting = BotCast.TemperOf(turn.Session.Names.GetValueOrDefault(me, "")) == Temper.Schemer &&
                       StrengthOf(game, me) > StrengthOf(game, other.Id) * 1.6;
      return isTempting && Feels(0.12) ? DiplomacyAction.BreakPeace : null;
    }
    if (isLast || !turn.Bot.MetPlayers.Contains(other.Id) || (game.Turn + me) % DIPLOMACY_ROUND != 0) return null;
    if (game.IsAttackLocked(me, other.Id)) return null;
    if (state == DiplomacyState.Neutral && !game.HasEmbassy(me, other.Id) && turn.Bot.Stars >= 5 + PLAN_AHEAD_STARS && turn.Nature.Trust > 0.2)
      return DiplomacyAction.EstablishEmbassy;
    var isStrong = StrengthOf(game, other.Id) > StrengthOf(game, me) * 1.3;
    return Feels(trust * (isStrong ? 0.8 : 0.35)) ? DiplomacyAction.OfferPeace : null;
  }

  /// <summary>What everybody can count on the table: cities, and the units with what is left of them.</summary>
  private static double StrengthOf(Game game, int playerId) =>
    (game.OwnedCities(playerId) * 5.0) + game.Troops.Troops().Where(e => e.Troop.Player == (uint)playerId)
      .Sum(e => (game.Troops[e.Troop.Type].Cost + 1.0) * e.Troop.Hp / Math.Max(1.0, game.MaxHpAt(game.Grid.IndexToGridPosition(e.Index))));

  /// <summary>The bot's cities with enemies around and nobody inside.</summary>
  private static List<Vector2I> CitiesInDanger(BotTurn turn) {
    var game = turn.Game;
    return [.. game.CityIdsOf(turn.BotId).Select(id => game.Grid.IndexToGridPosition(game.Cities.GetIndex(id)))
      .Where(city => !(game.Troops[city].IsValid() && game.Troops[city].Player == (uint)turn.BotId) && EnemiesNear(turn, city, NEARBY) > 0)];
  }

  /// <summary>What a unit and an enemy can do to each other as they are now, and from how far away.</summary>
  private readonly record struct Duel(Vector2I Enemy, int Reach, double Gain, double Blow);

  private static List<Duel> DuelsOf(BotTurn turn, Sights sights, Vector2I from) {
    if (turn.Difficulty < CAREFUL) return [];
    var game = turn.Game;
    List<Duel> duels = [];
    foreach (var enemy in sights.Enemies) {
      var type = game.Troops[game.Troops[enemy].Type];
      var reach = (int)type.Range + (type.Skills.HasSkill(Skill.Dash) ? (int)type.Movement : 0);
      var blow = Combat.Forecast(game, enemy, from, Math.Max(1, (int)type.Range)).Damage;
      duels.Add(new Duel(enemy, reach, ScoreAttack(turn, from, enemy), blow));
    }
    return duels;
  }

  /// <summary>
  /// How bad it is to stand somewhere: whatever can get there hits, and a unit that would not come out of it alive has to be
  /// there for a good reason. The best fight that it could pick from there is one.
  /// </summary>
  private static double RiskAt(BotTurn turn, List<Duel> duels, Vector2I from, Vector2I to, bool canStrike) {
    if (duels.Count == 0) return 0.0;
    var game = turn.Game;
    var troop = game.Troops[from];
    var type = game.Troops[troop.Type];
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

  private static bool IsAtTheGates(BotTurn turn, Vector2I enemy) =>
    turn.Game.CityIdsOf(turn.BotId).Any(id => MatchExtensions.Distance(enemy, turn.Game.Grid.IndexToGridPosition(turn.Game.Cities.GetIndex(id))) <= GATES);
}
