namespace OpenPolytopia.Server;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography.X509Certificates;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Manages players, lobbies, and running games on top of a <see cref="ServerConnection"/>.</summary>
public partial class GameServer : IDisposable {
  public static readonly TimeSpan UnauthenticatedTimeout = TimeSpan.FromSeconds(30);
  private static readonly TimeSpan BOT_UNSEEN_PAUSE = TimeSpan.FromMilliseconds(25);
  /// <summary>Between two moves of a bot when nobody wants to wait: still enough to see that something is moving.</summary>
  private static readonly TimeSpan BOT_HURRIED_PAUSE = TimeSpan.FromMilliseconds(90);
  private static readonly TimeSpan BOT_HURRY = TimeSpan.FromSeconds(15);
  /// <summary>Moves in a turn after which a bot stops taking its time.</summary>
  private const int BOT_PATIENCE = 10;
  private const int MAX_LOBBIES = 100;
  private const int MAX_LOBBIES_PER_ACCOUNT = 10;
  /// <summary>
  /// What a connection can spend at once, and what it gets back every second. Orders at a table cost 1: that's three hundred clicks before
  /// anybody has to wait for the next one, and nobody clicks fifty times a second for long.
  /// </summary>
  private const int PATIENCE = 300, PATIENCE_PER_SECOND = 50;
  /// <summary>What costs more: whatever everybody has to wait for, and what all the others get to hear.</summary>
  private const int PRICE_OF_THE_ROOM = 5, PRICE_OF_POINTING = 10, PRICE_OF_TALKING = 20;

  private readonly int _port;
  private readonly string? _bindAddress;
  private readonly TimeProvider _timeProvider;
  private readonly TimeSpan _unauthenticatedTimeout;
  private readonly X509Certificate2? _certificate;
  private volatile ServerConnection _server = null!;
  private readonly LobbyManager _lobbyManager;
  private readonly GameManager _gameManager = new();
  private readonly Dictionary<uint, string> _playerNames = new();
  private readonly Dictionary<uint, DateTimeOffset> _unauthenticatedSince = new();
  private readonly GameData _gameData = GameData.LoadEmbedded();
  private readonly PacketDispatcher<NetworkConnection> _dispatcher = new();
  /// <summary>Which match a packet is about, for those that aren't about anything else.</summary>
  private readonly Dictionary<Type, Func<IPacket, ulong?>> _tableOf = [];
  private readonly CancellationTokenSource _cts = new();
  /// <summary>The matches where a bot is playing, and who takes care of it: the next one may begin before the last one has quite gone.</summary>
  private readonly ConcurrentDictionary<ulong, object> _botRunners = new();
  /// <summary>How much every connection can still ask for.</summary>
  private readonly ConcurrentDictionary<uint, Patience> _patience = new();
  private readonly TaskCompletionSource<int> _listening = new(TaskCreationOptions.RunContinuationsAsynchronously);
  private int _activeRequests;
  private int _stopped;

  /// <summary>Time between two moves of a bot that somebody can see.</summary>
  public TimeSpan BotPause { get; init; } = TimeSpan.FromMilliseconds(650);
  /// <summary>How often somebody goes around and looks after the tables, see <see cref="LookAroundAsync"/>.</summary>
  public TimeSpan RoundInterval { get; init; } = TimeSpan.FromSeconds(1);
  /// <summary>Who thinks for the bots. Tests put somebody else in here.</summary>
  internal Brain Brain { get; init; } = BotBrain.ExecuteNextStep;

  public GameServer(int port, string? bindAddress = null, string? databasePath = null,
    TimeProvider? timeProvider = null, TimeSpan? unauthenticatedTimeout = null) {
    if (unauthenticatedTimeout is { } timeout && timeout <= TimeSpan.Zero)
      throw new ArgumentOutOfRangeException(nameof(unauthenticatedTimeout), "Timeout must be positive");
    _lobbyManager = new() {
      IsOnline = account => HousePassword != null || _authenticated.ContainsValue(account),
      IsAtHome = () => HousePassword != null,
      IsNameTaken = name => _gameManager.Sessions.Any(match => match.Name == name)
    };
    _port = port;
    _bindAddress = bindAddress;
    _timeProvider = timeProvider ?? TimeProvider.System;
    _unauthenticatedTimeout = unauthenticatedTimeout ?? UnauthenticatedTimeout;
    _certificate = ServerTls.LoadAndValidate(bindAddress);
    _store = new(databasePath ?? Environment.GetEnvironmentVariable("OPENPOLYTOPIA_DATABASE") ?? "openpolytopia.db");
  }

  /// <summary>The port, as soon as there is somebody at the door.</summary>
  public Task<int> Listening => _listening.Task;

  public async Task RunAsync() {
    try { await ServeAsync(); }
    catch (Exception e) when (_listening.TrySetException(e)) { throw; }
    finally { _listening.TrySetCanceled(); }
  }

  private async Task ServeAsync() {
    if (_cts.IsCancellationRequested) return;
    _server = new ServerConnection(_port, _bindAddress, _certificate);
    RestoreState();
    await WriteBackAsync();
    if (_cts.IsCancellationRequested) return;
    RegisterHandlers();
    _server.OnPacketReceived += ManagePacketAsync;
    _server.OnClientDisconnected += c => _ = ClientDisconnectedAsync(c);
    foreach (var session in _gameManager.Sessions) ScheduleBotTurnIfNeeded(session);
    var rounds = GoAroundAsync(_cts.Token);
    try {
      var serving = _server.RunAsync();
      Console.WriteLine($"Server listening on {_bindAddress ?? "*"}:{_server.Port}");
      _listening.TrySetResult(_server.Port);
      await serving;
    }
    finally {
      _cts.Cancel();
      await rounds;
      while (Volatile.Read(ref _activeRequests) != 0) await Task.Delay(10);
      await _room.EnterAloneAsync();
      _room.LeaveAlone();
    }
  }

  public void Stop() {
    if (Interlocked.Exchange(ref _stopped, 1) == 1) return;
    _cts.Cancel();
    _server?.Stop();
  }

  private async Task ManagePacketAsync(NetworkConnection connection, IPacket packet) {
    if (_cts.IsCancellationRequested) return;
    var table = _tableOf.GetValueOrDefault(packet.GetType())?.Invoke(packet);
    var patience = _patience.GetOrAdd(connection.Id, _ => new(PATIENCE, PATIENCE_PER_SECOND));
    if (patience.Pay(PriceOf(packet, table), Stopwatch.GetElapsedTime(0)) is { Ticks: > 0 } wait) await Task.Delay(wait, _cts.Token);
    Interlocked.Increment(ref _activeRequests);
    try {
      if (_server.IsHandshakeDone(connection.Id) &&
          packet is RegisterAccountPacket or LoginPacket or ResumeSessionPacket) {
        var auth = await CheckCredentialsAsync(connection, packet);
        await WithStateAsync(packet.GetType().Name, () => {
          Authenticate(connection, () => auth.Result, auth.Retryable);
          return Task.CompletedTask;
        });
        return;
      }
      Task ActAsync() => DispatchPacketAsync(connection, packet);
      var what = packet.GetType().Name;
      await (table is { } id ? AtTableAsync(id, what, ActAsync) : WithStateAsync(what, ActAsync));
    }
    catch (Exception e) {
      Console.Error.WriteLine($"Error while managing {packet.GetType().Name} from client {connection.Id}: {e}");
      connection.Close();
    }
    finally { Interlocked.Decrement(ref _activeRequests); }
  }

