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
  private static readonly (string Label, uint Size)[] WORLD_SIZES = [
    ("Tiny (11×11)", 11),
    ("Normal (14×14)", 14),
    ("Large (18×18)", 18),
    ("Huge (24×24)", 24),
    ("Massive (30×30)", 30),
  ];

  private readonly List<Action> _cleanups = [];
  private ItemList _lobbyList = null!, _gameList = null!;
  private OptionButton _tribeButton = null!, _worldSizeButton = null!, _timerButton = null!;
  private SpinBox _maxPlayersBox = null!;
  private Button _createButton = null!, _joinButton = null!, _leaveButton = null!;
  private Button _openButton = null!, _closeButton = null!, _resignButton = null!, _skipButton = null!, _kickButton = null!;
  private CheckButton _readyButton = null!;
  private ConfirmationDialog _kickDialog = null!, _resignDialog = null!;
  private Label _statusLabel = null!, _gameStatusLabel = null!, _clockLabel = null!;

  private NetworkNode _network = null!;
  private GameStatePacket? _viewState;
  private (ulong GameId, uint Turn, uint Player)? _confirmedKick;
  private ulong _openGameId, _requestedGameId, _resignGameId, _pendingOverdueGameId, _clockReceivedAt;
  private uint _clockMode, _clockPlayerId, _myGamePlayerId;
  private long _clockRemainingMs;
  private bool _hasClock, _awaitingStartedGame, _switching;

  public override void _Ready() {
    BuildUi();
    _network = NetworkNode.Instance!;
    Sub(() => _network.OnLobbiesChanged += OnLobbiesChanged, () => _network.OnLobbiesChanged -= OnLobbiesChanged);
    Sub(() => _network.OnMyGamesChanged += OnMyGamesChanged, () => _network.OnMyGamesChanged -= OnMyGamesChanged);
    Sub(() => _network.OnLobbyCreated += OnLobbyCreated, () => _network.OnLobbyCreated -= OnLobbyCreated);
    Sub(() => _network.OnLobbyJoined += OnLobbyJoined, () => _network.OnLobbyJoined -= OnLobbyJoined);
    Sub(() => _network.OnLobbyLeft += OnLobbyLeft, () => _network.OnLobbyLeft -= OnLobbyLeft);
    Sub(() => _network.OnReadySet += OnReadySet, () => _network.OnReadySet -= OnReadySet);
    Sub(() => _network.OnGameStarted += OnGameStarted, () => _network.OnGameStarted -= OnGameStarted);
    Sub(() => _network.OnGameState += OnGameState, () => _network.OnGameState -= OnGameState);
    Sub(() => _network.OnGameChanged += OnGameChanged, () => _network.OnGameChanged -= OnGameChanged);
    Sub(() => _network.OnGameClock += OnGameClock, () => _network.OnGameClock -= OnGameClock);
    Sub(() => _network.OnMembershipResult += OnMembershipResult, () => _network.OnMembershipResult -= OnMembershipResult);
    Sub(() => _network.OnAuthenticated += OnAuthenticated, () => _network.OnAuthenticated -= OnAuthenticated);
    Sub(() => _network.OnDisconnected += OnNetworkDisconnected, () => _network.OnDisconnected -= OnNetworkDisconnected);
    _network.RefreshLobbies();
    _network.RefreshMyGames();
    RefreshList();
    RefreshGameList();
    UpdateButtons();
  }

  public override void _ExitTree() {
    base._ExitTree();
    foreach (var cleanup in _cleanups) cleanup();
    _cleanups.Clear();
  }

  public override void _Process(double delta) {
    if (!_hasClock) return;
    var left = _clockRemainingMs - (long)(Time.GetTicksMsec() - _clockReceivedAt);
    _skipButton.Disabled = _kickButton.Disabled = !CanResolveOverdue();
    var who = _clockPlayerId == _myGamePlayerId ? "You have" : $"Player {_clockPlayerId} has";
    _clockLabel.Text = left <= 0 ? "Turn overdue" : $"{who} {TimeSpan.FromMilliseconds(left):hh\\:mm\\:ss} left";
  }

  private void Sub(Action subscribe, Action unsubscribe) {
    subscribe();
    _cleanups.Add(unsubscribe);
  }

  private void BuildUi() {
    var margin = Add(this, new MarginContainer());
    margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    margin.AddThemeConstantOverride("margin_left", 24);
    margin.AddThemeConstantOverride("margin_top", 20);
    margin.AddThemeConstantOverride("margin_right", 24);
    margin.AddThemeConstantOverride("margin_bottom", 20);

    var root = Add(margin, new VBoxContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      SizeFlagsVertical = SizeFlags.ExpandFill,
    });
    root.AddThemeConstantOverride("separation", 10);

    var headerBar = Add(root, new HBoxContainer());
    headerBar.AddThemeConstantOverride("separation", 8);
    var title = Add(headerBar, new Label { Text = "Lobbies", SizeFlagsHorizontal = SizeFlags.ExpandFill });
    title.AddThemeFontSizeOverride("font_size", 32);
    AddButton(headerBar, "Refresh", () => {
      _network.RefreshLobbies();
      _network.RefreshMyGames();
    });
    AddButton(headerBar, "Logout", () => {
      _network.Logout();
      GetTree().ChangeSceneToFile("res://src/Game.tscn");
    });

    var createBar = Add(root, new HBoxContainer());
    createBar.AddThemeConstantOverride("separation", 8);
    Add(createBar, new Label { Text = "Tribe:" });
    _tribeButton = Add(createBar, new OptionButton());
    var tribes = EmbeddedResources.LoadTribes()?.Tribes ?? [];
    foreach (var entry in tribes) _tribeButton.AddItem(entry.TribeType.ToString(), (int)entry.TribeType);
    if (_tribeButton.ItemCount > 0) _tribeButton.Select(0);

    Add(createBar, new Label { Text = "Map:" });
    _worldSizeButton = Add(createBar, new OptionButton());
    foreach (var (label, size) in WORLD_SIZES) _worldSizeButton.AddItem(label, (int)size);
    _worldSizeButton.Select(_worldSizeButton.GetItemIndex((int)DEFAULT_WORLD_SIZE));

    Add(createBar, new Label { Text = "Players:" });
    _maxPlayersBox = Add(createBar, new SpinBox {
      MinValue = LobbyRules.MIN_PLAYERS,
      MaxValue = LobbyRules.MaxPlayersFor(DEFAULT_WORLD_SIZE),
      Step = 1,
      Rounded = true,
      Value = DEFAULT_MAX_PLAYERS,
    });
    _worldSizeButton.ItemSelected += _ => ClampMaxPlayers();

    Add(createBar, new Label { Text = "Timer:" });
    _timerButton = Add(createBar, new OptionButton());
    _timerButton.AddItem("Live", TIMER_LIVE);
    _timerButton.AddItem("24h", TIMER_DAILY);
    _timerButton.Select(_timerButton.GetItemIndex(TIMER_LIVE));

    _createButton = AddButton(createBar, "Create lobby", () => {
      var worldSize = SelectedWorldSize();
      var maxPlayers = (uint)Math.Clamp((int)_maxPlayersBox.Value, (int)LobbyRules.MIN_PLAYERS, (int)LobbyRules.MaxPlayersFor(worldSize));
      _network.CreateLobby(maxPlayers, worldSize, (uint)_tribeButton.GetSelectedId(), (uint)_timerButton.GetSelectedId());
    });

    _lobbyList = AddList(root);
    var bottomBar = Add(root, new HBoxContainer());
    bottomBar.AddThemeConstantOverride("separation", 8);
    _joinButton = AddButton(bottomBar, "Join", () =>
      WithSelectedLobby(l => _network.JoinLobby(l.Id, (uint)_tribeButton.GetSelectedId())));
    _leaveButton = AddButton(bottomBar, "Leave", () => WithSelectedLobby(l => _network.LeaveLobby(l.Id)));
    _readyButton = Add(bottomBar, new CheckButton { Text = "Ready" });
    _readyButton.Toggled += ready => WithSelectedLobby(l => {
      if (l[_network.PlayerId] != null) _network.SetReady(l.Id, ready);
    });
    _statusLabel = Add(bottomBar, new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill });

    AddHeading(root, "My games", 24);
    _gameList = AddList(root);
    _gameList.ItemActivated += index => {
      var id = _gameList.GetItemMetadata((int)index).AsUInt64();
      if (id != 0) OpenGame(id);
    };
    var gamesBar = Add(root, new HBoxContainer());
    gamesBar.AddThemeConstantOverride("separation", 8);
    _openButton = AddButton(gamesBar, "Open", () => WithSelectedGame(OpenGame));
    _closeButton = AddButton(gamesBar, "Close", () => { if (_openGameId != 0) _network.CloseGame(_openGameId); });
    _resignButton = AddButton(gamesBar, "Resign", () => WithSelectedGame(PromptResign));
    _skipButton = AddButton(gamesBar, "Skip overdue turn", SkipOverdue, disabled: true);
    _kickButton = AddButton(gamesBar, "Kick overdue player", OnKickPressed, disabled: true);
    _gameStatusLabel = Add(gamesBar, new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill });
    _clockLabel = Add(gamesBar, new Label());

    _kickDialog = AddDialog("Kick overdue player", "Kick", OnKickConfirmed, "Eliminate the player whose turn is overdue?");
    _resignDialog = AddDialog("Resign", "Resign", () => { if (_resignGameId != 0) _network.ResignGame(_resignGameId); });
  }

  private static T Add<T>(Node parent, T node) where T : Node {
    parent.AddChild(node);
    return node;
  }
  private static void AddHeading(Node parent, string text, int fontSize) =>
    Add(parent, new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Left })
      .AddThemeFontSizeOverride("font_size", fontSize);
  private static Button AddButton(Node parent, string text, Action onPressed, bool disabled = false) {
    var button = Add(parent, new Button { Text = text, Disabled = disabled });
    button.Pressed += onPressed;
    return button;
  }
  private ItemList AddList(Node parent) {
    var list = Add(parent, new ItemList {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      SizeFlagsVertical = SizeFlags.ExpandFill,
      CustomMinimumSize = new Vector2(0, 140),
    });
    list.ItemSelected += _ => UpdateButtons();
    return list;
  }
  private ConfirmationDialog AddDialog(string title, string okText, Action onConfirmed, string? text = null) {
    var dialog = Add(this, new ConfirmationDialog { Title = title, OkButtonText = okText });
    if (text != null) dialog.DialogText = text;
    dialog.Confirmed += onConfirmed;
    return dialog;
  }

  private uint SelectedWorldSize() =>
    _worldSizeButton.ItemCount > 0 ? (uint)_worldSizeButton.GetSelectedId() : DEFAULT_WORLD_SIZE;
  private void ClampMaxPlayers() {
    var limit = LobbyRules.MaxPlayersFor(SelectedWorldSize());
    _maxPlayersBox.MaxValue = limit;
    if (_maxPlayersBox.Value > limit) _maxPlayersBox.Value = limit;
  }

  private void OnLobbiesChanged() {
    RefreshList();
    UpdateButtons();
  }
  private void OnMyGamesChanged() {
    RefreshGameList();
    UpdateButtons();
  }
  private void OnAuthenticated(bool ok) {
    if (ok) ResetGameView("");
    else if (!_network.AuthenticationRetryable) GetTree().ChangeSceneToFile("res://src/Game.tscn");
  }
  private void OnNetworkDisconnected() {
    _readyButton.SetPressedNoSignal(false);
    ResetGameView("Disconnected from the server");
  }
  private void ResetGameView(string status) {
    _openGameId = 0;
    _requestedGameId = 0;
    _awaitingStartedGame = false;
    ClearClock();
    _statusLabel.Text = status;
    _gameStatusLabel.Text = "";
    UpdateButtons();
  }
  private void ClearClock() {
    _hasClock = false;
    _skipButton.Disabled = _kickButton.Disabled = true;
    _clockLabel.Text = "";
  }

  private static void PopulateList<T>(ItemList list, IEnumerable<T> items, ulong selectedId, Func<T, ulong> getId, Func<T, string> format) {
    list.Clear();
    foreach (var item in items) {
      var id = getId(item);
      var index = list.AddItem(format(item));
      list.SetItemMetadata(index, id);
      if (id == selectedId) list.Select(index);
    }
  }
  private static string TribeName(uint tribe) =>
    Enum.IsDefined((TribeType)tribe) ? ((TribeType)tribe).ToString() : $"Tribe {tribe}";
  private string FormatLobby(LobbyData l) {
    var mode = l.TimerMode == TIMER_LIVE ? "live" : "24h";
    var players = l.Players.Count == 0
      ? ""
      : $" — [{string.Join(", ", l.Players.Select(p => $"{p.Name} ({TribeName(p.Tribe)})"))}]";
    var flags = (l.Starting ? " (starting)" : "") + (l[_network.PlayerId] != null ? " (joined)" : "");
    return $"Lobby {l.Id} — {l.PlayersCount}/{l.MaxPlayers} players ({l.ReadyCount} ready), {l.WorldSize}×{l.WorldSize}, {mode}{players}{flags}";
  }
  private void RefreshList() => PopulateList(
    _lobbyList, _network.Lobbies.OrderBy(l => l.Id), SelectedLobby()?.Id ?? 0, l => l.Id, FormatLobby);
  private void RefreshGameList() => PopulateList(
    _gameList, _network.MyGames.OrderBy(id => id), SelectedId(_gameList), id => id,
    id => id == _openGameId ? $"Game {id} (open)" : $"Game {id}");

  private static ulong SelectedId(ItemList list) =>
    list.GetSelectedItems() is { Length: > 0 } selected ? list.GetItemMetadata(selected[0]).AsUInt64() : 0;
  private LobbyData? SelectedLobby() =>
    SelectedId(_lobbyList) is var id && id != 0 ? _network.Lobbies.FirstOrDefault(l => l.Id == id) : null;
  private void WithSelectedLobby(Action<LobbyData> action) { if (SelectedLobby() is { } lobby) action(lobby); }
  private void WithSelectedGame(Action<ulong> action) { if (SelectedId(_gameList) is var id && id != 0) action(id); }

  private void UpdateButtons() {
    var lobby = SelectedLobby();
    var member = lobby?[_network.PlayerId];
    _createButton.Disabled = !_network.Authenticated || _tribeButton.ItemCount == 0;
    _joinButton.Disabled = lobby == null || member != null;
    _leaveButton.Disabled = _readyButton.Disabled = member == null;
    _readyButton.SetPressedNoSignal(member?.Ready ?? false);
    var gameId = SelectedId(_gameList);
    _openButton.Disabled = gameId == 0 || gameId == _openGameId;
    _closeButton.Disabled = _openGameId == 0;
    _resignButton.Disabled = gameId == 0;
  }

  private void OpenGame(ulong gameId) {
    _requestedGameId = gameId;
    _gameStatusLabel.Text = $"Opening game {gameId}...";
    _network.OpenGame(gameId);
  }
  private void EnterPolyGame() {
    if (_switching) return;
    _switching = true;
    GetTree().ChangeSceneToFile(POLY_GAME_SCENE);
  }
  private void PromptResign(ulong gameId) {
    _resignGameId = gameId;
    _resignDialog.DialogText = $"Resign from game {gameId}? This eliminates you and cannot be undone.";
    _resignDialog.PopupCentered();
  }
  private void OnKickPressed() {
    if (!CanResolveOverdue() || _viewState == null) return;
    _confirmedKick = (_openGameId, _viewState.Turn, _viewState.CurrentPlayer);
    _kickDialog.PopupCentered();
  }
  private void OnKickConfirmed() {
    if (_confirmedKick is not { } req) return;
    SendOverdueResolution(req.GameId, req.Turn, req.Player, true);
    _confirmedKick = null;
  }
  private void SkipOverdue() {
    if (CanResolveOverdue() && _viewState != null) SendOverdueResolution(_openGameId, _viewState.Turn, _viewState.CurrentPlayer, false);
  }
  private void SendOverdueResolution(ulong gameId, uint turn, uint player, bool kick) {
    _pendingOverdueGameId = gameId;
    _network.ResolveOverdueTurn(gameId, turn, player, kick);
  }

  private void OnLobbyAction(LobbyActionResult result, string? verb, ulong lobbyId) {
    if (result != LobbyActionResult.Ok) _statusLabel.Text = $"Error: {result}";
    else if (verb != null) _statusLabel.Text = $"{verb} lobby {lobbyId}";
    UpdateButtons();
  }
  private void OnLobbyCreated(LobbyActionResult result, ulong id) => OnLobbyAction(result, "Created", id);
  private void OnLobbyJoined(LobbyActionResult result, ulong id) => OnLobbyAction(result, "Joined", id);
  private void OnLobbyLeft(LobbyActionResult result, ulong id) => OnLobbyAction(result, "Left", id);
  private void OnReadySet(LobbyActionResult result, ulong id) => OnLobbyAction(result, null, id);

  private void OnGameStarted(GameStartedPacket packet) {
    if (!packet.Players.Any(p => p.PlayerId == _network.PlayerId)) return;
    _awaitingStartedGame = true;
    _statusLabel.Text = $"Game {packet.LobbyId} started! Opening...";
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
    RefreshGameList();
    UpdateButtons();
  }
  private void OnGameClock(GameClockPacket packet) {
    if (packet.GameId != _openGameId) return;
    _clockMode = packet.TimerMode;
    _clockRemainingMs = packet.DeadlineUnixMilliseconds - packet.ServerUnixMilliseconds;
    _clockReceivedAt = Time.GetTicksMsec();
    _clockPlayerId = packet.PlayerId;
    _hasClock = true;
  }
  private void OnGameChanged(ulong gameId) { if (gameId == _openGameId) _network.RequestGameState(gameId); }
  private bool CanResolveOverdue() => _hasClock && _clockMode == TIMER_DAILY &&
    _viewState is { Over: false } state && state.GameId == _openGameId &&
    state.CurrentPlayer != _myGamePlayerId && state.Players.Any(p => p.PlayerId == _myGamePlayerId && p.Alive) &&
    _clockRemainingMs <= (long)(Time.GetTicksMsec() - _clockReceivedAt);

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
    RefreshGameList();
    UpdateButtons();
  }
}
