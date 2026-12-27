namespace OpenPolytopia.Server;

using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>What people say, point at and throw on the table; and the bots, who have something to say too.</summary>
public sealed partial class GameServer {
  private const int LONGEST_MESSAGE = 200;
  /// <summary>Nobody answers before they have finished reading.</summary>
  private static readonly TimeSpan THINKING_TIME = TimeSpan.FromSeconds(1.6);

  private void RegisterTalkHandlers() {
    // What is said before a match is for everybody, or for a table that still has to be set.
    AtTable<ChatMessagePacket>(p => p.LobbyId != 0 || p.GameId == 0 ? null : p.GameId, ManageChatMessage);
    AtTable<MapPingPacket>(p => p.GameId, ManageMapPing);
    AtTable<ReactionPacket>(p => p.GameId, ManageReaction);
    AtTable<HurryPacket>(p => p.GameId, ManageHurry);
    AtTable<AskAdvicePacket>(p => p.GameId, ManageAskAdvice);
  }

  // People -----------------------------------------------------------------------------------------------------------

  private void ManageChatMessage(NetworkConnection c, ChatMessagePacket p) {
    var text = p.Text.Length <= LONGEST_MESSAGE * 2 ? p.Text.Trim() : "";
    if (text.Length is 0 or > LONGEST_MESSAGE || text.Any(char.IsControl)) return;
    var guest = _guests[c.Id];
    var message = new ChatMessagePacket {
      GameId = p.GameId, LobbyId = p.LobbyId, SenderId = guest.Account, SenderName = guest.Name, Text = text
    };
    if (p.LobbyId != 0) {
      if (_lobbyManager[p.LobbyId] is { } table && table[guest.Account] != null)
        BroadcastTo(_guests.ConnectionsOf(account => table[account] != null), message);
    }
    else if (p.GameId == 0) Broadcast(message);
    else if (ResolveMember(c, p.GameId, out var match, out _) == GameActionResult.Ok) {
      TellPlayers(match!, message);
      if (!match!.Game.Over && match.Talk.Answer(match, text) is { } answer) AfterThinking(match, later => Speak(later, answer));
    }
  }

  private void ManageMapPing(NetworkConnection c, MapPingPacket p) {
    if (ResolveMember(c, p.GameId, out var match, out var player) != GameActionResult.Ok || !match!.HasExplored(player, p.Tile)) return;
    var team = match.Game[player]!.TeamId;
    // In a match with teams what one points at is only for them.
    BroadcastTo(match.ConnectionsOf(viewer => match.HasExplored(viewer, p.Tile) && (team == 0 || match.Game[viewer]!.TeamId == team)),
      new MapPingPacket { GameId = p.GameId, SenderId = (uint)player, Tile = p.Tile, PingKind = p.PingKind });
  }

  private void ManageReaction(NetworkConnection c, ReactionPacket p) {
    if (_gameManager.Look(p.GameId) is not { } match || match.PlayerIdOf(c.Id) is not (> 0 and var player)) return;
    if (!Enum.IsDefined(p.Reaction) || !MannersOf(c).MayThrow(Now)) return;
    if (p.Reaction == Reaction.Duck) match.CountDuck(player);
    Throw(match, player, p.Reaction);
    if (BotTalk.ThrowBack(match, p.Reaction) is { } back) AfterThinking(match, later => Throw(later, back.Bot, back.Reaction));
  }

  /// <summary>Something that is said at the table: whoever is away hears it when they come back.</summary>
  private void TellPlayers(GameSession match, IPacket packet) {
    BroadcastTo(match.ConnectionIds, packet);
    foreach (var player in match.Absent) match.Miss(player, packet);
  }

  private void Throw(GameSession match, int player, Reaction reaction) {
    var token = new ReactionPacket { GameId = match.Id, PlayerId = (uint)player, Reaction = reaction };
    TellPlayers(match, token);
    BroadcastTo(match.SpectatorConnections, token);
  }

  // Bots -------------------------------------------------------------------------------------------------------------

  /// <summary>Everybody at the table hears it, or sees it: sometimes a token says it better.</summary>
  private void Speak(GameSession match, BotTalk.Remark? remark) {
    if (remark is not { } said) return;
    if (BotTalk.TokenFor(said.Topic) is { } token) {
      Throw(match, said.Bot, token);
      return;
    }
    var (account, name) = (match.SeatOf(said.Bot).Account, match.SeatOf(said.Bot).Name);
    TellPlayers(match, new ChatMessagePacket { GameId = match.Id, SenderId = account, SenderName = name, Text = said.Text });
  }

  /// <summary>Does something at a table after the time it takes to think about it.</summary>
  private void AfterThinking(GameSession match, Action<GameSession> act) =>
    _ = BusyAsync(() => TryAsync("The answer of a bot", async () => {
      await WaitAsync(BotPause == TimeSpan.Zero ? BotPause : THINKING_TIME);
      await AtTableAsync(match.Id, "the answer of a bot", () => {
        if (Take(match.Id) is { Game.Over: false } later) act(later);
      });
    }));

  /// <summary>Somebody doesn't want to watch what the bots do. But somebody else may.</summary>
  private void ManageHurry(NetworkConnection c, HurryPacket p) {
    if (_gameManager.Look(p.GameId) is not { } match || match.PlayerIdOf(c.Id) is not (> 0 and var player)) return;
    if (IsAtHome || !match.HasPeopleBesides(player)) _bots.Hurry(match);
  }

  /// <summary>
  /// A bot at the table says what it would do in the place of whoever asks. It plays a move for them in a copy of the match, with what they
  /// can see and with its own temper: some advice is better than other.
  /// </summary>
  private void ManageAskAdvice(NetworkConnection c, AskAdvicePacket p) {
    // Everybody has to do the match of the day with their own head.
    if (_gameManager.Look(p.GameId) is not { Day: null } match || match.PlayerIdOf(c.Id) is not (> 0 and var player)) return;
    if (match.Game.Over || match.Game.CurrentPlayer != player) return;
    // So do people who play against each other, unless they are sitting next to each other.
    if (!IsAtHome && match.HasPeopleBesides(player)) return;
    var bots = match.Game.Players.Where(other => other is { Alive: true, BotDifficulty: > 0 }).ToList();
    if (bots.Count == 0 || !MannersOf(c).MayAsk(Now)) return;
    SendTo(c.Id, Adviser.Ask(match, player, bots[(int)(match.Id % (ulong)bots.Count)].Id, _gameData));
  }
}