  private static int PriceOf(IPacket packet, ulong? table) => packet switch {
    ChatMessagePacket => PRICE_OF_TALKING,
    MapPingPacket => PRICE_OF_POINTING,
    _ => table == null ? PRICE_OF_THE_ROOM : 1
  };

  private async Task DispatchPacketAsync(NetworkConnection connection, IPacket packet) {
    if (packet is HandshakePacket handshake) {
      var ok = handshake.Version == NetworkConstants.VERSION;
      if (ok) {
        _server.CompleteHandshake(connection.Id);
        if (!_authenticated.ContainsKey(connection.Id))
          _unauthenticatedSince.TryAdd(connection.Id, _timeProvider.GetUtcNow());
      }
      SendTo(connection.Id, new HandshakeResponsePacket { Ok = ok, PlayerId = 0 });
      if (!ok) Kick(connection.Id);
    }
    else if (!_server.IsHandshakeDone(connection.Id)) connection.Close();
    else if (packet is PulsePacket) await _dispatcher.DispatchAsync(connection, packet);
    else if (packet is not RegisterAccountPacket and not LoginPacket and not ResumeSessionPacket &&
             !_authenticated.ContainsKey(connection.Id)) Kick(connection.Id);
    else if (!await _dispatcher.DispatchAsync(connection, packet)) {
      Console.Error.WriteLine($"Unhandled {packet.GetType().Name} from client {connection.Id}; closing connection");
      Now.Outbox.Add(() => _server.CloseConnection(connection.Id));
    }
  }

  /// <summary>Somebody wants something at a table. Everybody else can go on in the meantime, as long as they sit at another one.</summary>
  /// <param name="table">Which match it's about; null if it's about something else after all.</param>
  /// <param name="handler">What to do.</param>
  private void AtTable<T>(Func<T, ulong?> table, Action<NetworkConnection, T> handler) where T : IPacket {
    _tableOf[typeof(T)] = packet => table((T)packet);
    _dispatcher.Register(handler);
  }

  /// <summary>Somebody only wants to look something up in the books.</summary>
  private void InTheCorner<T>(Action<NetworkConnection, T> handler) where T : IPacket => AtTable(_ => READING_CORNER, handler);

  /// <summary>Whoever asks hears it after everything that has happened before, so they can tell whether they have missed something.</summary>
  private void AnswerPulse(NetworkConnection c, PulsePacket p) {
    var session = _gameManager.Look(p.GameId);
    var (plays, watches) = (session?.PlayerIdOf(c.Id) is > 0, session?.IsSpectator(c.Id) == true);
    SendTo(c.Id, new PulseResponsePacket {
      Stamp = p.Stamp, GameId = p.GameId, IsThere = plays || watches, Turn = plays ? session!.Game.Turn : 0, CurrentPlayer = plays ? (uint)session!.Game.CurrentPlayer : 0
    });
  }

