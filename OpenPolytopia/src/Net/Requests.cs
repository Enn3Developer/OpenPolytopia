namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>Everything that one can ask the server for, by its name.</summary>
public static class Requests {
  // Tables --------------------------------------------------------------------------------------------------------------

  public static void RefreshLobbies(this Session session) => session.Send(new GetLobbiesPacket());
  public static void CreateLobby(this Session session, CreateLobbyPacket rules) => session.Send(rules);
  public static void JoinLobby(this Session session, ulong lobbyId, TribeType tribe) => session.Send(new JoinLobbyPacket { LobbyId = lobbyId, Tribe = (uint)tribe });
  public static void LeaveLobby(this Session session, ulong lobbyId) => session.Send(new LeaveLobbyPacket { LobbyId = lobbyId });
  public static void SetReady(this Session session, ulong lobbyId, bool ready) => session.Send(new SetReadyPacket { LobbyId = lobbyId, Ready = ready });
  public static void SetTeam(this Session session, ulong lobbyId, byte teamId) => session.Send(new SetTeamPacket { LobbyId = lobbyId, TeamId = teamId });
  public static void SetTribe(this Session session, ulong lobbyId, TribeType tribe) => session.Send(new SetTribePacket { LobbyId = lobbyId, Tribe = (uint)tribe });
  /// <summary>Asks for another pot of paint at a table, for oneself or for a bot.</summary>
  public static void SetPaint(this Session session, ulong lobbyId, uint playerId, byte paint) =>
    session.Send(new SetPaintPacket { LobbyId = lobbyId, PlayerId = playerId, Paint = paint });

  /// <summary>From here on, what only the host of a table can do.</summary>
  public static void ChangeLobby(this Session session, ChangeLobbyPacket rules) => session.Send(rules);
  public static void ChangeSeat(this Session session, ulong lobbyId, LobbyPlayerData seat) =>
    session.Send(new ChangeSeatPacket { LobbyId = lobbyId, PlayerId = seat.PlayerId, TeamId = seat.TeamId, Tribe = seat.Tribe, BotDifficulty = seat.BotDifficulty });
  public static void EmptySeat(this Session session, ulong lobbyId, uint playerId) => session.Send(new EmptySeatPacket { LobbyId = lobbyId, PlayerId = playerId });
  /// <summary>Gives a seat to somebody at this computer.</summary>
  public static void SeatFriend(this Session session, ulong lobbyId, string name, uint tribe = uint.MaxValue) =>
    session.Send(new SeatFriendPacket { LobbyId = lobbyId, Name = name, Tribe = tribe });
  public static void AddBot(this Session session, ulong lobbyId, byte difficulty, uint tribe = uint.MaxValue, byte teamId = 0) =>
    session.Send(new AddBotPacket { LobbyId = lobbyId, Difficulty = difficulty, Tribe = tribe, TeamId = teamId });
  public static void RollName(this Session session, ulong lobbyId) => session.Send(new RollNamePacket { LobbyId = lobbyId });
  public static void StartLobby(this Session session, ulong lobbyId) => session.Send(new StartLobbyPacket { LobbyId = lobbyId });

  // Matches -------------------------------------------------------------------------------------------------------------

  public static void RefreshMyGames(this Session session) => session.Send(new GetMyGamesPacket());
  public static void OpenGame(this Session session, ulong gameId) => session.Send(new JoinGamePacket { GameId = gameId });
  public static void CloseGame(this Session session, ulong gameId) {
    session.Match.Close(gameId);
    session.Send(new LeaveGamePacket { GameId = gameId });
  }
  public static void SpectateGame(this Session session, ulong gameId) => session.Send(new SpectateGamePacket { GameId = gameId });
  public static void StopSpectate(this Session session, ulong gameId) {
    session.Match.Close(gameId);
    session.Send(new StopSpectatePacket { GameId = gameId });
  }
  public static void ResignGame(this Session session, ulong gameId) => session.Send(new ResignGamePacket { GameId = gameId });
  /// <summary>Gives the computer to another player of the match.</summary>
  public static void SitDown(this Session session, ulong gameId, uint playerId) => session.Send(new SitDownPacket { GameId = gameId, PlayerId = playerId });

  // Orders --------------------------------------------------------------------------------------------------------------

