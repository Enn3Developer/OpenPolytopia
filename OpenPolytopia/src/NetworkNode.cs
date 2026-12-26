namespace OpenPolytopia;

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Common.Network;
using Common.Network.Packets;
using Godot;

/// <summary>Manages the shared server connection and dispatches incoming packets on the main thread.</summary>
[GlobalClass]
public partial class NetworkNode : Node {
  public static NetworkNode? Instance { get; private set; }
  public static bool PendingRematch { get; set; }
  /// <summary>The match of the day, as the server has told it last: in the lobby, but the match has to know it too.</summary>
  public DailyPacket? Daily => _daily;
  /// <summary>The table of the last match that started, for those who want another one like it.</summary>
  public static LobbyData? LastTable { get; private set; }
  public const int MIN_USERNAME_LENGTH = 3, MAX_USERNAME_LENGTH = 32;
  public const int MIN_PASSWORD_LENGTH = 12, MAX_PASSWORD_LENGTH = 128;

  private static readonly TimeSpan RECONNECT_DELAY = TimeSpan.FromSeconds(3);
  private static readonly TimeSpan SRV_TIMEOUT = TimeSpan.FromMilliseconds(2500);
  private static readonly IPAddress[] FALLBACK_DNS_SERVERS = [
    IPAddress.Parse("1.1.1.1"),
    IPAddress.Parse("8.8.8.8"),
  ];
  private static readonly System.Net.Http.HttpClient SRV_HTTP_CLIENT = new() { Timeout = Timeout.InfiniteTimeSpan };
  private const string SRV_PREFIX = "_openpolytopia._tcp.";
  private const string HOST_ENV = "OPENPOLYTOPIA_SERVER_HOST", PORT_ENV = "OPENPOLYTOPIA_SERVER_PORT";
  private const string HOST_ARG = "--server-host", PORT_ARG = "--server-port";

  private static ClientConnection? _connection;
  private static readonly List<LobbyData> _lobbies = [];
  private static readonly List<MyGameInfo> _myGames = [];
  /// <summary>How far the clock of the server is ahead of the one that counts since the game started.</summary>
  private static long _serverClock;
  private static readonly HashSet<ulong> _closingGameIds = [];
  private static GameStatePacket? _activeGameState;
  private static GameClockPacket? _activeGameClock;
  private static DailyPacket? _daily;
  /// <summary>What the player has missed of the match that is opening: while it comes, and until somebody shows it.</summary>
  private static MissedNews? _gathering, _missed;
  /// <summary>Whose game this is, while somebody else is sitting in front of the same computer.</summary>
  private static (uint AccountId, string Name)? _owner;
  private static ServerAddress? _server;
  private static Profile? _profile;
  /// <summary>Whether the player went back to the profiles: until one of them is chosen, nobody connects.</summary>
  private static bool _away;
  /// <summary>Whether that is because somebody has come in with the same account from somewhere else.</summary>
  private static bool _elsewhere;
  private static bool _connecting;
  private static int _connectGeneration;
  private static int _disconnectedFlag;
  private static DateTime _reconnectAt = DateTime.MaxValue;
  private static ulong _resumeAt = ulong.MaxValue;
  private static bool _handshakeDone, _authenticated, _loggingOut, _authInFlight, _retryable, _resuming, _incompatible;
  /// <summary>What has been tried so far to get in at home, where nobody has to know a password.</summary>
  private static int _knocks;
  private static uint _connectionId, _accountId;
  private static string _accountName = "";
  /// <summary>Username of whoever is logging in with a password.</summary>
  private static string? _requestedName, _username;
  private static IPacket? _pendingAuth;
  private readonly PacketDispatcher<NetworkNode> _dispatcher = new();

  [Export] public bool AutoConnect { get; set; } = true;

  public bool AuthenticationRetryable => _retryable;
  /// <summary>Whether the server refused the last connection because it speaks another version of the game.</summary>
  public bool Incompatible => _incompatible;
  /// <summary>Whether the same account has come in from another window, or from another computer. Coming back is up to the player: two games would pull the same chair forever.</summary>
  public bool IsElsewhere => _elsewhere;
  public uint ConnectionId => _connectionId;
  public uint PlayerId => _accountId;
  public string AccountName => _accountName;
  public bool Connected => _handshakeDone;
  /// <summary>Whether there is a connection, or somebody is trying to get one right now.</summary>
  public bool Reaching => _connecting || _connection != null;
  public bool Authenticated => _authenticated;

  /// <summary>Where the game connects.</summary>
  public ServerAddress Server => _server ?? ServerAddress.Official;
  /// <summary>Who is playing, or on the way to. Nobody while the player is choosing, or writing the name of a new one.</summary>
  public Profile? Profile => _profile;
  /// <summary>Whether everything happens on this computer, without anybody else.</summary>
  public bool AtHome => Server.IsHere;
  /// <summary>Whether it is not even trying to connect, because the player is choosing a profile.</summary>
  public bool Away => _away;

  public GameStatePacket? ActiveGameState {
    get => _activeGameState;
    private set => _activeGameState = value;
  }
  public GameClockPacket? ActiveGameClock {
    get => _activeGameClock;
    private set => _activeGameClock = value;
  }
  public ulong ActiveGameId => ActiveGameState?.GameId ?? 0;
  /// <summary>Whether the match on screen has just gone from one player to another, at the same computer.</summary>
  public static bool JustSatDown { get; set; }
  public IReadOnlyList<LobbyData> Lobbies => _lobbies;
  /// <summary>The matches that this account is playing.</summary>
  public IReadOnlyList<MyGameInfo> MyGames => _myGames;
  /// <summary>How long whoever is playing still has, if there is a limit.</summary>
  public static TimeSpan? TimeLeft(MyGameInfo game) =>
    game.DeadlineUnixMilliseconds == 0 ? null : TimeSpan.FromMilliseconds(game.DeadlineUnixMilliseconds - _serverClock - (long)Time.GetTicksMsec());