  private void RegisterHandlers() {
    RegisterAccountHandlers();
    RegisterDailyHandlers();
    RegisterCouchHandlers();
    RegisterMedalHandlers();
    _dispatcher.Register<SetNamePacket>(ManageSetName);
    _dispatcher.Register<GetLobbiesPacket>((c, _) =>
      SendTo(c.Id, new GetLobbiesResponsePacket { Lobbies = [.. _lobbyManager.Lobbies.Select(_lobbyManager.Look)] }));
    _dispatcher.Register<ChangeLobbyPacket>((c, p) => AnswerHost(c, p.LobbyId, _lobbyManager.Change(p, AccountId(c), PlayableTribes())));
    _dispatcher.Register<ChangeSeatPacket>((c, p) => AnswerHost(c, p.LobbyId, _lobbyManager.ChangeSeat(p, AccountId(c), PlayableTribes())));
    _dispatcher.Register<EmptySeatPacket>((c, p) => AnswerHost(c, p.LobbyId, _lobbyManager.EmptySeat(p.LobbyId, AccountId(c), p.PlayerId)));
    _dispatcher.Register<RollNamePacket>((c, p) => AnswerHost(c, p.LobbyId, _lobbyManager.RollName(p.LobbyId, AccountId(c))));
    _dispatcher.Register<StartLobbyPacket>((c, p) => AnswerHost(c, p.LobbyId, _lobbyManager.Start(p.LobbyId, AccountId(c))));
    _dispatcher.Register<CreateLobbyPacket>(ManageCreateLobby);
    _dispatcher.Register<JoinLobbyPacket>(ManageJoinLobby);
    _dispatcher.Register<LeaveLobbyPacket>(ManageLeaveLobby);
    _dispatcher.Register<AddBotPacket>(ManageAddBot);
    _dispatcher.Register<RemoveBotPacket>(ManageRemoveBot);
    _dispatcher.Register<SetReadyPacket>(ManageSetReady);
    _dispatcher.Register<SetTeamPacket>(ManageSetTeam);
    _dispatcher.Register<SetTribePacket>(ManageSetTribe);
    _dispatcher.Register<SetPaintPacket>((c, p) => AnswerHost(c, p.LobbyId, _lobbyManager.SetPaint(p.LobbyId, AccountId(c), p.PlayerId, p.Paint)));
    AtTable<PulsePacket>(p => p.GameId, AnswerPulse);
    AtTable<JoinGamePacket>(p => p.GameId, ManageJoinGame);
    AtTable<ResignGamePacket>(p => p.GameId, ManageResignGame);
    AtTable<RenameCityPacket>(p => p.GameId, ManageRenameCity);
    AtTable<DiplomacyActionPacket>(p => p.GameId, ManageDiplomacyAction);
    InTheCorner<GetLeaderboardPacket>((c, p) =>
      SendTo(c.Id, new LeaderboardPacket { Bracket = p.Bracket, Entries = _store.GetLeaderboard(p.Bracket, p.Limit) }));
    InTheCorner<GetMatchHistoryPacket>((c, p) =>
      SendTo(c.Id, _store.GetMatchHistory(p.AccountId == 0 ? AccountId(c) : p.AccountId, p.Limit)));
    InTheCorner<GetMatchReplayPacket>((c, p) =>
      SendTo(c.Id, (IsSpoiler(p.GameId, AccountId(c)) ? null : _store.LoadMatchReplay(p.GameId)) ??
        new MatchReplayPacket { Result = GameActionResult.GameNotFound, GameId = p.GameId }));
    _dispatcher.Register<GetActiveGamesPacket>(ManageGetActiveGames);
    AtTable<SpectateGamePacket>(p => p.GameId, ManageSpectateGame);
    AtTable<StopSpectatePacket>(p => p.GameId, ManageStopSpectate);
    AtTable<ResolveOverdueTurnPacket>(p => p.GameId, ManageResolveOverdueTurn);
    AtTable<GetGameStatePacket>(p => p.GameId, (c, p) => {
      if (TryResolveSession(c, p.GameId, out var s, out var playerId, out var check))
        SendTo(c.Id, s.BuildState(playerId));
      else if (_gameManager.Look(p.GameId) is { } specSession && specSession.IsSpectator(c.Id))
        SendTo(c.Id, specSession.BuildSpectatorState());
      else
        SendTo(c.Id, new GameStatePacket { Result = check, GameId = p.GameId });
    });
    OnAction<MoveTroopPacket>(p => p.GameId, p => p.ExpectedTurn, r => new MoveTroopResponsePacket { Result = r },
      (s, pid, p) => {
        var unaware = s.UnawareOf(p.From);
        var r = s.Game.MoveTroop(pid, p.From, p.To);
        return (r, () => BroadcastGameUpdate(s, (viewerId, update) => {
          if (viewerId == 0)
            return new TroopMovedPacket { GameId = p.GameId, PlayerId = (uint)pid, From = p.From, To = p.To, Update = update };
          if (unaware.Contains(viewerId) && s.Game.IsTroopHiddenFrom(viewerId, p.To)) return null;
          return viewerId == pid || s.HasExplored(viewerId, p.From) || s.HasExplored(viewerId, p.To)
            ? new TroopMovedPacket { GameId = p.GameId, PlayerId = (uint)pid, From = p.From, To = p.To, Update = update } : null;
        }));
      });
    OnAction<AttackPacket>(p => p.GameId, p => p.ExpectedTurn, r => new AttackResponsePacket { Result = r },
      (s, pid, p) => {
        var r = s.Game.Attack(pid, p.From, p.Target);
        return (r.Result, () => BroadcastGameUpdate(s, (viewerId, update) =>
          viewerId == 0 || viewerId == pid || s.HasExplored(viewerId, p.From) || s.HasExplored(viewerId, p.Target)
            ? new CombatPacket {
              GameId = p.GameId, PlayerId = (uint)pid, From = p.From, Target = p.Target, AttackerHp = r.AttackerHp,
              DefenderHp = r.DefenderHp, AttackerKilled = r.AttackerKilled, DefenderKilled = r.DefenderKilled,
              AttackerPosition = r.AttackerPosition, Roll = r.Roll, Update = update
            } : null));
      });
    OnSimpleAction<TrainTroopPacket>(p => p.GameId, p => p.ExpectedTurn, r => new TrainTroopResponsePacket { Result = r },
      (s, pid, p) => s.Game.TrainTroop(pid, p.City, (TroopType)p.TroopType),
      (s, pid, p, viewerId, update) => {
        if (viewerId == 0)
          return new TroopTrainedPacket { GameId = p.GameId, PlayerId = (uint)pid, Position = p.City, TroopType = p.TroopType, Update = update };
        if (viewerId != pid && !s.Game.AreTeammates(viewerId, pid) && s.Game.IsTroopHiddenFrom(viewerId, p.City))
          return null;
        return viewerId == pid || s.HasExplored(viewerId, p.City)
          ? new TroopTrainedPacket { GameId = p.GameId, PlayerId = (uint)pid, Position = p.City, TroopType = p.TroopType, Update = update } : null;
      });
    OnSimpleAction<ResearchTechPacket>(p => p.GameId, p => p.ExpectedTurn, r => new ResearchTechResponsePacket { Result = r },
      (s, pid, p) => p.TechId.Length > 128 ? GameActionResult.TechNotFound : s.Game.ResearchTech(pid, p.TechId),
      (s, pid, p, viewerId, update) => s.TellOfLesson(pid, p.TechId, viewerId, update));
    OnSimpleAction<BuildPacket>(p => p.GameId, p => p.ExpectedTurn, r => new BuildResponsePacket { Result = r },
      (s, pid, p) => s.Game.Build(pid, p.Position, (BuildingType)p.Building).Result,
      (s, pid, p, viewerId, update) => viewerId == 0 || viewerId == pid || s.HasExplored(viewerId, p.Position)
        ? new BuildingBuiltPacket { GameId = p.GameId, PlayerId = (uint)pid, Position = p.Position, Building = p.Building, Update = update } : null);
    OnAction<CapturePacket>(p => p.GameId, p => p.ExpectedTurn, r => new CaptureResponsePacket { Result = r },
      (s, pid, p) => {
        var r = s.Game.Capture(pid, p.Position);
        return (r.Result, () => {
          BroadcastGameUpdate(s, (viewerId, update) =>
            viewerId == 0 || viewerId == pid || viewerId == r.PreviousOwner || s.HasExplored(viewerId, p.Position)
              ? new CityCapturedPacket {
                GameId = p.GameId, PlayerId = (uint)pid, Position = p.Position, PreviousOwner = (uint)r.PreviousOwner,
                EliminatedPlayer = (uint)r.EliminatedPlayer, Update = update
              } : null);
          if (r.EliminatedPlayer != 0 && s.Game.Over) EndGame(s);
        });
      });
    OnAction<ChooseCityRewardPacket>(p => p.GameId, p => p.ExpectedTurn, r => new ChooseCityRewardResponsePacket { Result = r },
      (s, pid, p) => {
        var r = s.Game.ChooseCityReward(pid, p.Position, p.Choice, out var level);
        return (r, () => BroadcastGameUpdate(s, (viewerId, update) =>
          viewerId == 0 || viewerId == pid || s.HasExplored(viewerId, p.Position)
            ? new CityRewardChosenPacket {
              GameId = p.GameId, PlayerId = (uint)pid, Position = p.Position, Level = (uint)level, Choice = p.Choice, Update = update
            } : null));
      });
    OnAction<TileActionPacket>(p => p.GameId, p => p.ExpectedTurn, r => new TileActionResponsePacket { Result = r },
      (s, pid, p) => {
        // What somebody unseen does to the land can be seen, but not that it was them.
        var unaware = s.UnawareOf(p.Position);
        var r = s.Game.PerformTileAction(pid, p.Position, (TileActionKind)p.Action, out var detail);
        return (r, () => BroadcastGameUpdate(s, (viewerId, update) =>
          viewerId == 0 || viewerId == pid || (s.HasExplored(viewerId, p.Position) && !unaware.Contains(viewerId))
            ? new TileActionAppliedPacket {
              GameId = p.GameId, PlayerId = (uint)pid, Position = p.Position, Action = p.Action, Detail = detail, Update = update
            } : null));
      });
    // What is said before a match is for everybody, or for a table that still has to be set.
    AtTable<ChatMessagePacket>(p => p.LobbyId != 0 || p.GameId == 0 ? null : p.GameId, ManageChatMessage);
    AtTable<MapPingPacket>(p => p.GameId, ManageMapPing);
    AtTable<ReactionPacket>(p => p.GameId, ManageReaction);
    AtTable<HurryPacket>(p => p.GameId, ManageHurry);
    AtTable<AskAdvicePacket>(p => p.GameId, ManageAskAdvice);
    OnAction<EndTurnPacket>(p => p.GameId, p => p.ExpectedTurn, r => new EndTurnResponsePacket { Result = r },
      (s, pid, p) => {
        var r = s.Game.EndTurn(pid);
        return (r.Result, () => TellWhoIsNext(s));
      });
  }

  /// <summary>Somebody's turn is over: everybody hears who comes next, or that nobody does.</summary>
  private void TellWhoIsNext(GameSession session) {
    if (session.Game.Over) {
      EndGame(session);
      return;
    }
    BroadcastGameUpdate(session, (_, update) => new TurnStartedPacket {
      GameId = session.Id, Turn = session.Game.Turn, PlayerId = (uint)session.Game.CurrentPlayer, Update = update
    });
    NotifySpectatorsOnTurnAdvance(session);
    ScheduleBotTurnIfNeeded(session);
  }

