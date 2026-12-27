namespace OpenPolytopia.Server;

using System.Collections.Concurrent;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// A bot at the table says what it would do in the place of whoever asks. It plays a move for them in a copy of the match, with
/// what they can see and with its own temper: some advice is better than other.
/// </summary>
public partial class GameServer {
  private const byte ADVISER_LEVEL = 3;
  private static readonly TimeSpan BETWEEN_ADVICES = TimeSpan.FromSeconds(0.8);

  private readonly ConcurrentDictionary<uint, DateTimeOffset> _advised = new();

  private void ManageAskAdvice(NetworkConnection c, AskAdvicePacket p) {
    // Everybody has to do the match of the day with their own head.
    if (_gameManager.Look(p.GameId) is not { Day: null } session || session.PlayerIdOf(c.Id) is not (> 0 and var playerId)) return;
    if (session.Game.Over || session.Game.CurrentPlayer != playerId) return;
    // So do people who play against each other, unless they are sitting next to each other.
    if (HousePassword == null && session.Game.Players.Any(player => player is { Alive: true, BotDifficulty: 0 } && player.Id != playerId)) return;
    var bots = session.Game.Players.Where(player => player is { Alive: true, BotDifficulty: > 0 }).ToList();
    var now = _timeProvider.GetUtcNow();
    if (bots.Count == 0 || (_advised.TryGetValue(c.Id, out var last) && now - last < BETWEEN_ADVICES)) return;
    _advised[c.Id] = now;
    SendTo(c.Id, Advise(session, playerId, bots[(int)(session.Id % (ulong)bots.Count)].Id));
  }

  private AdvicePacket Advise(GameSession session, int playerId, int adviser) {
    var saved = SaveSession(session) with { Recording = null };
    saved = saved with { Game = saved.Game with {
      Players = [.. saved.Game.Players.Select(player => player.Id == playerId ? player with { BotDifficulty = ADVISER_LEVEL } : player)]
    } };
    saved.Names[playerId] = session.Names[adviser];
    var copy = RestoreSession(saved);
    var step = BotBrain.ExecuteNextStep(copy, playerId, new BotTurnContext());
    var advice = Describe(step.TurnEnded ? null : step.BuildBroadcastPacket?.Invoke(playerId, copy.TakeUpdate()));
    (advice.GameId, advice.Adviser) = (session.Id, (uint)adviser);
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
