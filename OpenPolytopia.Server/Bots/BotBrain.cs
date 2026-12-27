namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>Whoever decides what a bot does next, and does it.</summary>
internal delegate Outcome Brain(GameSession session, int botId, BotTurnContext context);

/// <summary>
/// What bots do with their turns, one step after the other. There are several voices in the head of a bot, and each of them knows about one
/// thing. All of them are asked, until one has an idea that the rules agree with.
/// </summary>
public static class BotBrain {
  private delegate Outcome? Voice(BotTurn turn);

  /// <summary>The most urgent ones first. After every step they are all asked again.</summary>
  private static readonly Voice[] _voices = [
    Envoy.Talk, Steward.ChooseGift, Guard.Defend, Captain.Capture, Handyman.DoChores, Recruiter.Hurry, Steward.Enchant, Steward.Build,
    Scholar.Learn, Captain.Storm, Captain.Attack, Handyman.UseSkills, Pathfinder.Walk, Recruiter.Train, Handyman.ShapeLand
  ];

  public static Outcome ExecuteNextStep(GameSession session, int botId, BotTurnContext ctx) {
    var game = session.Game;
    if (game.Over || game.CurrentPlayer != botId || game[botId] is not { Alive: true } bot) return new Outcome(GameActionResult.NotYourTurn, EndsTurn: true);
    if (ctx.ActionsTaken >= BotTurnContext.MAX_ACTIONS_PER_TURN) return Herald.EndTurn(session, botId);

    var turn = new BotTurn(session, bot, ctx);
    foreach (var voice in _voices) {
      if (voice(turn) is not { } step) continue;
      ctx.ActionsTaken++;
      return step;
    }
    return Herald.EndTurn(session, botId);
  }
}