  public event Action? OnLobbiesChanged, OnMyGamesChanged, OnConnected, OnDisconnected;
  public event Action<bool>? OnNameSet, OnAuthenticated;
  public event Action<GameStatePacket>? OnGameState;
  public event Action<MembershipResultPacket>? OnMembershipResult;
  public event Action<GameClockPacket>? OnGameClock;
  public event Action<ulong>? OnGameChanged;
  public event Action<string, GameActionResult>? OnActionResult;
  public event Action<TroopMovedPacket>? OnTroopMoved;
  public event Action<CombatPacket>? OnCombat;
  public event Action<TroopTrainedPacket>? OnTroopTrained;
  public event Action<LandChangedPacket>? OnLandChanged;
  public event Action<TechResearchedPacket>? OnTechResearched;
  public event Action<BuildingBuiltPacket>? OnBuildingBuilt;
  public event Action<CityCapturedPacket>? OnCityCaptured;
  public event Action<TurnStartedPacket>? OnTurnStarted;
  public event Action<PlayerEliminatedPacket>? OnPlayerEliminated;
  public event Action<GameOverPacket>? OnGameOver;
  public event Action<CityRewardChosenPacket>? OnCityRewardChosen;
  public event Action<TileActionAppliedPacket>? OnTileActionApplied;
  public event Action<ChatMessagePacket>? OnChatMessage;
  public event Action<MapPingPacket>? OnMapPing;
  public event Action<ReactionPacket>? OnReaction;
  public event Action<CityRenamedPacket>? OnCityRenamed;
  public event Action<AdvicePacket>? OnAdvice;
  /// <summary>It's the turn of whoever is here, in a match that isn't on screen.</summary>
  public event Action<YourTurnPacket>? OnCalledBack;
  public event Action<LobbyActionResult, ulong>? OnLobbyCreated, OnLobbyJoined, OnLobbyLeft, OnReadySet;
  public event Action<GameStartedPacket>? OnGameStarted;
  public event Action<DiplomacyActionSuccessPacket>? DiplomacyActionSucceeded;
  public event Action<DiplomacyActionFailurePacket>? DiplomacyActionFailed;
  public event Action<SetTeamResponsePacket>? SetTeamResponded;
  public event Action<SetTribeResponsePacket>? SetTribeResponded;
  public event Action<ActiveGamesPacket>? ActiveGamesReceived;
  public event Action<BotActionResponsePacket>? BotActionResponded;
  public event Action<HostActionResponsePacket>? HostActionResponded;
  public event Action<LeaderboardPacket>? LeaderboardReceived;
  /// <summary>Somebody else is in front of the computer now.</summary>
  public event Action<ulong>? OnSatDown;
  public event Action<DailyPacket>? OnDaily;
  public event Action<DailyReadyPacket>? OnDailyReady;
  public event Action<MatchHistoryPacket>? MatchHistoryReceived;
  public event Action<MatchReplayPacket>? MatchReplayReceived;

