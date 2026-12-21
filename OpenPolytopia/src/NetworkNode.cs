namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
  public static uint LastMaxPlayers { get; set; } = LobbyRules.MIN_PLAYERS;
  public static uint LastWorldSize { get; set; } = 11;
  public static uint LastTribe { get; set; }
  public static uint LastTimerMode { get; set; }
  public static uint LastGameMode { get; set; }
  public static uint LastMapType { get; set; }
  public const int MIN_USERNAME_LENGTH = 3, MAX_USERNAME_LENGTH = 32;
  public const int MIN_PASSWORD_LENGTH = 12, MAX_PASSWORD_LENGTH = 128;

  private static readonly TimeSpan RECONNECT_DELAY = TimeSpan.FromSeconds(3);
  private const string HOST_ENV = "OPENPOLYTOPIA_SERVER_HOST", PORT_ENV = "OPENPOLYTOPIA_SERVER_PORT";
  private const string HOST_ARG = "--server-host", PORT_ARG = "--server-port";
  private const string SESSION_FILE = "user://sessions.cfg", TOKEN_KEY = "token";

  private static ClientConnection? _connection;
  private static readonly List<LobbyData> _lobbies = [];
  private static readonly List<ulong> _myGames = [];
  private static readonly HashSet<ulong> _closingGameIds = [];
  private static GameStatePacket? _activeGameState;
  private static GameClockPacket? _activeGameClock;
  private static string? _overrideHost;
  private static int? _overridePort;
  private static int _disconnectedFlag;
  private static DateTime _reconnectAt = DateTime.MaxValue;
  private static ulong _resumeAt = ulong.MaxValue;
  private static bool _handshakeDone, _authenticated, _loggingOut, _authInFlight, _retryable, _resuming;
  private static uint _connectionId, _accountId;
  private static string _accountName = "", _serverKey = "";
  private static string? _requestedName, _sessionToken;
  private static IPacket? _pendingAuth;
  private readonly PacketDispatcher<NetworkNode> _dispatcher = new();

  [Export] public string Host { get; set; } = "enn3.ovh";
  [Export(PropertyHint.Range, "1,65535")] public int Port { get; set; } = NetworkConstants.DEFAULT_PORT;
  [Export] public bool AutoConnect { get; set; } = true;

  public bool AuthenticationRetryable => _retryable;
  public uint ConnectionId => _connectionId;
  public uint PlayerId => _accountId;
  public string AccountName => _accountName;
  public bool Connected => _handshakeDone;
  public bool Authenticated => _authenticated;
  public (string Host, int Port) CurrentServerAddress => ResolveServerAddress();
  public GameStatePacket? ActiveGameState {
    get => _activeGameState;
    private set => _activeGameState = value;
  }
  public GameClockPacket? ActiveGameClock {
    get => _activeGameClock;
    private set => _activeGameClock = value;
  }
  public ulong ActiveGameId => ActiveGameState?.GameId ?? 0;
  public IReadOnlyList<LobbyData> Lobbies => _lobbies;
  public IReadOnlyList<ulong> MyGames => _myGames;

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
  public event Action<LobbyActionResult, ulong>? OnLobbyCreated, OnLobbyJoined, OnLobbyLeft, OnReadySet;
  public event Action<GameStartedPacket>? OnGameStarted;
  public event Action<DiplomacyActionSuccessPacket>? DiplomacyActionSucceeded;
  public event Action<DiplomacyActionFailurePacket>? DiplomacyActionFailed;
  public event Action<SetTeamResponsePacket>? SetTeamResponded;
  public event Action<ActiveGamesPacket>? ActiveGamesReceived;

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
      OnGameStarted?.Invoke(p);
      RefreshMyGames();
    });
    On<AuthenticationPacket>(ManageAuthentication);
    On<MyGamesPacket>(p => ReplaceList(_myGames, p.GameIds, OnMyGamesChanged));
    On<GameStatePacket>(p => {
      if (p.Result == GameActionResult.Ok) {
        if (_activeGameClock != null && _activeGameClock.GameId != p.GameId) _activeGameClock = null;
        ActiveGameState = p;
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
    OnGame<BuildingBuiltPacket>(p => p.GameId, p => OnBuildingBuilt?.Invoke(p));
    OnGame<CityCapturedPacket>(p => p.GameId, p => OnCityCaptured?.Invoke(p));
    OnGame<TurnStartedPacket>(p => p.GameId, p => OnTurnStarted?.Invoke(p));
    OnGame<PlayerEliminatedPacket>(p => p.GameId, p => OnPlayerEliminated?.Invoke(p));
    OnGame<GameOverPacket>(p => p.GameId, p => OnGameOver?.Invoke(p));
    OnGame<CityRewardChosenPacket>(p => p.GameId, p => OnCityRewardChosen?.Invoke(p));
    OnGame<TileActionAppliedPacket>(p => p.GameId, p => OnTileActionApplied?.Invoke(p));
    On<ChatMessagePacket>(p => OnChatMessage?.Invoke(p));
    On<MapPingPacket>(p => OnMapPing?.Invoke(p));
    OnGame<DiplomacyActionSuccessPacket>(p => p.GameId, p => DiplomacyActionSucceeded?.Invoke(p));
    On<DiplomacyActionFailurePacket>(p => { DiplomacyActionFailed?.Invoke(p); OnActionResult?.Invoke("Diplomacy", p.Result); });
    On<SetTeamResponsePacket>(p => SetTeamResponded?.Invoke(p));
    On<ActiveGamesPacket>(p => ActiveGamesReceived?.Invoke(p));
  }

  public override void _EnterTree() {
    base._EnterTree();
    Instance = this;
    if (AutoConnect && _connection == null) ConnectToServer();
  }
  public override void _ExitTree() {
    base._ExitTree();
    if (Instance == this) Instance = null;
  }

  public override void _PhysicsProcess(double delta) {
    if (Instance != this) return;
    if (_handshakeDone && !_authenticated && !_authInFlight && _sessionToken != null && Time.GetTicksMsec() >= _resumeAt) {
      _resumeAt = ulong.MaxValue;
      _resuming = _authInFlight = true;
      Send(new ResumeSessionPacket { Token = _sessionToken });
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
    _reconnectAt = DateTime.UtcNow + RECONNECT_DELAY;
    var (host, port) = ResolveServerAddress();
    var serverKey = $"{host}:{port}";
    if (serverKey != _serverKey) {
      _serverKey = serverKey;
      _sessionToken = LoadSession(serverKey);
    }
    _ = ConnectToServerAsync(host, port);
  }
  public void ConnectTo(string host, int port) {
    Host = host;
    Port = port;
    _overrideHost = host;
    _overridePort = port;
    DropConnection(DateTime.MaxValue);
    Interlocked.Exchange(ref _disconnectedFlag, 0);
    ConnectToServer();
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
    ClearSession();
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
  public void OpenGame(ulong gameId) => Send(new JoinGamePacket { GameId = gameId });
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
  public void ChooseCityReward(ulong gameId, uint expectedTurn, Vector2I position, uint choice) =>
    Send(new ChooseCityRewardPacket { GameId = gameId, ExpectedTurn = expectedTurn, Position = position, Choice = choice });
  public void PerformTileAction(ulong gameId, uint expectedTurn, Vector2I position, TileActionKind action) =>
    Send(new TileActionPacket { GameId = gameId, ExpectedTurn = expectedTurn, Position = position, Action = (uint)action });
  public void SendChatMessage(ulong gameId, string text) {
    var trimmed = text.Trim();
    if (trimmed.Length == 0) return;
    Send(new ChatMessagePacket { GameId = gameId, Text = trimmed });
  }
  public void SendMapPing(ulong gameId, Vector2I tile, uint pingKind = 0) =>
    Send(new MapPingPacket { GameId = gameId, Tile = tile, PingKind = pingKind });
  public void ResolveOverdueTurn(ulong gameId, uint turn, uint playerId, bool kick) =>
    Send(new ResolveOverdueTurnPacket { GameId = gameId, ExpectedTurn = turn, ExpectedPlayer = playerId, Kick = kick });
  public void CreateLobby(
    uint maxPlayers,
    uint worldSize,
    uint tribe,
    uint timerMode,
    uint gameMode = 0,
    uint mapType = 0,
    int mapSeed = 0,
    byte tribeDraftMode = 0,
    bool fogEnabled = true,
    bool allowSpectators = true,
    bool spectatorDelay = false,
    byte teamId = 0) {
    LastMaxPlayers = maxPlayers;
    LastWorldSize = worldSize;
    LastTribe = tribe;
    LastTimerMode = timerMode;
    LastGameMode = gameMode;
    LastMapType = mapType;
    Send(new CreateLobbyPacket {
      MaxPlayers = maxPlayers,
      WorldSize = worldSize,
      Tribe = tribe,
      TimerMode = timerMode,
      GameMode = gameMode,
      MapType = mapType,
      MapSeed = mapSeed,
      TribeDraftMode = tribeDraftMode,
      FogEnabled = fogEnabled,
      AllowSpectators = allowSpectators,
      SpectatorDelay = spectatorDelay,
      TeamId = teamId,
    });
  }
  public void CreateLobby(
    TribeType tribe,
    uint worldSize,
    uint maxPlayers,
    uint turnTimeLimitSeconds,
    uint gameMode = 0,
    uint mapType = 0,
    int mapSeed = 0,
    byte tribeDraftMode = 0,
    bool fogEnabled = true,
    bool allowSpectators = true,
    bool spectatorDelay = false,
    byte teamId = 0) {
    var timerMode = turnTimeLimitSeconds == 0 ? 0u : (turnTimeLimitSeconds == 1 || turnTimeLimitSeconds >= 3600) ? 1u : 0u;
    CreateLobby(maxPlayers, worldSize, (uint)tribe, timerMode, gameMode, mapType, mapSeed, tribeDraftMode, fogEnabled, allowSpectators, spectatorDelay, teamId);
  }
  public void JoinLobby(ulong lobbyId, uint tribe, byte teamId = 0) {
    LastTribe = tribe;
    if (_lobbies.FirstOrDefault(l => l.Id == lobbyId) is { } lobby) {
      LastMaxPlayers = lobby.MaxPlayers;
      LastWorldSize = lobby.WorldSize;
      LastTimerMode = lobby.TimerMode;
      LastGameMode = lobby.GameMode;
      LastMapType = lobby.MapType;
    }
    Send(new JoinLobbyPacket { LobbyId = lobbyId, Tribe = tribe, TeamId = teamId });
  }
  public void JoinLobby(ulong lobbyId, TribeType tribe, byte teamId = 0) =>
    JoinLobby(lobbyId, (uint)tribe, teamId);
  public void LeaveLobby(ulong lobbyId) => Send(new LeaveLobbyPacket { LobbyId = lobbyId });
  public void SetReady(ulong lobbyId, bool ready) => Send(new SetReadyPacket { LobbyId = lobbyId, Ready = ready });
  public void SetTeam(ulong lobbyId, byte teamId) => Send(new SetTeamPacket { LobbyId = lobbyId, TeamId = teamId });
  public void SendDiplomacyAction(ulong gameId, uint expectedTurn, uint targetPlayerId, byte action) =>
    Send(new DiplomacyActionPacket { GameId = gameId, ExpectedTurn = expectedTurn, TargetPlayerId = targetPlayerId, Action = action });
  public void SpectateGame(ulong gameId) => Send(new SpectateGamePacket { GameId = gameId });
  public void StopSpectate(ulong gameId) {
    _closingGameIds.Add(gameId);
    Send(new StopSpectatePacket { GameId = gameId });
  }
  public void RequestActiveGames() => Send(new GetActiveGamesPacket());

  private void DropConnection(DateTime reconnectAt) {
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
    Send(packet);
  }

  private (string Host, int Port) ResolveServerAddress() {
    var host = _overrideHost ?? GetSetting(HOST_ARG, HOST_ENV) ?? Host;
    var port = _overridePort ?? Port;
    if (_overridePort == null && GetSetting(PORT_ARG, PORT_ENV) is { } portValue) {
      if (int.TryParse(portValue, out var parsed) && parsed is > 0 and <= ushort.MaxValue) port = parsed;
      else GD.PushError($"Invalid server port: {portValue}, using {port}");
    }
    return (host, port);
  }
  private static string? GetSetting(string arg, string env) =>
    OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith($"{arg}=", StringComparison.Ordinal)) is { } match
      ? match[(arg.Length + 1)..]
      : OS.GetEnvironment(env) is var value && !string.IsNullOrWhiteSpace(value) ? value : null;

  private static async Task ConnectToServerAsync(string host, int port) {
    Interlocked.Exchange(ref _disconnectedFlag, 0);
    var connection = new ClientConnection(host, port);
    try {
      _connection = connection;
      connection.OnDisconnected += () => Interlocked.Exchange(ref _disconnectedFlag, 1);
      await connection.ConnectAsync();
      await connection.SendPacketAsync(new HandshakePacket { Version = NetworkConstants.VERSION });
    }
    catch (Exception e) {
      GD.PushError($"Error while connecting to {host}:{port}: {e}");
      if (_connection == connection) {
        _connection = null;
        Interlocked.Exchange(ref _disconnectedFlag, 1);
      }
      connection.Dispose();
    }
  }

  private static bool IsAccountPacket(IPacket packet) =>
    packet is RegisterAccountPacket or LoginPacket or ResumeSessionPacket or LogoutPacket;
  private static void Send(IPacket packet) {
    var connection = _connection;
    if (connection == null) {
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
      GD.PushError("Server refused the connection: incompatible version");
      Disconnect();
      OnDisconnected?.Invoke();
      return;
    }
    _connectionId = packet.PlayerId;
    _handshakeDone = true;
    OnConnected?.Invoke();
    if (_pendingAuth is { } pending) {
      _pendingAuth = null;
      Send(pending);
    }
    else if (_sessionToken != null) {
      _resuming = true;
      Send(new ResumeSessionPacket { Token = _sessionToken });
    }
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
      if (resuming && !packet.Retryable) ClearSession();
      if (resuming && packet.Retryable) _resumeAt = Time.GetTicksMsec() + 3000;
      ClearAccountData();
      OnLobbiesChanged?.Invoke();
      OnMyGamesChanged?.Invoke();
      OnAuthenticated?.Invoke(false);
      return;
    }
    _authenticated = true;
    _accountId = packet.PlayerId;
    _accountName = packet.Name;
    SaveSession(packet.Token);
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
  }
  private static void ResetSessionState() {
    _authInFlight = _loggingOut = _handshakeDone = _authenticated = _resuming = false;
    _resumeAt = ulong.MaxValue;
    _pendingAuth = null;
    _lobbies.Clear();
    _myGames.Clear();
    _closingGameIds.Clear();
    _activeGameState = null;
    _activeGameClock = null;
  }

  private static ConfigFile? LoadConfig() {
    var config = new ConfigFile();
    return config.Load(SESSION_FILE) == Error.Ok ? config : null;
  }
  private static string? LoadSession(string serverKey) =>
    LoadConfig()?.GetValue(serverKey, TOKEN_KEY, "").AsString() is { Length: > 0 } token ? token : null;
  private static bool SaveConfig(ConfigFile config, string verb) {
    var err = config.Save(SESSION_FILE);
    if (err != Error.Ok) GD.PushError($"Cannot {verb} the session token: {err}");
    return err == Error.Ok;
  }
  private static void SaveSession(string token) {
    _sessionToken = token;
    var config = LoadConfig() ?? new ConfigFile();
    config.SetValue(_serverKey, TOKEN_KEY, token);
    if (!SaveConfig(config, "save") || OperatingSystem.IsWindows()) return;
    try { File.SetUnixFileMode(ProjectSettings.GlobalizePath(SESSION_FILE), UnixFileMode.UserRead | UnixFileMode.UserWrite); }
    catch (Exception e) { GD.PushWarning($"Cannot restrict the permissions of the session file: {e.Message}"); }
  }
  private static void ClearSession() {
    _sessionToken = null;
    if (LoadConfig() is not { } config || !config.HasSection(_serverKey)) return;
    config.EraseSection(_serverKey);
    SaveConfig(config, "clear");
  }
}
