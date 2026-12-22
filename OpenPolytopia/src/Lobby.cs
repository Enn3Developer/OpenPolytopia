// cspell:ignore Ffa
namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>Lists server lobbies and the games this account participates in.</summary>
public partial class Lobby : Control {
  private const string POLY_GAME_SCENE = "res://src/PolyGame.tscn";
  private const uint DEFAULT_MAX_PLAYERS = LobbyRules.MIN_PLAYERS;
  private const uint DEFAULT_WORLD_SIZE = 11;
  private const int TIMER_LIVE = 0, TIMER_DAILY = 1;
  private const int MAX_CHAT_MESSAGES = 30;
  private static readonly (string Label, uint Size)[] WORLD_SIZES = [
    ("Tiny (11×11)", 11),
    ("Normal (14×14)", 14),
    ("Large (18×18)", 18),
    ("Huge (24×24)", 24),
    ("Massive (30×30)", 30),
  ];
  private static readonly (string Label, GameMode Mode)[] GAME_MODES = [
    ("Might", GameMode.Might),
    ("Perfection (30T)", GameMode.Perfection),
    ("Glory (10k)", GameMode.Glory),
  ];
  private static readonly (string Label, MapType Type)[] MAP_TYPES = [
    ("Continents", MapType.Continents),
    ("Dryland", MapType.Dryland),
    ("Lakes", MapType.Lakes),
    ("Archipelago", MapType.Archipelago),
  ];
  private static readonly (string Label, byte Id)[] TEAM_OPTIONS = [
    ("FFA", 0),
    ("Team 1", 1),
    ("Team 2", 2),
    ("Team 3", 3),
    ("Team 4", 4),
  ];
  private static readonly (string Label, byte Mode)[] DRAFT_MODES = [
    ("Free Pick", 0),
    ("Unique Tribes", 1),
    ("Mirror Match", 2),
  ];
  private static readonly (string Label, byte Difficulty)[] BOT_DIFFICULTIES = [
    ("Easy", 1),
    ("Normal", 2),
    ("Hard", 3),
    ("Crazy", 4),
  ];
  private const byte BRACKET_1V1 = 0, BRACKET_FFA = 1, BRACKET_TEAM = 2;
  private const int TAB_PLAY = 0, TAB_LEADERBOARD = 1, TAB_HISTORY = 2;
  private const int BOT_TRIBE_RANDOM_ID = -1;
  private readonly List<Action> _cleanups = [];
  private readonly List<ActiveGameInfo> _activeGames = [];
  private readonly List<TribeType> _availableTribes = [];

  private NetworkNode _network = null!;
  private GameStatePacket? _viewState;
  private ulong _openGameId, _requestedGameId, _resignGameId, _pendingOverdueGameId, _clockReceivedAt;
  /// <summary>Lobby on show with its seats; 0 while the list of lobbies is.</summary>
  private ulong _roomId;
  private uint _clockMode, _clockPlayerId, _myGamePlayerId;
  private long _clockRemainingMs;
  private bool _hasClock, _awaitingStartedGame, _switching, _syncingTeam;
  private long _lastClockSecond = long.MinValue;
  private bool _lastClockOverdue;
  private uint _lastClockPlayerId;
  private int _activeTab = TAB_PLAY;
  private byte _leaderboardBracket = BRACKET_1V1;