  public NetworkNode() {
    void On<T>(Action<T> handler) where T : IPacket => _dispatcher.Register<T>((_, p) => handler(p));
    void OnGame<T>(Func<T, ulong> id, Action<T> notify) where T : IPacket => On<T>(p => {
      notify(p);
      OnGameChanged?.Invoke(id(p));
    });

    On<HandshakeResponsePacket>(ManageHandshakeResponse);
    On<SetNameResponsePacket>(p => {
      if (p.Ok) _accountName = _requestedName ?? _accountName;
      OnNameSet?.Invoke(p.Ok);
    });
    On<GetLobbiesResponsePacket>(p => ReplaceList(_lobbies, p.Lobbies, OnLobbiesChanged));
    On<CreateLobbyResponsePacket>(p => OnLobbyCreated?.Invoke(p.Result, p.LobbyId));
    On<JoinLobbyResponsePacket>(p => OnLobbyJoined?.Invoke(p.Result, p.LobbyId));
    On<LeaveLobbyResponsePacket>(p => OnLobbyLeft?.Invoke(p.Result, p.LobbyId));
    On<SetReadyResponsePacket>(p => OnReadySet?.Invoke(p.Result, p.LobbyId));
    On<LobbyUpdatedPacket>(ManageLobbyUpdated);
    On<LobbyDeletedPacket>(p => { if (_lobbies.RemoveAll(l => l.Id == p.LobbyId) > 0) OnLobbiesChanged?.Invoke(); });
    On<GameStartedPacket>(p => {
      LastTable = _lobbies.FirstOrDefault(lobby => lobby.Id == p.LobbyId) ?? LastTable;
      OnGameStarted?.Invoke(p);
      RefreshMyGames();
    });
    On<AuthenticationPacket>(ManageAuthentication);
    On<MyGamesPacket>(p => {
      _serverClock = p.ServerUnixMilliseconds - (long)Time.GetTicksMsec();
      ReplaceList(_myGames, p.Games, OnMyGamesChanged);
    });
    On<GameStatePacket>(p => {
      if (p.Result == GameActionResult.Ok) {
        if (_activeGameClock != null && _activeGameClock.GameId != p.GameId) _activeGameClock = null;
        ActiveGameState = p;
        if (_gathering != null) _gathering.Now = p;
        (_missed, _gathering) = (_gathering, null);
      }
      OnGameState?.Invoke(p);
    });
    On<MembershipResultPacket>(p => {
      if (_closingGameIds.Remove(p.GameId) && p.Result == GameActionResult.Ok && p.GameId == ActiveGameId) ClearActiveGame();
      OnMembershipResult?.Invoke(p);
      RefreshMyGames();
    });
    On<GameClockPacket>(p => {
      if (ActiveGameId == 0 || p.GameId == ActiveGameId) ActiveGameClock = p;
      OnGameClock?.Invoke(p);
    });
    On<MoveTroopResponsePacket>(p => OnActionResult?.Invoke("Move", p.Result));
    On<AttackResponsePacket>(p => OnActionResult?.Invoke("Attack", p.Result));
    On<TrainTroopResponsePacket>(p => OnActionResult?.Invoke("Train", p.Result));
    On<ResearchTechResponsePacket>(p => OnActionResult?.Invoke("Research", p.Result));
    On<BuildResponsePacket>(p => OnActionResult?.Invoke("Build", p.Result));
    On<CaptureResponsePacket>(p => OnActionResult?.Invoke("Capture", p.Result));
    On<EndTurnResponsePacket>(p => OnActionResult?.Invoke("EndTurn", p.Result));
    On<ChooseCityRewardResponsePacket>(p => OnActionResult?.Invoke("Reward", p.Result));
    On<TileActionResponsePacket>(p => OnActionResult?.Invoke("Action", p.Result));
    OnGame<TroopMovedPacket>(p => p.GameId, p => OnTroopMoved?.Invoke(p));
    OnGame<CombatPacket>(p => p.GameId, p => OnCombat?.Invoke(p));
    OnGame<TroopTrainedPacket>(p => p.GameId, p => OnTroopTrained?.Invoke(p));
    OnGame<TechResearchedPacket>(p => p.GameId, p => OnTechResearched?.Invoke(p));
    OnGame<LandChangedPacket>(p => p.GameId, p => OnLandChanged?.Invoke(p));
    OnGame<BuildingBuiltPacket>(p => p.GameId, p => OnBuildingBuilt?.Invoke(p));
    OnGame<CityCapturedPacket>(p => p.GameId, p => OnCityCaptured?.Invoke(p));
    OnGame<TurnStartedPacket>(p => p.GameId, p => OnTurnStarted?.Invoke(p));
    OnGame<PlayerEliminatedPacket>(p => p.GameId, p => OnPlayerEliminated?.Invoke(p));
    OnGame<GameOverPacket>(p => p.GameId, p => OnGameOver?.Invoke(p));
    OnGame<CityRewardChosenPacket>(p => p.GameId, p => OnCityRewardChosen?.Invoke(p));
    OnGame<TileActionAppliedPacket>(p => p.GameId, p => OnTileActionApplied?.Invoke(p));
    On<ChatMessagePacket>(p => OnChatMessage?.Invoke(p));
    On<MapPingPacket>(p => OnMapPing?.Invoke(p));
    On<ReactionPacket>(p => OnReaction?.Invoke(p));
    On<CityRenamedPacket>(p => OnCityRenamed?.Invoke(p));
    On<YourTurnPacket>(p => {
      if (p.GameId == ActiveGameId) return;
      RefreshMyGames();
      OnCalledBack?.Invoke(p);
    });
    On<AdvicePacket>(p => OnAdvice?.Invoke(p));
    OnGame<DiplomacyActionSuccessPacket>(p => p.GameId, p => DiplomacyActionSucceeded?.Invoke(p));
    On<DiplomacyActionFailurePacket>(p => { DiplomacyActionFailed?.Invoke(p); OnActionResult?.Invoke("Diplomacy", p.Result); });
    On<SetTeamResponsePacket>(p => SetTeamResponded?.Invoke(p));
    On<SetTribeResponsePacket>(p => SetTribeResponded?.Invoke(p));
    On<ActiveGamesPacket>(p => ActiveGamesReceived?.Invoke(p));
    On<BotActionResponsePacket>(p => BotActionResponded?.Invoke(p));
    On<HostActionResponsePacket>(p => HostActionResponded?.Invoke(p));
    On<LeaderboardPacket>(p => LeaderboardReceived?.Invoke(p));
    On<DailyPacket>(p => {
      _daily = p;
      OnDaily?.Invoke(p);
    });
    On<DailyReadyPacket>(p => {
      if (_daily != null) _daily.GameId = p.GameId;
      OnDailyReady?.Invoke(p);
    });
    On<ElsewherePacket>(_ => {
      (_profile, _away, _elsewhere) = (null, true, true);
      Disconnect();
      OnDisconnected?.Invoke();
    });
    On<MissedPacket>(p => _gathering = new MissedNews(p.GameId, p.Count));
    On<SatDownPacket>(p => {
      _owner ??= (_accountId, _accountName);
      (_accountId, _accountName) = (p.AccountId, p.Name);
      if (_accountId == _owner.Value.AccountId) _owner = null;
      if (_profile is { } host && MySet.SitDown(_owner == null ? host : host with { Name = p.Name }, p.Kit, p.KitChangedAt) is { } painted) SendKit(painted.Kit, painted.ChangedAt);
      OnSatDown?.Invoke(p.GameId);
    });
    On<MatchHistoryPacket>(p => MatchHistoryReceived?.Invoke(p));
    On<MatchReplayPacket>(p => MatchReplayReceived?.Invoke(p));
    ListenAboutMedals();
  }

  public override void _EnterTree() {
    base._EnterTree();
    Instance = this;
    ChooseServer();
    if (AutoConnect && _connection == null && !_away) ConnectToServer();
  }
  public override void _ExitTree() {
    base._ExitTree();
    if (Instance == this) Instance = null;
  }

  public override void _PhysicsProcess(double delta) {
    if (Instance != this) return;
    if (_handshakeDone && !_authenticated && !_authInFlight && _profile is { NeedsPassword: false } waiting && Time.GetTicksMsec() >= _resumeAt) {
      _resumeAt = ulong.MaxValue;
      _resuming = _authInFlight = true;
      Send(new ResumeSessionPacket { Token = waiting.Token });
    }
    var connection = _connection;
    if (connection == null) {
      if (Volatile.Read(ref _disconnectedFlag) != 0 && Interlocked.Exchange(ref _disconnectedFlag, 0) == 1) {
        ResetSessionState();
        OnDisconnected?.Invoke();
      }
      if (AutoConnect && DateTime.UtcNow >= _reconnectAt) ConnectToServer();
      return;
    }
    while (connection.IncomingPackets.TryDequeue(out var packet)) {
      if (_gathering?.Take(packet) == true) continue;
      if (!_dispatcher.Dispatch(this, packet)) GD.PushError($"Unhandled {packet.GetType().Name} from the server");
      if (_connection != connection) return;
    }
    if (Volatile.Read(ref _disconnectedFlag) != 0 && Interlocked.Exchange(ref _disconnectedFlag, 0) == 1) {
      DropConnection(DateTime.UtcNow + RECONNECT_DELAY);
      OnDisconnected?.Invoke();
    }
  }

  public void ConnectToServer() {
    if (_connection != null) return;
    var server = Server;
    if (server.IsHere) {
      _reconnectAt = DateTime.UtcNow + RECONNECT_DELAY;
      _connecting = true;
      _ = ConnectHomeAsync(Interlocked.Increment(ref _connectGeneration));
      return;
    }
    var (host, port) = (server.Host, server.Port ?? NetworkConstants.DEFAULT_PORT);
    var allowSrv = server.Port == null && !IsDirectHost(host);
    _reconnectAt = DateTime.UtcNow + (allowSrv ? SRV_TIMEOUT + RECONNECT_DELAY : RECONNECT_DELAY);
    var generation = Interlocked.Increment(ref _connectGeneration);
    _connecting = true;
    _ = ConnectToServerAsync(host, port, allowSrv, generation);
  }
  /// <summary>Goes to the server of a profile, and in with it: there is no need for the password if the token is still good.</summary>
  public void Open(Profile profile) => Go(profile.Server, profile);
  /// <summary>Goes to a server without being anybody yet.</summary>
  public void ConnectTo(ServerAddress server) => Go(server, null);

