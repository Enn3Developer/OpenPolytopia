namespace OpenPolytopia.Server;

using OpenPolytopia.Common;
using OpenPolytopia.Common.Network.Packets;

/// <summary>A bot that thinks about what somebody else could do. Nothing in the match changes because of it.</summary>
internal static class Adviser {
  private const byte LEVEL = 3;

  /// <param name="match">The match.</param>
  /// <param name="player">Who has asked. The bot only sees what they see.</param>
  /// <param name="bot">Whom they have asked.</param>
  /// <param name="data">What there is in the game.</param>
  public static AdvicePacket Ask(GameSession match, int player, int bot, GameData data) {
    var saved = SavedSession.Of(match) with { Recording = null };
    saved.Names[player] = match.SeatOf(bot).Name;
    var players = saved.Game.Players.Select(other => other.Id == player ? other with { BotDifficulty = LEVEL } : other);
    var copy = (saved with { Game = saved.Game with { Players = [.. players] } }).Restore(data);
    var move = BotBrain.ExecuteNextStep(copy, player, new BotTurnContext());
    var advice = Describe(move.EndsTurn ? null : move.Tell?.Invoke(player, copy.TakeUpdate()));
    (advice.GameId, advice.Adviser) = (match.Id, (uint)bot);
    return advice;
  }

  private static AdvicePacket Describe(IPacket? move) => move switch {
    TroopMovedPacket p => new() { Advice = Advice.Move, From = p.From, To = p.To },
    CombatPacket p => new() { Advice = Advice.Attack, From = p.From, To = p.Target },
    TroopTrainedPacket p => new() { Advice = Advice.Train, From = p.Position, To = p.Position, Subject = p.TroopType },
    BuildingBuiltPacket p => new() { Advice = Advice.Build, From = p.Position, To = p.Position, Subject = p.Building },
    CityCapturedPacket p => new() { Advice = Advice.Capture, From = p.Position, To = p.Position },
    TechResearchedPacket p => new() { Advice = Advice.Research, Tech = p.TechId },
    CityRewardChosenPacket p => new() { Advice = Advice.Reward, From = p.Position, To = p.Position, Subject = p.Choice },
    TileActionAppliedPacket p => new() { Advice = Advice.Act, From = p.Position, To = p.Position, Subject = p.Action },
    DiplomacyActionSuccessPacket p => new() { Advice = Advice.Diplomacy, Subject = p.Action, Target = p.TargetPlayerId },
    _ => new()
  };
}