  public override void _Ready() {
    BuildUi();
    _network = NetworkNode.Instance!;
    Sub(() => _network.OnLobbiesChanged += OnLobbiesChanged, () => _network.OnLobbiesChanged -= OnLobbiesChanged);
    Sub(() => _network.OnMyGamesChanged += OnMyGamesChanged, () => _network.OnMyGamesChanged -= OnMyGamesChanged);
    Sub(() => _network.OnLobbyCreated += OnLobbyCreated, () => _network.OnLobbyCreated -= OnLobbyCreated);
    Sub(() => _network.OnLobbyJoined += OnLobbyJoined, () => _network.OnLobbyJoined -= OnLobbyJoined);
    Sub(() => _network.OnLobbyLeft += OnLobbyLeft, () => _network.OnLobbyLeft -= OnLobbyLeft);
    Sub(() => _network.OnReadySet += OnReadySet, () => _network.OnReadySet -= OnReadySet);
    Sub(() => _network.SetTeamResponded += OnSetTeamResponded, () => _network.SetTeamResponded -= OnSetTeamResponded);
    Sub(() => _network.BotActionResponded += OnBotActionResponded, () => _network.BotActionResponded -= OnBotActionResponded);
    Sub(() => _network.ActiveGamesReceived += OnActiveGamesReceived, () => _network.ActiveGamesReceived -= OnActiveGamesReceived);
    Sub(() => _network.LeaderboardReceived += OnLeaderboardReceived, () => _network.LeaderboardReceived -= OnLeaderboardReceived);
    Sub(() => _network.MatchHistoryReceived += OnMatchHistoryReceived, () => _network.MatchHistoryReceived -= OnMatchHistoryReceived);
    Sub(() => _network.MatchReplayReceived += OnMatchReplayReceived, () => _network.MatchReplayReceived -= OnMatchReplayReceived);
    Sub(() => _network.OnGameStarted += OnGameStarted, () => _network.OnGameStarted -= OnGameStarted);
    Sub(() => _network.OnGameState += OnGameState, () => _network.OnGameState -= OnGameState);
    Sub(() => _network.OnGameChanged += OnGameChanged, () => _network.OnGameChanged -= OnGameChanged);
    Sub(() => _network.OnGameClock += OnGameClock, () => _network.OnGameClock -= OnGameClock);
    Sub(() => _network.OnMembershipResult += OnMembershipResult, () => _network.OnMembershipResult -= OnMembershipResult);
    Sub(() => _network.OnChatMessage += OnChatMessage, () => _network.OnChatMessage -= OnChatMessage);
    Sub(() => _network.OnAuthenticated += OnAuthenticated, () => _network.OnAuthenticated -= OnAuthenticated);
    Sub(() => _network.OnDisconnected += OnNetworkDisconnected, () => _network.OnDisconnected -= OnNetworkDisconnected);
    _network.RefreshLobbies();
    _network.RefreshMyGames();
    _network.RequestActiveGames();
    RefreshLobbies();
    RefreshGames();
    RefreshActiveGames();
    if (NetworkNode.PendingRematch) {
      NetworkNode.PendingRematch = false;
      SelectById(_tribeButton, (int)NetworkNode.LastTribe);
      SelectById(_mapTypeButton, (int)NetworkNode.LastMapType);
      SelectById(_worldSizeButton, (int)NetworkNode.LastWorldSize);
      ClampMaxPlayers();
      var worldSize = SelectedWorldSize();
      var maxPlayers = (uint)Math.Clamp((int)NetworkNode.LastMaxPlayers, (int)LobbyRules.MIN_PLAYERS, (int)LobbyRules.MaxPlayersFor(worldSize));
      _maxPlayersBox.Value = maxPlayers;
      SelectById(_gameModeButton, (int)NetworkNode.LastGameMode);
      SelectById(_timerButton, (int)NetworkNode.LastTimerMode);
      UpdateTribePreview();
      if (_network.Authenticated && _tribeButton.ItemCount > 0) {
        _network.CreateLobby(
          maxPlayers,
          worldSize,
          (uint)_tribeButton.GetSelectedId(),
          (uint)_timerButton.GetSelectedId(),
          (uint)_gameModeButton.GetSelectedId(),
          (uint)_mapTypeButton.GetSelectedId());
        Say("Creating rematch lobby...");
      }
    }
  }

  public override void _ExitTree() {
    base._ExitTree();
    foreach (var cleanup in _cleanups) cleanup();
    _cleanups.Clear();
  }

  public override void _Process(double delta) {
    if (!_hasClock) return;
    var left = _clockRemainingMs - (long)(Time.GetTicksMsec() - _clockReceivedAt);
    var second = left <= 0 ? 0L : (left + 999) / 1000;
    var overdue = CanResolveOverdue(left);
    if (second == _lastClockSecond && overdue == _lastClockOverdue && _clockPlayerId == _lastClockPlayerId) return;
    _lastClockSecond = second;
    _lastClockOverdue = overdue;
    _lastClockPlayerId = _clockPlayerId;
    _skipButton.Visible = _kickButton.Visible = overdue;
    var who = _clockPlayerId == _myGamePlayerId ? "You have" : $"Player {_clockPlayerId} has";
    _clockLabel.Text = left <= 0 ? "Turn overdue" : $"{who} {TimeSpan.FromMilliseconds(left):hh\\:mm\\:ss} left";
  }