  /// <summary>Tells everybody what they are allowed to know about the last action. Returns whether anybody saw it.</summary>
  private bool BroadcastGameUpdate(GameSession session, Func<int, GameUpdate, IPacket?> buildPacket) {
    var fullUpdate = session.TakeUpdate();
    var isSeen = false;
    // Whoever isn't told what has happened still sees what it has done to the land in front of them.
    IPacket? TellTo(int playerId) {
      var filtered = session.FilterUpdateFor(playerId, fullUpdate);
      return buildPacket(playerId, filtered) ?? session.TracesFor(playerId, filtered);
    }
    foreach (var (playerId, connId) in session.Connections) {
      if (TellTo(playerId) is not { } packet) continue;
      SendTo(connId, packet);
      isSeen = true;
    }
    foreach (var playerId in session.Absent) {
      if (TellTo(playerId) is { } missed) session.Miss(playerId, missed);
    }
    var news = buildPacket(0, fullUpdate);
    session.Record(news, fullUpdate);
    if (news != null) Speak(session, TalkOf(session).Hear(session, news));
    if (news is TurnStartedPacket turn) CallBack(session, (int)turn.PlayerId);
    if (!session.IsSpectatorDelayed && session.SpectatorConnections.Count > 0 && news != null) {
      BroadcastTo(session.SpectatorConnections, news);
      isSeen = true;
    }
    return isSeen;
  }

  private void OnSimpleAction<TPacket>(Func<TPacket, ulong> gameId, Func<TPacket, uint> turn,
    Func<GameActionResult, IPacket> reply, Func<GameSession, int, TPacket, GameActionResult> exec,
    Func<GameSession, int, TPacket, int, GameUpdate, IPacket?> broadcast) where TPacket : IPacket =>
    OnAction(gameId, turn, reply, (s, pid, p) => (exec(s, pid, p),
      () => BroadcastGameUpdate(s, (viewerId, update) => broadcast(s, pid, p, viewerId, update))));

  private void OnAction<TPacket>(Func<TPacket, ulong> gameId, Func<TPacket, uint> turn,
    Func<GameActionResult, IPacket> reply, Func<GameSession, int, TPacket, (GameActionResult Result, Action? OnOk)> run)
    where TPacket : IPacket =>
    AtTable<TPacket>(p => gameId(p), (c, p) => {
      if (!TryResolveSession(c, gameId(p), out var session, out var playerId, out var check, turn(p))) {
        SendTo(c.Id, reply(check));
        return;
      }
      var (result, onOk) = run(session, playerId, p);
      SendTo(c.Id, reply(result));
      if (result == GameActionResult.Ok) onOk?.Invoke();
    });

  private void ManageChatMessage(NetworkConnection c, ChatMessagePacket p) {
    if (p.Text == null || p.Text.Length > 256) return;
    var text = p.Text.Trim();
    if (text.Length is < 1 or > 200 || text.Any(char.IsControl)) return;
    if (!_playerNames.TryGetValue(c.Id, out var senderName) || string.IsNullOrEmpty(senderName)) return;
    var accountId = AccountId(c);
    var outbound = new ChatMessagePacket { GameId = p.GameId, LobbyId = p.LobbyId, SenderId = accountId, SenderName = senderName, Text = text };
    if (p.LobbyId != 0) {
      if (_lobbyManager[p.LobbyId] is { } lobby && lobby[accountId] != null)
        BroadcastTo(_authenticated.Where(online => lobby[online.Value] != null).Select(online => online.Key), outbound);
    }
    else if (p.GameId == 0) Broadcast(outbound);
    else {
      var session = FindSession(p.GameId, accountId);
      if (session == null || session.PlayerIdOfAccount(accountId) == 0) return;
      TellPlayers(session, outbound);
      if (!session.Game.Over && TalkOf(session).Answer(session, text) is { } answer) _ = LaterAsync(session.Id, match => Speak(match, answer));
    }
  }

  private void ManageDiplomacyAction(NetworkConnection c, DiplomacyActionPacket p) {
    if (!TryResolveSession(c, p.GameId, out var session, out var playerId, out var check, p.ExpectedTurn)) {
      SendTo(c.Id, new DiplomacyActionFailurePacket { GameId = p.GameId, Result = check });
      return;
    }
    if (p.TargetPlayerId is 0 or > int.MaxValue || p.Action > (byte)DiplomacyAction.BreakPeace) {
      SendTo(c.Id, new DiplomacyActionFailurePacket { GameId = p.GameId, Result = GameActionResult.InvalidParameters });
      return;
    }
    var action = (DiplomacyAction)p.Action;
    var result = session.Game.PerformDiplomacyAction(playerId, (int)p.TargetPlayerId, action);
    if (result != GameActionResult.Ok) {
      SendTo(c.Id, new DiplomacyActionFailurePacket { GameId = p.GameId, Result = result });
      return;
    }
    var newState = (byte)session.Game.GetDiplomacyState(playerId, (int)p.TargetPlayerId);
    BroadcastGameUpdate(session, (_, update) => new DiplomacyActionSuccessPacket {
      GameId = p.GameId, PlayerId = (uint)playerId, TargetPlayerId = p.TargetPlayerId,
      Action = p.Action, NewState = newState, Update = update
    });
  }

  private void ManageGetActiveGames(NetworkConnection c, GetActiveGamesPacket _) {
    var games = _gameManager.Sessions
      .Where(s => !s.Game.Over && s.Game.Settings.AllowSpectators)
      .Select(s => new ActiveGameInfo {
        GameId = s.Id,
        Name = s.Name,
        Turn = s.Game.Turn,
        WorldSize = s.Game.Grid.Size,
        GameMode = (uint)s.Game.Settings.Mode,
        MapType = (uint)s.Game.Settings.MapType,
        PlayerCount = (uint)s.Game.Players.Count,
        AliveCount = (uint)s.Game.Players.Count(p => p.Alive),
        FogEnabled = s.Game.Settings.FogEnabled,
        SpectatorDelayed = s.IsSpectatorDelayed
      })
      .ToList();
    SendTo(c.Id, new ActiveGamesPacket { Games = games });
  }

  private void ManageSpectateGame(NetworkConnection c, SpectateGamePacket p) {
    var session = _gameManager.Look(p.GameId);
    if (session == null) {
      SendTo(c.Id, new GameStatePacket { GameId = p.GameId, Result = GameActionResult.GameNotFound });
      return;
    }
    if (!session.Game.Settings.AllowSpectators) {
      SendTo(c.Id, new GameStatePacket { GameId = p.GameId, Result = GameActionResult.SpectatorsNotAllowed });
      return;
    }
    if (session.PlayerIdOfAccount(AccountId(c)) != 0 && !session.Game.Over) {
      SendTo(c.Id, new GameStatePacket { GameId = p.GameId, Result = GameActionResult.SpectatorsNotAllowed });
      return;
    }
    session.AddSpectator(c.Id);
    SendTo(c.Id, session.BuildSpectatorState());
    if (!session.IsSpectatorDelayed) SendClock(session, [c.Id]);
  }