  private void Go(ServerAddress server, Profile? profile) {
    // Whatever was wrong with the last server has nothing to do with this one.
    (_server, _profile, _away, _incompatible, _elsewhere) = (server, profile, false, false, false);
    ForgetThePast();
    DropConnection(DateTime.MaxValue);
    if (!server.IsHere) HomeServer.Close();
    Interlocked.Exchange(ref _disconnectedFlag, 0);
    ConnectToServer();
  }
  /// <summary>Leaves the server without logging out, to choose another profile.</summary>
  public void Leave() {
    (_profile, _away) = (null, true);
    MySet.Leave();
    ForgetThePast();
    Disconnect();
    HomeServer.Close();
  }
  public void Disconnect() {
    DropConnection(DateTime.MaxValue);
    Interlocked.Exchange(ref _disconnectedFlag, 0);
  }
  public void ClearActiveGame() {
    ActiveGameState = null;
    ActiveGameClock = null;
  }

  public static bool IsValidUsername(string username) =>
    username.Length is >= MIN_USERNAME_LENGTH and <= MAX_USERNAME_LENGTH &&
    username.All(c => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9') or '_');
  public static bool IsValidPassword(string password) =>
    password.Length is >= MIN_PASSWORD_LENGTH and <= MAX_PASSWORD_LENGTH;
  public void Register(string username, string password) =>
    StartAuth(new RegisterAccountPacket { Username = username, Password = password });
  public void Login(string username, string password) =>
    StartAuth(new LoginPacket { Username = username, Password = password });
  public void Logout() {
    Send(new LogoutPacket());
    LoseToken();
    _loggingOut = true;
    ClearAccountData();
    _authInFlight = false;
    _resumeAt = ulong.MaxValue;
  }
  public new void SetName(string name) {
    _requestedName = name;
    Send(new SetNamePacket { Name = name });
  }

  public void RefreshLobbies() => Send(new GetLobbiesPacket());
  public void RefreshMyGames() => Send(new GetMyGamesPacket());
  /// <summary>Whose turn it is in a match that isn't on screen, in a sentence.</summary>
  public string CallFor(YourTurnPacket call) => $"It's {(call.PlayerName.Equals(AccountName, StringComparison.OrdinalIgnoreCase) ? "your" : $"{call.PlayerName}'s")} turn in {call.GameName}";
  public void OpenGame(ulong gameId) => Send(new JoinGamePacket { GameId = gameId });
  /// <summary>
  /// What the player has missed of a match up to that moment, only once. If the connection comes and goes there can be another
  /// moment still to come, with a story of its own.
  /// </summary>
  public MissedNews? TakeMissed(GameStatePacket now) {
    ArgumentNullException.ThrowIfNull(now);
    if (_missed is not { Then: not null } news || news.GameId != now.GameId || (news.Now ?? now) != now) return null;
    _missed = null;
    return news;
  }

  /// <summary>Gives the computer to another player of the match.</summary>
  public void SitDown(ulong gameId, uint playerId) => Send(new SitDownPacket { GameId = gameId, PlayerId = playerId });
  /// <summary>Whoever the game belongs to is back in front of it.</summary>
  public void SitBack() {
    if (_owner is not { } owner) return;
    // The server only confirms it: nobody has to wait for the answer.
    ((_accountId, _accountName), _owner) = (owner, null);
    Send(new SitDownPacket());
  }
  /// <summary>Gives a seat to somebody at this computer.</summary>
  public void SeatFriend(ulong lobbyId, string name, uint tribe = uint.MaxValue) => Send(new SeatFriendPacket { LobbyId = lobbyId, Name = name, Tribe = tribe });
  public void CloseGame(ulong gameId) {
    _closingGameIds.Add(gameId);
    Send(new LeaveGamePacket { GameId = gameId });
  }
  public void ResignGame(ulong gameId) => Send(new ResignGamePacket { GameId = gameId });
  public void RequestGameState(ulong gameId) => Send(new GetGameStatePacket { GameId = gameId });
  public void MoveTroop(ulong gameId, uint expectedTurn, Vector2I from, Vector2I to) =>
    Send(new MoveTroopPacket { GameId = gameId, ExpectedTurn = expectedTurn, From = from, To = to });
  public void Attack(ulong gameId, uint expectedTurn, Vector2I from, Vector2I target) =>
    Send(new AttackPacket { GameId = gameId, ExpectedTurn = expectedTurn, From = from, Target = target });
  public void TrainTroop(ulong gameId, uint expectedTurn, Vector2I city, TroopType troopType) =>
    Send(new TrainTroopPacket { GameId = gameId, ExpectedTurn = expectedTurn, City = city, TroopType = (uint)troopType });
  public void ResearchTech(ulong gameId, uint expectedTurn, string techId) =>
    Send(new ResearchTechPacket { GameId = gameId, ExpectedTurn = expectedTurn, TechId = techId });
  public void Build(ulong gameId, uint expectedTurn, Vector2I position, BuildingType building) =>
    Send(new BuildPacket { GameId = gameId, ExpectedTurn = expectedTurn, Position = position, Building = (uint)building });
  public void Capture(ulong gameId, uint expectedTurn, Vector2I position) =>
    Send(new CapturePacket { GameId = gameId, ExpectedTurn = expectedTurn, Position = position });
  public void EndTurn(ulong gameId, uint expectedTurn) =>
    Send(new EndTurnPacket { GameId = gameId, ExpectedTurn = expectedTurn });
  /// <summary>Tells the bots to play faster until it's somebody's turn.</summary>
  public void Hurry(ulong gameId) => Send(new HurryPacket { GameId = gameId });
  public void ChooseCityReward(ulong gameId, uint expectedTurn, Vector2I position, uint choice) =>
    Send(new ChooseCityRewardPacket { GameId = gameId, ExpectedTurn = expectedTurn, Position = position, Choice = choice });
  /// <param name="gameId">The match.</param>
  /// <param name="expectedTurn">Its turn.</param>
  /// <param name="position">Where.</param>
  /// <param name="action">What.</param>
  /// <param name="by">Which unit does it, when it isn't the one that stands there.</param>
  public void PerformTileAction(ulong gameId, uint expectedTurn, Vector2I position, TileActionKind action, Vector2I? by = null) =>
    Send(new TileActionPacket { GameId = gameId, ExpectedTurn = expectedTurn, Position = position, Action = (uint)action, By = by ?? new Vector2I(-1, -1) });
  /// <param name="gameId">Match to talk to, or 0.</param>
  /// <param name="text">What to say.</param>
  /// <param name="lobbyId">Lobby to talk to, or 0. With neither of the two everybody can read it.</param>
  public void SendChatMessage(ulong gameId, string text, ulong lobbyId = 0) {
    var trimmed = text.Trim();
    if (trimmed.Length == 0) return;
    Send(new ChatMessagePacket { GameId = gameId, LobbyId = lobbyId, Text = trimmed });
  }
  public void Throw(ulong gameId, Reaction reaction) => Send(new ReactionPacket { GameId = gameId, Reaction = reaction });
  /// <summary>Asks a bot what it would do. It only answers when that is fair to everybody.</summary>
  public void AskAdvice(ulong gameId) => Send(new AskAdvicePacket { GameId = gameId });
  public void SendMapPing(ulong gameId, Vector2I tile, uint pingKind = 0) =>
    Send(new MapPingPacket { GameId = gameId, Tile = tile, PingKind = pingKind });
  public void ResolveOverdueTurn(ulong gameId, uint turn, uint playerId, bool kick) =>
    Send(new ResolveOverdueTurnPacket { GameId = gameId, ExpectedTurn = turn, ExpectedPlayer = playerId, Kick = kick });
  public void CreateLobby(CreateLobbyPacket rules) => Send(rules);
  public void JoinLobby(ulong lobbyId, TribeType tribe) => Send(new JoinLobbyPacket { LobbyId = lobbyId, Tribe = (uint)tribe });
  /// <summary>What only the host of a lobby can do.</summary>
  public void ChangeLobby(ChangeLobbyPacket rules) => Send(rules);
  public void ChangeSeat(ulong lobbyId, LobbyPlayerData seat) =>
    Send(new ChangeSeatPacket { LobbyId = lobbyId, PlayerId = seat.PlayerId, TeamId = seat.TeamId, Tribe = seat.Tribe, BotDifficulty = seat.BotDifficulty });
  public void EmptySeat(ulong lobbyId, uint playerId) => Send(new EmptySeatPacket { LobbyId = lobbyId, PlayerId = playerId });
  public void RollName(ulong lobbyId) => Send(new RollNamePacket { LobbyId = lobbyId });
  public void StartLobby(ulong lobbyId) => Send(new StartLobbyPacket { LobbyId = lobbyId });
  public void LeaveLobby(ulong lobbyId) => Send(new LeaveLobbyPacket { LobbyId = lobbyId });
  public void SetReady(ulong lobbyId, bool ready) => Send(new SetReadyPacket { LobbyId = lobbyId, Ready = ready });
  public void SetTeam(ulong lobbyId, byte teamId) => Send(new SetTeamPacket { LobbyId = lobbyId, TeamId = teamId });
  public void SetTribe(ulong lobbyId, TribeType tribe) => Send(new SetTribePacket { LobbyId = lobbyId, Tribe = (uint)tribe });
  /// <summary>Asks for another pot of paint at a table, for oneself or for a bot.</summary>
  public void SetPaint(ulong lobbyId, uint playerId, byte paint) => Send(new SetPaintPacket { LobbyId = lobbyId, PlayerId = playerId, Paint = paint });
  /// <summary>Tells the server what the pieces look like now; see <see cref="MySet"/>.</summary>
  internal void SendKit(Kit kit, long changedAt) {
    if (_authenticated) Send(new SetKitPacket { Kit = kit, ChangedAt = changedAt });
  }
  /// <summary>Gives a city another name, or its old one back.</summary>
  public void RenameCity(ulong gameId, Vector2I city, string name) => Send(new RenameCityPacket { GameId = gameId, Position = city, Name = name });
  public void SendDiplomacyAction(ulong gameId, uint expectedTurn, uint targetPlayerId, byte action) =>
    Send(new DiplomacyActionPacket { GameId = gameId, ExpectedTurn = expectedTurn, TargetPlayerId = targetPlayerId, Action = action });
  public void SpectateGame(ulong gameId) => Send(new SpectateGamePacket { GameId = gameId });
  public void StopSpectate(ulong gameId) {
    _closingGameIds.Add(gameId);
    Send(new StopSpectatePacket { GameId = gameId });
  }
  public void RequestActiveGames() => Send(new GetActiveGamesPacket());
  public void AddBot(ulong lobbyId, byte difficulty, uint tribe = uint.MaxValue, byte teamId = 0) =>
    Send(new AddBotPacket { LobbyId = lobbyId, Difficulty = difficulty, Tribe = tribe, TeamId = teamId });
  public void RemoveBot(ulong lobbyId, uint botSlotId) =>
    Send(new RemoveBotPacket { LobbyId = lobbyId, BotSlotId = botSlotId });
  public void RequestDaily() => Send(new GetDailyPacket());
  public void PlayDaily() => Send(new PlayDailyPacket());
  public void RequestLeaderboard(byte bracket, uint limit = 25) =>
    Send(new GetLeaderboardPacket { Bracket = bracket, Limit = limit });
  public void RequestMatchHistory(uint accountId = 0, uint limit = 20) =>
    Send(new GetMatchHistoryPacket { AccountId = accountId, Limit = limit });
  public void RequestMatchReplay(ulong gameId) =>
    Send(new GetMatchReplayPacket { GameId = gameId });

  private void DropConnection(DateTime reconnectAt) {
    Interlocked.Increment(ref _connectGeneration);
    _reconnectAt = reconnectAt;
    _connection?.Dispose();
    _connection = null;
    ResetSessionState();
    OnLobbiesChanged?.Invoke();
    OnMyGamesChanged?.Invoke();
  }
  private static void ReplaceList<T>(List<T> target, IEnumerable<T> items, Action? changed) {
    target.Clear();
    target.AddRange(items);
    changed?.Invoke();
  }
  private static void StartAuth(IPacket packet) {
    if (_authInFlight) return;
    _authInFlight = true;
    _resumeAt = ulong.MaxValue;
    _resuming = false;
    _username = packet switch { LoginPacket login => login.Username, RegisterAccountPacket register => register.Username, _ => null };
    Send(packet);
  }

  /// <summary>Starts from the last profile, unless the game was started for a server in particular.</summary>
  private static void ChooseServer() {
    if (_server != null) return;
    var (server, profiles) = (StartedWith(), Profiles.All);
    _profile = profiles.FirstOrDefault(profile => server == null || profile.Server == server);
    _server = server ?? _profile?.Server ?? ServerAddress.Official;
  }
  /// <summary>Whether the game was started for a server in particular.</summary>
  public static bool HasServerOfItsOwn => StartedWith() != null;
  /// <summary>The server of the command line or of the environment, for whoever is working on the game.</summary>
  private static ServerAddress? StartedWith() {
    var (host, port) = (GetSetting(HOST_ARG, HOST_ENV), GetSetting(PORT_ARG, PORT_ENV));
    if (host == null && port == null) return null;
    if (port == null) return new ServerAddress(host!);
    if (int.TryParse(port, out var number) && number is > 0 and <= ushort.MaxValue) return new ServerAddress(host ?? ServerAddress.Official.Host, number);
    GD.PushError($"Invalid server port: {port}");
    return host == null ? null : new ServerAddress(host);
  }
  private static string? GetSetting(string arg, string env) =>
    OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith($"{arg}=", StringComparison.Ordinal)) is { } match
      ? match[(arg.Length + 1)..]
      : OS.GetEnvironment(env) is var value && !string.IsNullOrWhiteSpace(value) ? value : null;