  private void Sub(Action subscribe, Action unsubscribe) {
    subscribe();
    _cleanups.Add(unsubscribe);
  }

  private static void SelectById(OptionButton button, int id) {
    var index = button.GetItemIndex(id);
    if (index >= 0) button.Select(index);
  }
  private uint SelectedWorldSize() =>
    _worldSizeButton.ItemCount > 0 ? (uint)_worldSizeButton.GetSelectedId() : DEFAULT_WORLD_SIZE;
  private int SelectedSeed() =>
    int.TryParse(_seedInput.Text.Trim(), out var parsedSeed) ? parsedSeed : 0;
  private uint SelectedPlayers() =>
    (uint)Math.Clamp((int)_maxPlayersBox.Value, (int)LobbyRules.MIN_PLAYERS, (int)LobbyRules.MaxPlayersFor(SelectedWorldSize()));
  private void ClampMaxPlayers() {
    var limit = LobbyRules.MaxPlayersFor(SelectedWorldSize());
    _maxPlayersBox.MaxValue = limit;
    if (_maxPlayersBox.Value > limit) _maxPlayersBox.Value = limit;
  }
  private void CreateLobby() => _network.CreateLobby(
    SelectedPlayers(),
    SelectedWorldSize(),
    (uint)_tribeButton.GetSelectedId(),
    (uint)_timerButton.GetSelectedId(),
    (uint)_gameModeButton.GetSelectedId(),
    (uint)_mapTypeButton.GetSelectedId(),
    SelectedSeed(),
    (byte)_draftModeButton.GetSelectedId(),
    _fogCheck.ButtonPressed,
    _spectatorsCheck.ButtonPressed,
    spectatorDelay: false,
    (byte)_teamButton.GetSelectedId());

  private void OnLobbiesChanged() => RefreshLobbies();
  private void OnMyGamesChanged() => RefreshGames();
  private void OnAuthenticated(bool ok) {
    if (ok) {
      ResetGameView("");
      _network.RequestActiveGames();
    }
    else if (!_network.AuthenticationRetryable) {
      GetTree().ChangeSceneToFile("res://src/Game.tscn");
    }
  }
  private void OnNetworkDisconnected() {
    _activeGames.Clear();
    RefreshActiveGames();
    ResetGameView("Disconnected from the server");
  }
  private void ResetGameView(string status) {
    _openGameId = 0;
    _requestedGameId = 0;
    _awaitingStartedGame = false;
    ClearClock();
    Say(status, error: status.Length > 0);
    _gameStatusLabel.Text = "";
    RefreshLobbies();
    RefreshGames();
  }
  private void Say(string text, bool error = false) {
    _statusLabel.Text = text;
    _statusLabel.Paint(error ? UiTheme.Danger : UiTheme.InkSoft);
  }
  private void ClearClock() {
    _hasClock = false;
    _lastClockSecond = long.MinValue;
    _lastClockOverdue = false;
    _lastClockPlayerId = 0;
    _skipButton.Visible = _kickButton.Visible = false;
    _clockLabel.Text = "";
  }

  private static string TribeName(uint tribe) =>
    Enum.IsDefined((TribeType)tribe) ? ((TribeType)tribe).ToString() : $"Tribe {tribe}";
  private static string MapTypeName(uint mapType) => (MapType)mapType switch {
    MapType.Continents => "Continents",
    MapType.Dryland => "Dryland",
    MapType.Lakes => "Lakes",
    MapType.Archipelago => "Archipelago",
    _ => $"Map {mapType}",
  };
  private static string GameModeName(uint gameMode) => (GameMode)gameMode switch {
    GameMode.Might => "Might",
    GameMode.Perfection => "Perfection",
    GameMode.Glory => "Glory",
    _ => $"Mode {gameMode}",
  };
  private static string BotDifficultyLabel(byte difficulty) => difficulty switch {
    1 => "Easy",
    2 => "Normal",
    3 => "Hard",
    4 => "Crazy",
    _ => "Bot",
  };
  private LobbyData? Room() => _roomId == 0 ? null : _network.Lobbies.FirstOrDefault(l => l.Id == _roomId && l[_network.PlayerId] != null);