  private void ManageStopSpectate(NetworkConnection c, StopSpectatePacket p) {
    var session = _gameManager.Look(p.GameId);
    var result = session == null ? GameActionResult.GameNotFound
      : session.RemoveSpectator(c.Id) ? GameActionResult.Ok
      : GameActionResult.NotInGame;
    SendTo(c.Id, new MembershipResultPacket { GameId = p.GameId, Result = result });
  }

  /// <summary>Something that is said at the table: whoever is away hears it when they come back.</summary>
  private void TellPlayers(GameSession session, IPacket packet) {
    BroadcastTo(session.ConnectionIds, packet);
    foreach (var playerId in session.Absent) session.Miss(playerId, packet);
  }

  private void NotifySpectatorsOnTurnAdvance(GameSession session) {
    if (session.RecordSpectatorSnapshot() && session.IsSpectatorDelayed && session.SpectatorConnections.Count > 0)
      BroadcastTo(session.SpectatorConnections, session.BuildSpectatorState());
  }

  private void ManageMapPing(NetworkConnection c, MapPingPacket p) {
    var session = FindSession(p.GameId, AccountId(c));
    if (session == null) return;
    var senderPlayerId = session.PlayerIdOfAccount(AccountId(c));
    if (senderPlayerId == 0 || (uint)p.Tile.X >= session.Game.Grid.Size || (uint)p.Tile.Y >= session.Game.Grid.Size) return;
    if (!session.HasExplored(senderPlayerId, p.Tile)) return;
    var outbound = new MapPingPacket { GameId = p.GameId, SenderId = (uint)senderPlayerId, Tile = p.Tile, PingKind = p.PingKind };
    // In a match with teams what one points at is only for them.
    var team = session.Game[senderPlayerId]?.TeamId ?? 0;
    foreach (var (pid, connId) in session.Connections) {
      if (session.HasExplored(pid, p.Tile) && (team == 0 || session.Game[pid]?.TeamId == team)) SendTo(connId, outbound);
    }
  }

  private void ManageJoinGame(NetworkConnection c, JoinGamePacket p) {
    var session = FindSession(p.GameId, AccountId(c));
    if (session != null && session.Join(AccountId(c), c.Id, out var missed)) {
      var viewerId = session.PlayerIdOf(c.Id);
      if (missed is { Count: > 0 }) {
        SendTo(c.Id, new MissedPacket { GameId = session.Id, Count = (uint)missed.Count });
        SendFrame(c.Id, missed.Then);
        foreach (var parcel in missed.Parcels) SendFrame(c.Id, parcel);
      }
      SendTo(c.Id, viewerId != 0 ? session.BuildState(viewerId) : session.BuildState());
      SendClock(session, [c.Id]);
    }
    else SendTo(c.Id, new GameStatePacket {
      GameId = p.GameId, Result = session == null ? GameActionResult.GameNotFound : GameActionResult.NotInGame
    });
  }

  private void ManageResignGame(NetworkConnection c, ResignGamePacket p) {
    var result = ResolveMember(c, p.GameId, out var session, out var playerId);
    var prevTurn = session?.Game.Turn ?? 0;
    var prevPlayer = session?.Game.CurrentPlayer ?? 0;
    if (result == GameActionResult.Ok) result = session!.Game.Resign(playerId).Result;
    SendTo(c.Id, new MembershipResultPacket { GameId = p.GameId, Result = result });
    if (result != GameActionResult.Ok) return;
    BroadcastGameUpdate(session!, (_, update) => new PlayerEliminatedPacket {
      GameId = session!.Id, PlayerId = (uint)playerId, Update = update
    });
    // Whoever leaves the bots alone wants to know how it went, and not to watch them.
    if (!session!.Game.Over && !IsAnybodyLeft(session) && session.SpectatorConnections.Count == 0 && session.Connections.Keys.All(viewer => viewer == playerId))
      session.Game.Finish();
    if (session.Game.Over) EndGame(session);
    else {
      foreach (var (viewerId, connId) in session.Connections)
        SendTo(connId, session.BuildState(viewerId));
      // Who is next has to hear about it, wherever they are.
      if (session.Game.Turn != prevTurn || session.Game.CurrentPlayer != prevPlayer) TellWhoIsNext(session);
    }
  }

  private void ManageSetName(NetworkConnection connection, SetNamePacket packet) {
    var ok = packet.Name.Length <= 256;
    var name = ok ? packet.Name.Trim() : "";
    ok = ok && name.Length is > 0 and <= 32 && !name.Any(char.IsControl);
    if (ok) {
      var accountId = AccountId(connection);
      Now.Renames[accountId] = name;
      _playerNames[connection.Id] = name;
      _gameManager.Rename(accountId, name);
      List<LobbyData> updated = [];
      _lobbyManager.RenamePlayerInLobbies(accountId, name, updated);
      foreach (var lobby in updated) BroadcastLobby(lobby);
    }
    SendTo(connection.Id, new SetNameResponsePacket { Ok = ok });
  }

  private bool TryBuildLobbyPlayer(NetworkConnection c, uint tribe, out LobbyPlayerData player,
    out LobbyActionResult error, byte teamId = 0) {
    player = null!;
    error = !_playerNames.TryGetValue(c.Id, out var name) ? LobbyActionResult.NotRegistered
      : _gameData.Tribes[(TribeType)tribe] == null || teamId > LobbyRules.MAX_TEAMS ? LobbyActionResult.InvalidParameters
      : LobbyActionResult.Ok;
    if (error != LobbyActionResult.Ok) return false;
    player = new LobbyPlayerData { PlayerId = AccountId(c), Name = name!, Tribe = tribe, TeamId = teamId, Kit = KitOf(AccountId(c)).Kit };
    return true;
  }

  private void ManageCreateLobby(NetworkConnection c, CreateLobbyPacket p) {
    LobbyData? lobby = null;
    var accountId = AccountId(c);
    var accountLobbies = _lobbyManager.Lobbies.Count(l => l.Players.Count > 0 && l.Players[0].PlayerId == accountId);
    var result = !TryBuildLobbyPlayer(c, p.Tribe, out var player, out var error, p.TeamId) ? error
      : _lobbyManager.LobbiesCount >= MAX_LOBBIES || accountLobbies >= MAX_LOBBIES_PER_ACCOUNT
        ? LobbyActionResult.TooManyLobbies
      : _lobbyManager.CreateLobby(p.MaxPlayers, p.WorldSize, player, out lobby, p.TimerMode, p.GameMode, p.MapType,
          p.MapSeed, p.TribeDraftMode, p.FogEnabled, p.AllowSpectators, p.SpectatorDelay, p.Teams, (HouseRules)p.House);
    SendTo(c.Id, new CreateLobbyResponsePacket { Result = result, LobbyId = lobby?.Id ?? 0 });
    if (lobby != null) BroadcastLobby(lobby);
  }