  /// <summary>Sits down at the table of this computer, opening the room first if nobody is there.</summary>
  private static async Task ConnectHomeAsync(int generation) {
    try {
      var port = await HomeServer.OpenAsync();
      await ConnectToServerAsync("127.0.0.1", port, false, generation);
    }
    catch (Exception e) {
      GD.PushError($"Can't play on this computer: {e}");
      if (generation != Volatile.Read(ref _connectGeneration)) return;
      _connecting = false;
      Interlocked.Exchange(ref _disconnectedFlag, 1);
    }
  }

  private static async Task ConnectToServerAsync(string host, int port, bool allowSrv, int generation) {
    Interlocked.Exchange(ref _disconnectedFlag, 0);
    var targetHost = host;
    var targetPort = port;
    if (allowSrv && !IsDirectHost(host)) {
      if (await TryResolveSrvAsync(host, SRV_TIMEOUT) is { } resolved) {
        targetHost = resolved.Host;
        targetPort = resolved.Port;
      }
    }
    if (generation != Volatile.Read(ref _connectGeneration)) return;
    var connection = new ClientConnection(targetHost, targetPort);
    try {
      _connection = connection;
      _connecting = false;
      // The end of a connection can be noticed late, when there is already another one.
      connection.OnDisconnected += () => { if (Volatile.Read(ref _connection) == connection) Interlocked.Exchange(ref _disconnectedFlag, 1); };
      await connection.ConnectAsync();
      await connection.SendPacketAsync(new HandshakePacket { Version = NetworkConstants.VERSION });
    }
    // Nobody is waiting for this one any more.
    catch (Exception) when (generation != Volatile.Read(ref _connectGeneration)) {
      connection.Dispose();
    }
    catch (Exception e) {
      var label = string.Equals(targetHost, host, StringComparison.OrdinalIgnoreCase) && targetPort == port
        ? $"{host}:{port}"
        : $"{targetHost}:{targetPort} (via {host})";
      GD.PushError($"Error while connecting to {label}: {e}");
      if (_connection == connection) {
        _connection = null;
        Interlocked.Exchange(ref _disconnectedFlag, 1);
      }
      _connecting = false;
      connection.Dispose();
    }
  }