  private bool IsLobbyHost(LobbyData? lobby) =>
    lobby != null && lobby.Players.Count > 0 && !lobby.Players[0].IsBot && lobby.Players[0].PlayerId == _network.PlayerId;
  private void OpenGame(ulong gameId) {
    _requestedGameId = gameId;
    _gameStatusLabel.Text = $"Opening game {gameId}...";
    _network.OpenGame(gameId);
  }
  private void SpectateGame(ulong gameId) {
    _requestedGameId = gameId;
    _gameStatusLabel.Text = $"Spectating game {gameId}...";
    _network.SpectateGame(gameId);
  }
  private void EnterPolyGame() {
    if (_switching) return;
    _switching = true;
    GetTree().ChangeSceneToFile(POLY_GAME_SCENE);
  }
  private void PromptResign(ulong gameId) =>
    _question.Ask("Resign", $"You will be eliminated from game {gameId} right away.", "Resign", () => {
      _resignGameId = gameId;
      _network.ResignGame(gameId);
    });
  private void OnKickPressed() {
    if (!CanResolveOverdue() || _viewState == null) return;
    var (game, turn, player) = (_openGameId, _viewState.Turn, _viewState.CurrentPlayer);
    _question.Ask("Kick player", "Remove the player who ran out of time from this match?", "Kick", () => SendOverdueResolution(game, turn, player, true));
  }
  private void SkipOverdue() {
    if (CanResolveOverdue() && _viewState != null) SendOverdueResolution(_openGameId, _viewState.Turn, _viewState.CurrentPlayer, false);
  }
  private void SendOverdueResolution(ulong gameId, uint turn, uint player, bool kick) {
    _pendingOverdueGameId = gameId;
    _network.ResolveOverdueTurn(gameId, turn, player, kick);
  }

  /// <param name="result">Answer of the server.</param>
  /// <param name="lobbyId">Lobby it is about.</param>
  /// <param name="enter">Whether to sit down in it, or to go back to the list when false; null stays where it is.</param>
  private void OnLobbyAction(LobbyActionResult result, ulong lobbyId, bool? enter) {
    if (result == LobbyActionResult.Ok) {
      Say("");
      if (enter == true) _roomId = lobbyId;
      else if (enter == false && _roomId == lobbyId) _roomId = 0;
      if (enter != null) _newMatchWindow.Visible = false;
    }
    else {
      Say($"The server answered: {TechCatalog.Spaced(result.ToString()).ToLowerInvariant()}", error: true);
    }
    RefreshLobbies();
  }
  private void OnLobbyCreated(LobbyActionResult result, ulong id) => OnLobbyAction(result, id, enter: true);
  private void OnLobbyJoined(LobbyActionResult result, ulong id) => OnLobbyAction(result, id, enter: true);
  private void OnLobbyLeft(LobbyActionResult result, ulong id) => OnLobbyAction(result, id, enter: false);
  private void OnReadySet(LobbyActionResult result, ulong id) => OnLobbyAction(result, id, enter: null);
  private void OnSetTeamResponded(SetTeamResponsePacket packet) => OnLobbyAction(packet.Result, packet.LobbyId, enter: null);
  private void OnBotActionResponded(BotActionResponsePacket packet) => OnLobbyAction(packet.Result, packet.LobbyId, enter: null);
  private void OnMatchReplayReceived(MatchReplayPacket packet) {
    if (packet.Result == GameActionResult.Ok) {
      _replayOverlay.Open(packet);
      _historyStatusLabel.Text = "";
    }
    else {
      var error = $"Replay unavailable: {TechCatalog.ActionResultMessage(packet.Result)}";
      _historyStatusLabel.Text = error;
      Say(error, error: true);
    }
  }
  private void OnActiveGamesReceived(ActiveGamesPacket packet) {
    _activeGames.Clear();
    _activeGames.AddRange(packet.Games);
    RefreshActiveGames();
  }