  private void ManageJoinLobby(NetworkConnection c, JoinLobbyPacket p) {
    var result = TryBuildLobbyPlayer(c, p.Tribe, out var player, out var error, p.TeamId)
      ? _lobbyManager.JoinLobby(p.LobbyId, player) : error;
    SendTo(c.Id, new JoinLobbyResponsePacket { Result = result, LobbyId = p.LobbyId });
    BroadcastLobbyIfOk(p.LobbyId, result);
  }
  private void ManageLeaveLobby(NetworkConnection c, LeaveLobbyPacket p) {
    var result = _lobbyManager.LeaveLobby(p.LobbyId, AccountId(c));
    SendTo(c.Id, new LeaveLobbyResponsePacket { Result = result, LobbyId = p.LobbyId });
    if (result != LobbyActionResult.Ok) return;
    if (_lobbyManager[p.LobbyId] is { } lobby) BroadcastLobby(lobby);
    else Broadcast(new LobbyDeletedPacket { LobbyId = p.LobbyId });
  }
  private List<uint> PlayableTribes() => [.. Enum.GetValues<TribeType>().Where(t => _gameData.Tribes[t] != null).Select(t => (uint)t)];
  private void ManageAddBot(NetworkConnection c, AddBotPacket p) {
    var result = _lobbyManager.AddBot(p.LobbyId, AccountId(c), p.Difficulty, p.Tribe, p.TeamId, PlayableTribes(), out var botSlotId);
    SendTo(c.Id, new BotActionResponsePacket { Result = result, LobbyId = p.LobbyId, BotSlotId = botSlotId });
    BroadcastLobbyIfOk(p.LobbyId, result);
  }
  private void ManageRemoveBot(NetworkConnection c, RemoveBotPacket p) {
    var result = _lobbyManager.RemoveBot(p.LobbyId, AccountId(c), p.BotSlotId);
    SendTo(c.Id, new BotActionResponsePacket { Result = result, LobbyId = p.LobbyId, BotSlotId = p.BotSlotId });
    BroadcastLobbyIfOk(p.LobbyId, result);
  }
  private void ManageSetReady(NetworkConnection c, SetReadyPacket p) {
    var result = _lobbyManager.SetReady(p.LobbyId, AccountId(c), p.Ready);
    SendTo(c.Id, new SetReadyResponsePacket { Result = result, LobbyId = p.LobbyId });
    BroadcastLobbyIfOk(p.LobbyId, result);
  }
  /// <summary>Whoever can see a city hears what it's called now; the others will, when they get there.</summary>
  private void ManageRenameCity(NetworkConnection c, RenameCityPacket p) {
    // Some spaces around a name are no reason to say no, but nobody reads a whole book to find that out.
    var name = p.Name.Length <= CityNames.LONGEST * 4 ? p.Name.Trim() : null;
    var (session, playerId) = ((GameSession?)null, 0);
    var result = name == null ? GameActionResult.InvalidParameters : ResolveMember(c, p.GameId, out session, out playerId);
    if (result == GameActionResult.Ok) result = session!.RenameCity(playerId, p.Position, name!);
    // A name that was refused doesn't go back: it might not even fit in the answer.
    var news = new CityRenamedPacket { Result = result, GameId = p.GameId, PlayerId = (uint)playerId, Position = p.Position, Name = result == GameActionResult.Ok ? name! : "" };
    if (result != GameActionResult.Ok) {
      SendTo(c.Id, news);
      return;
    }
    BroadcastTo(session!.Connections.Where(online => online.Key == playerId || session.HasExplored(online.Key, p.Position)).Select(online => online.Value), news);
    if (!session.IsSpectatorDelayed) BroadcastTo(session.SpectatorConnections, news);
  }
  private void ManageSetTeam(NetworkConnection c, SetTeamPacket p) {
    var result = _lobbyManager.SetTeam(p.LobbyId, AccountId(c), p.TeamId);
    SendTo(c.Id, new SetTeamResponsePacket { Result = result, LobbyId = p.LobbyId });
    BroadcastLobbyIfOk(p.LobbyId, result);
  }
  private void ManageSetTribe(NetworkConnection c, SetTribePacket p) {
    var result = Enum.IsDefined((TribeType)p.Tribe) && _gameData.Tribes[(TribeType)p.Tribe] != null
      ? _lobbyManager.SetTribe(p.LobbyId, AccountId(c), p.Tribe)
      : LobbyActionResult.InvalidParameters;
    SendTo(c.Id, new SetTribeResponsePacket { Result = result, LobbyId = p.LobbyId });
    BroadcastLobbyIfOk(p.LobbyId, result);
  }
  private void AnswerHost(NetworkConnection c, ulong lobbyId, LobbyActionResult result) {
    SendTo(c.Id, new HostActionResponsePacket { Result = result, LobbyId = lobbyId });
    BroadcastLobbyIfOk(lobbyId, result);
  }
  private void BroadcastLobbyIfOk(ulong lobbyId, LobbyActionResult result) {
    if (result == LobbyActionResult.Ok && _lobbyManager[lobbyId] is { } lobby) BroadcastLobby(lobby);
  }
  private void BroadcastLobby(LobbyData lobby) => Broadcast(new LobbyUpdatedPacket { Lobby = _lobbyManager.Look(lobby) });
  /// <summary>Tells everybody that somebody has come or gone, if they have a seat somewhere.</summary>
  private void BroadcastPresence(uint accountId) {
    foreach (var lobby in _lobbyManager.Lobbies.Where(l => l[accountId] != null)) BroadcastLobby(lobby);
  }
  private Task ClientDisconnectedAsync(NetworkConnection c) {
    _patience.TryRemove(c.Id, out _);
    if (_cts.IsCancellationRequested) return Task.CompletedTask;
    return WithStateAsync("somebody leaving", () => { DetachConnection(c.Id); return Task.CompletedTask; });
  }
  private void EndGame(GameSession session) {
    var last = session.TakeUpdate();
    session.RecordEnd(last);
    if (session.SpectatorConnections.Count > 0 && session.Game.Settings.FogEnabled && session.Game.Settings.SpectatorDelay)
      BroadcastTo(session.SpectatorConnections, session.BuildSpectatorState());
    var recipients = session.SpectatorConnections.Count > 0
      ? session.ConnectionIds.Concat(session.SpectatorConnections)
      : session.ConnectionIds;
    Speak(session, TalkOf(session).SayGoodbye(session));
    _talks.TryRemove(session.Id, out _);
    _hurried.TryRemove(session.Id, out _);
    BroadcastTo(recipients,
      new GameOverPacket { GameId = session.Id, Winner = (uint)session.Game.Winner, Players = last.Players });
  }

  private void ScheduleBotTurnIfNeeded(GameSession session) {
    if (_cts.IsCancellationRequested || session.Game.Over) return;
    if (session.Game[session.Game.CurrentPlayer] is not { BotDifficulty: > 0, Alive: true }) return;
    var runner = new object();
    if (!_botRunners.TryAdd(session.Id, runner)) return;
    Interlocked.Increment(ref _activeRequests);
    _ = RunBotTurnLoopAsync(session.Id, runner);
  }

  /// <summary>
  /// How long a bot waits before its next move: enough to follow what it does, unless nobody is looking or its clock is
  /// about to run out. Long turns get faster towards the end.
  /// </summary>
  private TimeSpan PauseAfter(GameSession session, BotTurnContext turn, bool isSeen) {
    if (_hurried.ContainsKey(session.Id)) return BotPause < BOT_HURRIED_PAUSE ? BotPause : BOT_HURRIED_PAUSE;
    if (!isSeen || (session.Clock is { Mode: TurnTimerMode.Live } clock &&
                    clock.Remaining(_timeProvider.GetUtcNow()) < BOT_HURRY))
      return BotPause < BOT_UNSEEN_PAUSE ? BotPause : BOT_UNSEEN_PAUSE;
    return turn.ActionsTaken > BOT_PATIENCE ? BotPause / 2 : BotPause;
  }