  public static void MoveTroop(this Session session, ulong gameId, uint turn, Vector2I from, Vector2I to) =>
    session.Send(new MoveTroopPacket { GameId = gameId, ExpectedTurn = turn, From = from, To = to });
  public static void Attack(this Session session, ulong gameId, uint turn, Vector2I from, Vector2I target) =>
    session.Send(new AttackPacket { GameId = gameId, ExpectedTurn = turn, From = from, Target = target });
  public static void Capture(this Session session, ulong gameId, uint turn, Vector2I position) =>
    session.Send(new CapturePacket { GameId = gameId, ExpectedTurn = turn, Position = position });
  public static void TrainTroop(this Session session, ulong gameId, uint turn, Vector2I city, TroopType troop) =>
    session.Send(new TrainTroopPacket { GameId = gameId, ExpectedTurn = turn, City = city, TroopType = (uint)troop });
  public static void ResearchTech(this Session session, ulong gameId, uint turn, string techId) =>
    session.Send(new ResearchTechPacket { GameId = gameId, ExpectedTurn = turn, TechId = techId });
  public static void Build(this Session session, ulong gameId, uint turn, Vector2I position, BuildingType building) =>
    session.Send(new BuildPacket { GameId = gameId, ExpectedTurn = turn, Position = position, Building = (uint)building });
  public static void ChooseCityReward(this Session session, ulong gameId, uint turn, Vector2I position, uint choice) =>
    session.Send(new ChooseCityRewardPacket { GameId = gameId, ExpectedTurn = turn, Position = position, Choice = choice });
  public static void PerformTileAction(this Session session, ulong gameId, uint turn, Vector2I position, TileActionKind action) =>
    session.Send(new TileActionPacket { GameId = gameId, ExpectedTurn = turn, Position = position, Action = (uint)action });
  public static void SendDiplomacyAction(this Session session, ulong gameId, uint turn, uint targetPlayerId, byte action) =>
    session.Send(new DiplomacyActionPacket { GameId = gameId, ExpectedTurn = turn, TargetPlayerId = targetPlayerId, Action = action });
  public static void EndTurn(this Session session, ulong gameId, uint turn) => session.Send(new EndTurnPacket { GameId = gameId, ExpectedTurn = turn });
  public static void ResolveOverdueTurn(this Session session, ulong gameId, uint turn, uint playerId, bool kick) =>
    session.Send(new ResolveOverdueTurnPacket { GameId = gameId, ExpectedTurn = turn, ExpectedPlayer = playerId, Kick = kick });

  // Around the table ----------------------------------------------------------------------------------------------------

  /// <param name="session">Who says it.</param>
  /// <param name="gameId">Match to talk to, or 0.</param>
  /// <param name="text">What to say.</param>
  /// <param name="lobbyId">Lobby to talk to, or 0. With neither of the two everybody can read it.</param>
  public static void SendChatMessage(this Session session, ulong gameId, string text, ulong lobbyId = 0) {
    if (text.Trim() is { Length: > 0 } words) session.Send(new ChatMessagePacket { GameId = gameId, LobbyId = lobbyId, Text = words });
  }
  public static void SendMapPing(this Session session, ulong gameId, Vector2I tile, uint pingKind = 0) =>
    session.Send(new MapPingPacket { GameId = gameId, Tile = tile, PingKind = pingKind });
  public static void Throw(this Session session, ulong gameId, Reaction reaction) => session.Send(new ReactionPacket { GameId = gameId, Reaction = reaction });
  /// <summary>Gives a city another name, or its old one back.</summary>
  public static void RenameCity(this Session session, ulong gameId, Vector2I city, string name) =>
    session.Send(new RenameCityPacket { GameId = gameId, Position = city, Name = name });
  /// <summary>Asks a bot what it would do. It only answers when that is fair to everybody.</summary>
  public static void AskAdvice(this Session session, ulong gameId) => session.Send(new AskAdvicePacket { GameId = gameId });
  /// <summary>Tells the bots to play faster until it's somebody's turn.</summary>
  public static void Hurry(this Session session, ulong gameId) => session.Send(new HurryPacket { GameId = gameId });
  /// <summary>Tells the server what the pieces look like now; see <see cref="MySet"/>.</summary>
  internal static void SendKit(this Session session, Kit kit, long changedAt) => session.Send(new SetKitPacket { Kit = kit, ChangedAt = changedAt });

  // Looking things up ---------------------------------------------------------------------------------------------------

  public static void RequestActiveGames(this Session session) => session.Send(new GetActiveGamesPacket());
  public static void RequestDaily(this Session session) => session.Send(new GetDailyPacket());
  public static void PlayDaily(this Session session) => session.Send(new PlayDailyPacket());
  public static void RequestLeaderboard(this Session session, byte bracket, uint limit = 25) => session.Send(new GetLeaderboardPacket { Bracket = bracket, Limit = limit });
  public static void RequestMatchHistory(this Session session, uint accountId = 0, uint limit = 20) =>
    session.Send(new GetMatchHistoryPacket { AccountId = accountId, Limit = limit });
  public static void RequestMatchReplay(this Session session, ulong gameId) => session.Send(new GetMatchReplayPacket { GameId = gameId });
  /// <summary>Asks how a match that is over went.</summary>
  public static void RequestEnding(this Session session, ulong gameId) => session.Send(new GetEndingPacket { GameId = gameId });
}