  private void OnGameStarted(GameStartedPacket packet) {
    if (!packet.Players.Any(p => p.PlayerId == _network.PlayerId)) return;
    _awaitingStartedGame = true;
    Say("The match starts!");
    GD.Print($"Game started for lobby {packet.LobbyId} with {packet.Players.Count} players");
  }
  private void OnGameState(GameStatePacket packet) {
    var isRequested = packet.GameId == _requestedGameId;
    var isStarting = _awaitingStartedGame;
    if (packet.GameId != _openGameId && !isRequested && !isStarting) return;
    if (isRequested) _requestedGameId = 0;
    if (packet.Result != GameActionResult.Ok) {
      _gameStatusLabel.Text = $"Game {packet.GameId}: {packet.Result}";
      return;
    }
    if (isRequested || isStarting) {
      _awaitingStartedGame = false;
      _openGameId = packet.GameId;
      EnterPolyGame();
      return;
    }
    if (_openGameId != packet.GameId || packet.Over) ClearClock();
    _openGameId = packet.GameId;
    _viewState = packet;

    var me = packet.Players.FirstOrDefault(p => p.AccountId == _network.PlayerId);
    _myGamePlayerId = me?.PlayerId ?? 0;
    _gameStatusLabel.Text = packet.Over
      ? $"Game {packet.GameId}: over, player {packet.Winner} won"
      : $"Game {packet.GameId}: turn {packet.Turn}, player {packet.CurrentPlayer} plays" +
        (me == null ? "" : $", you have {me.Stars} stars and {me.Score} points");
    RefreshGames();
  }
  private void OnGameClock(GameClockPacket packet) {
    if (packet.GameId != _openGameId) return;
    _clockMode = packet.TimerMode;
    _clockRemainingMs = packet.DeadlineUnixMilliseconds - packet.ServerUnixMilliseconds;
    _clockReceivedAt = Time.GetTicksMsec();
    _clockPlayerId = packet.PlayerId;
    _lastClockSecond = long.MinValue;
    _lastClockOverdue = false;
    _lastClockPlayerId = 0;
    _hasClock = true;
  }
  private void OnGameChanged(ulong gameId) { if (gameId == _openGameId) _network.RequestGameState(gameId); }
  private bool IsMyPlayerAlive(GameStatePacket state) {
    for (var i = 0; i < state.Players.Count; i++) {
      var player = state.Players[i];
      if (player.PlayerId == _myGamePlayerId && player.Alive) return true;
    }
    return false;
  }
  private bool CanResolveOverdue() => CanResolveOverdue(_clockRemainingMs - (long)(Time.GetTicksMsec() - _clockReceivedAt));
  private bool CanResolveOverdue(long remainingMs) => _hasClock && _clockMode == TIMER_DAILY &&
    _viewState is { Over: false } state && state.GameId == _openGameId &&
    state.CurrentPlayer != _myGamePlayerId && IsMyPlayerAlive(state) &&
    remainingMs <= 0;

  private void OnMembershipResult(MembershipResultPacket packet) {
    if (packet.GameId == _pendingOverdueGameId) {
      _pendingOverdueGameId = 0;
      _gameStatusLabel.Text = packet.Result == GameActionResult.Ok ? "Overdue turn resolved" : $"Error: {packet.Result}";
      _network.RequestGameState(packet.GameId);
      return;
    }
    var resigned = packet.GameId == _resignGameId;
    _resignGameId = 0;
    if (packet.Result != GameActionResult.Ok) {
      _gameStatusLabel.Text = $"Game {packet.GameId}: {packet.Result}";
      return;
    }
    if (!resigned && packet.GameId == _openGameId) {
      _openGameId = 0;
      ClearClock();
    }
    _gameStatusLabel.Text = resigned ? $"Game {packet.GameId}: resigned" : $"Game {packet.GameId}: closed";
    RefreshGames();
  }

  private void SubmitChat() {
    var trimmed = _chatInput.Text.Trim();
    if (trimmed.Length == 0 || !_network.Authenticated) return;
    _network.SendChatMessage(0, trimmed);
    _chatInput.Text = "";
  }
}