  /// <summary>Whether there is still a person in the match, and not only bots.</summary>
  private static bool IsAnybodyLeft(GameSession session) => session.Game.Players.Any(player => player is { Alive: true, BotDifficulty: 0 });

  private async Task RunBotTurnLoopAsync(ulong gameId, object runner) {
    void Leave() => _botRunners.TryRemove(new(gameId, runner));
    var ctx = new BotTurnContext();
    var ctxTurn = 0u;
    var ctxBotId = 0;
    try {
      while (!_cts.IsCancellationRequested) {
        var done = false;
        var pause = BotPause;
        await AtTableAsync(gameId, "the move of a bot", () => {
          var session = Take(gameId);
          if (session == null || session.Game.Over ||
              session.Game[session.Game.CurrentPlayer] is not { BotDifficulty: > 0, Alive: true } bot) {
            Leave();
            done = true;
            return Task.CompletedTask;
          }

          // Once the last person is out of it nobody cares how it ends, unless somebody is still watching.
          if (!IsAnybodyLeft(session) &&
              (session.Day != null || (session.Connections.Count == 0 && session.SpectatorConnections.Count == 0))) {
            session.Game.Finish();
            EndGame(session);
            Leave();
            done = true;
            return Task.CompletedTask;
          }

          if (session.Game.Turn != ctxTurn || bot.Id != ctxBotId) {
            ctx = new BotTurnContext();
            ctxTurn = session.Game.Turn;
            ctxBotId = bot.Id;
          }

          BotStepResult step;
          try { step = Brain(session, bot.Id, ctx); }
          catch (Exception e) { throw new LostThreadException(e); }
          var isSeen = step.BuildBroadcastPacket != null && BroadcastGameUpdate(session, step.BuildBroadcastPacket);
          pause = PauseAfter(session, ctx, isSeen);

          if (step.GameOver) {
            EndGame(session);
            Leave();
            done = true;
          }
          else if (step.TurnEnded) {
            NotifySpectatorsOnTurnAdvance(session);
            if (session.Game[session.Game.CurrentPlayer] is not { BotDifficulty: > 0, Alive: true }) {
              Leave();
              _hurried.TryRemove(gameId, out _);
              done = true;
            }
          }
          return Task.CompletedTask;
        });

        if (done || _cts.IsCancellationRequested) break;
        await Task.Delay(pause, _cts.Token);
      }
    }
    catch (OperationCanceledException) { }
    catch (Exception e) {
      Console.Error.WriteLine($"The bot in match {gameId} has stopped playing: {e}");
      Leave();
      // Whatever has confused it would confuse it again, and the others would wait forever. Anything else gets better by itself.
      if (e is LostThreadException)
        await TryAsync($"Going on without the bot in match {gameId}", () => EndTurnAsync(gameId, ctxTurn, ctxBotId));
    }
    finally {
      Leave();
      Interlocked.Decrement(ref _activeRequests);
    }
  }

  /// <summary>Ends the turn of somebody who can't do it, if it's still theirs.</summary>
  private Task EndTurnAsync(ulong gameId, uint turn, int playerId) => AtTableAsync(gameId, "the end of a turn", () => {
    if (Take(gameId) is { Game.Over: false } session && (session.Game.Turn, session.Game.CurrentPlayer) == (turn, playerId)) {
      session.Game.EndTurn(playerId);
      TellWhoIsNext(session);
    }
    return Task.CompletedTask;
  });

  /// <summary>A bot doesn't know any more what it was doing. The step that it was in has never happened.</summary>
  private sealed class LostThreadException(Exception reason) : Exception("A bot has lost the thread", reason);

  /// <summary>Does something that can go wrong without anybody else having to suffer for it.</summary>
  private static async Task TryAsync(string what, Func<Task> action) {
    try { await action(); }
    catch (Exception e) when (e is not OperationCanceledException) {
      Console.Error.WriteLine($"{what} has failed, and it's as if nobody had tried: {e}");
    }
  }

  private async Task GoAroundAsync(CancellationToken ct) {
    using var timer = new PeriodicTimer(RoundInterval);
    try {
      while (await timer.WaitForNextTickAsync(ct)) await LookAroundAsync();
    }
    catch (OperationCanceledException) { }
  }

  /// <summary>
  /// What nobody asks for, and has to be done all the same: matches begin, tables that everybody has left go away, bots that have fallen
  /// asleep wake up, and clocks ring. Whatever goes wrong at one table is no reason to leave out the others.
  /// </summary>
  private async Task LookAroundAsync() {
    foreach (var table in await StartingTablesAsync()) await TryAsync("Beginning a match", () => BeginMatchAsync(table));
    List<ulong> late = [];
    await TryAsync("Looking after the tables", () => WithStateAsync("the round of the tables", () => {
      var now = _timeProvider.GetUtcNow();
      foreach (var id in _lobbyManager.RemoveAbandoned(now)) Broadcast(new LobbyDeletedPacket { LobbyId = id });
      foreach (var session in _gameManager.Sessions) ScheduleBotTurnIfNeeded(session);
      late = [.. _gameManager.Sessions.Where(session => IsLate(session, now)).Select(session => session.Id)];
      return Task.CompletedTask;
    }));
    // Whoever sits down at a table looks at the clock first.
    foreach (var id in late) await TryAsync($"The clock of match {id}", () => AtTableAsync(id, "a clock", () => Task.CompletedTask));
  }

  /// <summary>The tables whose matches are about to begin, as they are written down.</summary>
  private async Task<List<string>> StartingTablesAsync() {
    await _room.EnterAsync(_cts.Token);
    try { return [.. _lobbyManager.Lobbies.Where(lobby => lobby.Starting).Select(Write)]; }
    finally { _room.Leave(); }
  }

  /// <summary>
  /// Lays out a match, and lets it begin. The first part takes a while, and nobody has to wait for it: at a table that is about to begin
  /// nobody can change anything but their name, and then it's laid out once more in the next round.
  /// </summary>
  private async Task BeginMatchAsync(string table) {
    var lobby = Read<LobbyData>(table);
    GameSession? match = null;
    try { match = await GameManager.LayAsync(lobby, _gameData); }
    catch (Exception e) {
      Console.Error.WriteLine($"The match of table {lobby.Id} can't be laid out, and its people have to agree on something else: {e}");
    }
    await WithStateAsync("a match that begins", () => {
      var now = _lobbyManager.Lobbies.FirstOrDefault(other => other.Id == lobby.Id);
      if (now == null || Write(now) != table) return Task.CompletedTask;
      if (match != null) SitDown(_lobbyManager.Begin(lobby.Id), match);
      else BroadcastLobby(_lobbyManager.CallOff(lobby.Id));
      return Task.CompletedTask;
    });
  }