  private readonly record struct SrvRecord(ushort Priority, ushort Weight, int Port, string Target);

  private static bool IsDirectHost(string host) {
    if (string.IsNullOrWhiteSpace(host)) return true;
    var trimmed = host.Trim().TrimEnd('.');
    if (trimmed.Length == 0) return true;
    if (string.Equals(trimmed, "localhost", StringComparison.OrdinalIgnoreCase) ||
        trimmed.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)) return true;
    return IPAddress.TryParse(trimmed, out _);
  }

  private static async Task<(string Host, int Port)?> TryResolveSrvAsync(string host, TimeSpan timeout) {
    var srvName = SRV_PREFIX + host.Trim().TrimEnd('.');
    using var cts = new CancellationTokenSource(timeout);
    try {
      var udpRecords = await QuerySrvViaUdpAsync(srvName, cts.Token);
      if (SelectSrvRecord(udpRecords) is { } udpChoice) return udpChoice;
    }
    catch (OperationCanceledException) {
      return null;
    }
    catch { }

    try {
      var dohRecords = await QuerySrvViaHttpsAsync(srvName, cts.Token);
      return SelectSrvRecord(dohRecords);
    }
    catch {
      return null;
    }
  }

  private static (string Host, int Port)? SelectSrvRecord(IEnumerable<SrvRecord> records) {
    SrvRecord? best = null;
    foreach (var record in records) {
      var target = record.Target.Trim().TrimEnd('.');
      if (target.Length == 0 || record.Port is <= 0 or > ushort.MaxValue) continue;
      if (best == null ||
          record.Priority < best.Value.Priority ||
          (record.Priority == best.Value.Priority && record.Weight > best.Value.Weight)) {
        best = record with { Target = target };
      }
    }
    return best is { } chosen ? (chosen.Target, chosen.Port) : null;
  }

  private static List<IPAddress> GetDnsServers() {
    var servers = new List<IPAddress>();
    try {
      foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces()) {
        if (adapter.OperationalStatus != OperationalStatus.Up) continue;
        foreach (var address in adapter.GetIPProperties().DnsAddresses) {
          if (address.AddressFamily is AddressFamily.InterNetwork or AddressFamily.InterNetworkV6 &&
              !servers.Contains(address)) {
            servers.Add(address);
          }
        }
      }
    }
    catch { }
    foreach (var fallback in FALLBACK_DNS_SERVERS) {
      if (!servers.Contains(fallback)) servers.Add(fallback);
    }
    return servers;
  }

  private static async Task<List<SrvRecord>> QuerySrvViaUdpAsync(string srvName, CancellationToken ct) {
    var query = BuildDnsSrvQuery(srvName, out var queryId);
    if (query == null) return [];
    foreach (var server in GetDnsServers()) {
      ct.ThrowIfCancellationRequested();
      try {
        using var udp = new UdpClient(server.AddressFamily);
        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(ct);
        attempt.CancelAfter(TimeSpan.FromMilliseconds(1000));
        await udp.SendAsync(query, new IPEndPoint(server, 53), attempt.Token);
        var received = await udp.ReceiveAsync(attempt.Token);
        var records = ParseDnsSrvResponse(received.Buffer, queryId);
        if (records.Count > 0) return records;
      }
      catch (OperationCanceledException) when (ct.IsCancellationRequested) {
        throw;
      }
      catch { }
    }
    return [];
  }

  private static byte[]? BuildDnsSrvQuery(string domainName, out ushort queryId) {
    queryId = BinaryPrimitives.ReadUInt16BigEndian(System.Security.Cryptography.RandomNumberGenerator.GetBytes(2));
    var labels = new List<byte[]>();
    var nameBytes = 1; // trailing zero byte
    try {
      var ascii = new IdnMapping().GetAscii(domainName); // cspell:ignore Idn
      foreach (var part in ascii.Split('.', StringSplitOptions.RemoveEmptyEntries)) {
        var encoded = Encoding.ASCII.GetBytes(part);
        if (encoded.Length is 0 or > 63) return null;
        nameBytes += 1 + encoded.Length;
        if (nameBytes > 255) return null;
        labels.Add(encoded);
      }
    }
    catch {
      return null;
    }

    var packet = new byte[12 + nameBytes + 4];
    var span = packet.AsSpan();
    BinaryPrimitives.WriteUInt16BigEndian(span, queryId);
    BinaryPrimitives.WriteUInt16BigEndian(span[2..], 0x0100); // recursion desired
    BinaryPrimitives.WriteUInt16BigEndian(span[4..], 1); // one question
    var offset = 12;
    foreach (var label in labels) {
      packet[offset++] = (byte)label.Length;
      label.CopyTo(span[offset..]);
      offset += label.Length;
    }
    packet[offset++] = 0;
    BinaryPrimitives.WriteUInt16BigEndian(span[offset..], 33); // SRV record type
    BinaryPrimitives.WriteUInt16BigEndian(span[(offset + 2)..], 1); // IN class
    return packet;
  }

  private static List<SrvRecord> ParseDnsSrvResponse(byte[] message, ushort expectedQueryId) {
    var records = new List<SrvRecord>();
    if (message.Length < 12) return records;
    var span = message.AsSpan();
    if (BinaryPrimitives.ReadUInt16BigEndian(span) != expectedQueryId) return records;
    var flags = BinaryPrimitives.ReadUInt16BigEndian(span[2..]);
    if ((flags & 0x8000) == 0) return records; // not a response
    if ((flags & 0x0200) != 0) return records; // truncated response
    if ((flags & 0x000F) != 0) return records; // error response code

    var questionCount = BinaryPrimitives.ReadUInt16BigEndian(span[4..]);
    var answerCount = BinaryPrimitives.ReadUInt16BigEndian(span[6..]);
    var offset = 12;

    for (var i = 0; i < questionCount; i++) {
      if (!TryReadDnsName(message, ref offset, message.Length, out _)) return records;
      if (offset + 4 > message.Length) return records;
      offset += 4;
    }

    for (var i = 0; i < answerCount; i++) {
      if (!TryReadDnsName(message, ref offset, message.Length, out _)) return records;
      if (offset + 10 > message.Length) return records;
      var recordType = BinaryPrimitives.ReadUInt16BigEndian(span[offset..]);
      var recordClass = BinaryPrimitives.ReadUInt16BigEndian(span[(offset + 2)..]);
      var dataLength = BinaryPrimitives.ReadUInt16BigEndian(span[(offset + 8)..]);
      offset += 10;
      var dataEnd = offset + dataLength;
      if (dataEnd > message.Length) return records;
      if (recordType == 33 && recordClass == 1 && dataLength >= 7) {
        var priority = BinaryPrimitives.ReadUInt16BigEndian(span[offset..]);
        var weight = BinaryPrimitives.ReadUInt16BigEndian(span[(offset + 2)..]);
        var port = BinaryPrimitives.ReadUInt16BigEndian(span[(offset + 4)..]);
        var targetOffset = offset + 6;
        if (TryReadDnsName(message, ref targetOffset, dataEnd, out var target)) {
          records.Add(new SrvRecord(priority, weight, port, target));
        }
      }
      offset = dataEnd;
    }
    return records;
  }

  private static bool TryReadDnsName(byte[] message, ref int offset, int limit, out string name) {
    name = "";
    var labels = new List<string>();
    var cursor = offset;
    var jumped = false;
    var jumps = 0;
    var totalLength = 0;
    var visited = new HashSet<int>();

    while (cursor < (jumped ? message.Length : limit)) {
      var length = message[cursor];
      if (length == 0) {
        if (!jumped) offset = cursor + 1;
        name = string.Join('.', labels);
        return true;
      }
      if ((length & 0xC0) == 0xC0) {
        if (cursor + 1 >= (jumped ? message.Length : limit)) return false;
        var pointer = ((length & 0x3F) << 8) | message[cursor + 1];
        if (pointer >= message.Length || pointer >= cursor || ++jumps > 16 || !visited.Add(pointer)) return false;
        if (!jumped) {
          offset = cursor + 2;
          jumped = true;
        }
        cursor = pointer;
        continue;
      }
      if ((length & 0xC0) != 0) return false;
      cursor++;
      if (cursor + length > (jumped ? message.Length : limit)) return false;
      totalLength += length + 1;
      if (totalLength > 255) return false;
      labels.Add(Encoding.ASCII.GetString(message, cursor, length));
      cursor += length;
    }
    return false;
  }

  private static async Task<List<SrvRecord>> QuerySrvViaHttpsAsync(string srvName, CancellationToken ct) {
    var records = new List<SrvRecord>();
    var url = $"https://cloudflare-dns.com/dns-query?name={Uri.EscapeDataString(srvName)}&type=SRV";
    using var request = new HttpRequestMessage(HttpMethod.Get, url);
    request.Headers.Accept.ParseAdd("application/dns-json");
    using var response = await SRV_HTTP_CLIENT.SendAsync(request, ct);
    if (!response.IsSuccessStatusCode) return records;
    await using var stream = await response.Content.ReadAsStreamAsync(ct);
    using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
    if (!document.RootElement.TryGetProperty("Answer", out var answers) || answers.ValueKind != JsonValueKind.Array) {
      return records;
    }
    foreach (var entry in answers.EnumerateArray()) {
      if (!entry.TryGetProperty("type", out var typeProp) || !typeProp.TryGetInt32(out var type) || type != 33) {
        continue;
      }
      if (!entry.TryGetProperty("data", out var dataProp) || dataProp.ValueKind != JsonValueKind.String) {
        continue;
      }
      var data = dataProp.GetString();
      if (string.IsNullOrWhiteSpace(data)) continue;
      var parts = data.Split(' ', StringSplitOptions.RemoveEmptyEntries);
      if (parts.Length < 4) continue;
      if (!ushort.TryParse(parts[0], out var priority)) continue;
      if (!ushort.TryParse(parts[1], out var weight)) continue;
      if (!int.TryParse(parts[2], out var port)) continue;
      records.Add(new SrvRecord(priority, weight, port, parts[3]));
    }
    return records;
  }

  private static bool IsAccountPacket(IPacket packet) =>
    packet is RegisterAccountPacket or LoginPacket or ResumeSessionPacket or LogoutPacket;
  private static void Send(IPacket packet) {
    var connection = _connection;
    if (connection == null) {
      if (_connecting && packet is RegisterAccountPacket or LoginPacket) {
        _pendingAuth = packet;
        return;
      }
      if (IsAccountPacket(packet)) _authInFlight = false;
      return;
    }
    if (!_handshakeDone || !_authenticated) {
      if (!_handshakeDone && packet is RegisterAccountPacket or LoginPacket) _pendingAuth = packet;
      if (!_handshakeDone || !IsAccountPacket(packet)) return;
    }
    _ = SendAsync(connection, packet);
  }
  private static async Task SendAsync(ClientConnection connection, IPacket packet) {
    try { await connection.SendPacketAsync(packet); }
    catch (Exception e) { GD.PushError($"Error while sending packet: {e}"); }
  }

  private void ManageHandshakeResponse(HandshakeResponsePacket packet) {
    if (!packet.Ok) {
      _incompatible = true;
      Disconnect();
      OnDisconnected?.Invoke();
      return;
    }
    _connectionId = packet.PlayerId;
    _incompatible = false;
    _handshakeDone = true;
    OnConnected?.Invoke();
    if (_pendingAuth is { } pending) {
      _pendingAuth = null;
      Send(pending);
    }
    else if (_profile is { NeedsPassword: false } profile) {
      _resuming = true;
      Send(new ResumeSessionPacket { Token = profile.Token });
    }
    else if (AtHome) Knock();
  }

  /// <summary>At home the name is enough. If nobody has used it yet, it's a new account.</summary>
  private static bool Knock() {
    if (_profile is not { Server.IsHere: true } me || _knocks++ >= 2) return false;
    if (_knocks == 1) StartAuth(new LoginPacket { Username = me.Name, Password = HomeServer.PASSWORD });
    else StartAuth(new RegisterAccountPacket { Username = me.Name, Password = HomeServer.PASSWORD });
    return true;
  }

  private void ManageAuthentication(AuthenticationPacket packet) {
    _authInFlight = false;
    _retryable = packet.Retryable;
    if (_loggingOut && !packet.Ok) {
      _loggingOut = false;
      return;
    }
    var resuming = _resuming;
    _resuming = false;
    if (!packet.Ok) {
      if (resuming && !packet.Retryable) LoseToken();
      if (!packet.Retryable && Knock()) return;
      if (resuming && packet.Retryable) _resumeAt = Time.GetTicksMsec() + 3000;
      ClearAccountData();
      OnLobbiesChanged?.Invoke();
      OnMyGamesChanged?.Invoke();
      OnAuthenticated?.Invoke(false);
      return;
    }
    _authenticated = true;
    _knocks = 0;
    _accountId = packet.PlayerId;
    _accountName = packet.Name;
    Profiles.Keep(_profile = new Profile(Server, _username ?? (_profile?.Name is { Length: > 0 } known ? known : packet.Name), packet.Token));
    if (MySet.Meet(_profile, packet.Kit, packet.KitChangedAt) is { } painted) SendKit(painted.Kit, painted.ChangedAt);
    OnAuthenticated?.Invoke(true);
    RefreshLobbies();
    RefreshMyGames();
  }

  private void ManageLobbyUpdated(LobbyUpdatedPacket packet) {
    var oldIndex = _lobbies.FindIndex(l => l.Id == packet.Lobby.Id);
    if (oldIndex >= 0) _lobbies[oldIndex] = packet.Lobby;
    else _lobbies.Add(packet.Lobby);
    OnLobbiesChanged?.Invoke();
  }
  private static void ClearAccountData() {
    _authenticated = false;
    _accountId = 0;
    _accountName = "";
    _lobbies.Clear();
    _myGames.Clear();
    _closingGameIds.Clear();
    _activeGameState = null;
    _activeGameClock = null;
    (_gathering, _missed, _owner) = (null, null, null);
    ForgetThePast();
  }
  private static void ResetSessionState() {
    _connecting = _authInFlight = _loggingOut = _handshakeDone = _authenticated = _resuming = false;
    _resumeAt = ulong.MaxValue;
    _knocks = 0;
    // Whoever comes in next is not the one who was logging in before.
    (_pendingAuth, _username) = (null, null);
    _lobbies.Clear();
    _myGames.Clear();
    _closingGameIds.Clear();
    _activeGameState = null;
    _activeGameClock = null;
    (_gathering, _missed, _owner) = (null, null, null);
  }

  /// <summary>Whoever is playing will need the password next time.</summary>
  private static void LoseToken() {
    if (_profile is { } profile) Profiles.Keep(_profile = profile with { Token = "" });
  }
}