  /// <summary>Everybody at a table moves on to the match that has been laid out for them.</summary>
  private void SitDown(LobbyData lobby, GameSession session) {
    // Whoever is in the middle of another match stays there, and is called when it's their turn like everybody who is away.
    // At home the same person can be in two windows: any of them will do.
    var online = new Dictionary<uint, uint>();
    foreach (var (connection, account) in _authenticated) {
      if (!_gameManager.IsWatching(connection)) online[account] = connection;
    }
    var connectionIds = lobby.Players.Where(p => online.ContainsKey(p.PlayerId)).Select(p => online[p.PlayerId]).ToList();
    var seated = _authenticated.Where(p => lobby[p.Value] != null).Select(p => p.Key).ToList();
    _gameManager.Open(session, online, _timeProvider.GetUtcNow());
    Console.WriteLine($"Starting game for lobby {lobby.Id} with {lobby.PlayersCount} players");
    BroadcastTo(seated, new GameStartedPacket { LobbyId = lobby.Id, Players = lobby.Players });
    foreach (var connId in connectionIds) {
      var viewerId = session.PlayerIdOf(connId);
      SendTo(connId, viewerId != 0 ? session.BuildState(viewerId) : session.BuildState());
    }
    SendClock(session, connectionIds);
    CallBack(session, session.Game.CurrentPlayer);
    ScheduleBotTurnIfNeeded(session);
    Broadcast(new LobbyDeletedPacket { LobbyId = lobby.Id });
  }

  private bool TryResolveSession(NetworkConnection connection, ulong gameId,
    [NotNullWhen(true)] out GameSession? session, out int playerId, out GameActionResult result, uint? expectedTurn = null) {
    var accountId = AccountId(connection);
    session = FindSession(gameId, accountId);
    if (session == null) {
      playerId = 0;
      result = GameActionResult.GameNotFound;
      return false;
    }
    var memberPlayerId = session.PlayerIdOfAccount(accountId);
    if (memberPlayerId == 0) {
      playerId = 0;
      result = GameActionResult.NotInGame;
      return false;
    }
    if (session.Game.Over) {
      if (expectedTurn.HasValue) {
        playerId = memberPlayerId;
        result = GameActionResult.GameOver;
        return false;
      }
      session.Join(accountId, connection.Id);
    }
    playerId = session.PlayerIdOf(connection.Id);
    result = playerId == 0 ? GameActionResult.NotInGame
      : expectedTurn.HasValue && expectedTurn.Value != session.Game.Turn &&
        (session.Clock?.Mode == TurnTimerMode.Live || expectedTurn.Value != 0) ? GameActionResult.InvalidParameters
      : GameActionResult.Ok;
    return result == GameActionResult.Ok;
  }

  private void ManageResolveOverdueTurn(NetworkConnection c, ResolveOverdueTurnPacket p) {
    var now = _timeProvider.GetUtcNow();
    var result = ResolveMember(c, p.GameId, out var session, out var playerId);
    if (result == GameActionResult.Ok) {
      result = session!.Game.Over ? GameActionResult.GameOver
        : !session.Game[playerId]!.Alive ? GameActionResult.PlayerEliminated
        : session.Game.CurrentPlayer == playerId || session.Game.Turn != p.ExpectedTurn ||
          session.Game.CurrentPlayer != p.ExpectedPlayer || session.Clock?.Mode != TurnTimerMode.Daily ||
          !session.Clock.IsExpired(now) ? GameActionResult.InvalidParameters : GameActionResult.Ok;
    }
    if (result == GameActionResult.Ok) AdvanceExpired(session!, p.Kick, now);
    SendTo(c.Id, new MembershipResultPacket { GameId = p.GameId, Result = result });
  }

  private static (int Cities, int Units) ClockBonus(GameSession s, int playerId) =>
    ((int)s.Game.OwnedCities(playerId), s.Game.Troops.Troops().Count(t => t.Troop.Player == playerId));
  private void SendClock(GameSession session, IEnumerable<uint> recipients) {
    if (session.Clock?.DeadlineUtc is not { } deadline || session.Game.Over) return;
    BroadcastTo(recipients, new GameClockPacket {
      GameId = session.Id, TimerMode = (uint)session.Clock.Mode, PlayerId = (uint)session.Game.CurrentPlayer,
      DeadlineUnixMilliseconds = deadline.ToUnixTimeMilliseconds(),
      ServerUnixMilliseconds = _timeProvider.GetUtcNow().ToUnixTimeMilliseconds()
    });
  }
  private void EvictUnauthenticated(DateTimeOffset now) {
    foreach (var (id, since) in _unauthenticatedSince.ToArray()) {
      if (now - since < _unauthenticatedTimeout) continue;
      _unauthenticatedSince.Remove(id);
      Now.Outbox.Add(() => _server.CloseConnection(id));
    }
  }

  /// <summary>Whoever has run out of time has had their turn, also when nobody has looked at the clock in the meantime.</summary>
  private void ProcessTimer(GameSession session, DateTimeOffset now) {
    if (!IsLate(session, now)) return;
    Take(session.Id);
    while (IsLate(session, now)) AdvanceExpired(session, false, session.Clock!.DeadlineUtc!.Value);
  }
  private static bool IsLate(GameSession session, DateTimeOffset now) => !session.Game.Over && session.Clock is { Mode: TurnTimerMode.Live } clock && clock.IsExpired(now);
  private static IEnumerable<uint> ClockRecipients(GameSession session) =>
    !session.IsSpectatorDelayed && session.SpectatorConnections.Count > 0
      ? session.ConnectionIds.Concat(session.SpectatorConnections)
      : session.ConnectionIds;

  private void AdvanceExpired(GameSession session, bool kick, DateTimeOffset at) {
    var clock = session.Clock!;
    var playerId = session.Game.CurrentPlayer;
    var (cities, units) = ClockBonus(session, playerId);
    var eliminated = (kick ? clock.Kick(at) : clock.Skip(cities, units, at)) == TurnClockDecision.Eliminated;
    var result = eliminated ? session.Game.Resign(playerId) : session.Game.EndTurn(playerId);
    if (result.Result != GameActionResult.Ok) throw new InvalidOperationException("Clock and game disagree on the current turn");
    if (eliminated) BroadcastGameUpdate(session, (_, update) => new PlayerEliminatedPacket {
      GameId = session.Id, PlayerId = (uint)playerId, Update = update
    });
    if (session.Game.Over) EndGame(session);
    else {
      clock.Begin(session.Game.CurrentPlayer, at);
      BroadcastGameUpdate(session, (_, update) => new TurnStartedPacket {
        GameId = session.Id, Turn = session.Game.Turn, PlayerId = (uint)session.Game.CurrentPlayer, Update = update
      });
      NotifySpectatorsOnTurnAdvance(session);
      SendClock(session, ClockRecipients(session));
      ScheduleBotTurnIfNeeded(session);
    }
  }

  private void SynchronizeClock(GameSession session, DateTimeOffset now) {
    if (session.Clock is not { Running: true } clock || (!session.Game.Over && clock.ActivePlayer == session.Game.CurrentPlayer)) return;
    Take(session.Id);
    var (cities, units) = ClockBonus(session, clock.ActivePlayer);
    clock.Complete(cities, units, now);
    if (session.Game.Over) return;
    clock.Begin(session.Game.CurrentPlayer, now);
    SendClock(session, ClockRecipients(session));
  }

  public void Dispose() {
    Stop();
    _cts.Dispose();
    _server?.Dispose();
    _certificate?.Dispose();
    _store.Dispose();
    _room.Dispose();
    GC.SuppressFinalize(this);
  }
}
