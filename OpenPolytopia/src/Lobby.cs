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
  private const uint DEFAULT_MAX_PLAYERS = 4;
  private const int TIMER_LIVE = 0, TIMER_DAILY = 1;

  private readonly List<Action> _cleanups = [];
  private ItemList _lobbyList = null!, _gameList = null!;
  private OptionButton _tribeButton = null!, _timerButton = null!;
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
  private bool _hasClock;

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
    var root = Add(this, new VBoxContainer());
    root.SetAnchorsPreset(LayoutPreset.FullRect);
    root.AddThemeConstantOverride("separation", 8);
    AddHeading(root, "Lobbies", 32);

    var topBar = Add(root, new HBoxContainer());
    _tribeButton = Add(topBar, new OptionButton());
    foreach (var tribe in Enum.GetValues<TribeType>()) _tribeButton.AddItem(tribe.ToString(), (int)tribe);
    _tribeButton.Select(0);

    _timerButton = Add(topBar, new OptionButton());
    _timerButton.AddItem("Live", TIMER_LIVE);
    _timerButton.AddItem("24h", TIMER_DAILY);
    _timerButton.Select(_timerButton.GetItemIndex(TIMER_DAILY));

    _createButton = AddButton(topBar, "Create lobby", () =>
      _network.CreateLobby(DEFAULT_MAX_PLAYERS, (uint)_tribeButton.GetSelectedId(), (uint)_timerButton.GetSelectedId()));
    AddButton(topBar, "Refresh", () => {
      _network.RefreshLobbies();
      _network.RefreshMyGames();
    });
    AddButton(topBar, "Logout", () => {
      _network.Logout();
      GetTree().ChangeSceneToFile("res://src/Game.tscn");
    });

    _lobbyList = AddList(root);
    var bottomBar = Add(root, new HBoxContainer());
    _joinButton = AddButton(bottomBar, "Join", () =>
      WithSelectedLobby(l => _network.JoinLobby(l.Id, (uint)_tribeButton.GetSelectedId())));
    _leaveButton = AddButton(bottomBar, "Leave", () => WithSelectedLobby(l => _network.LeaveLobby(l.Id)));
    _readyButton = Add(bottomBar, new CheckButton { Text = "Ready" });
    _readyButton.Toggled += ready => WithSelectedLobby(l => {
      if (l[_network.PlayerId] != null) _network.SetReady(l.Id, ready);
    });
    _statusLabel = Add(bottomBar, new Label());

    AddHeading(root, "My games", 24);
    _gameList = AddList(root);
    var gamesBar = Add(root, new HBoxContainer());
    _openButton = AddButton(gamesBar, "Open", () => WithSelectedGame(OpenGame));
    _closeButton = AddButton(gamesBar, "Close", () => { if (_openGameId != 0) _network.CloseGame(_openGameId); });
    _resignButton = AddButton(gamesBar, "Resign", () => WithSelectedGame(PromptResign));
    _skipButton = AddButton(gamesBar, "Skip overdue turn", SkipOverdue, disabled: true);
    _kickButton = AddButton(gamesBar, "Kick overdue player", OnKickPressed, disabled: true);
    _gameStatusLabel = Add(gamesBar, new Label());
    _clockLabel = Add(gamesBar, new Label());

    _kickDialog = AddDialog("Kick overdue player", "Kick", OnKickConfirmed, "Eliminate the player whose turn is overdue?");
    _resignDialog = AddDialog("Resign", "Resign", () => { if (_resignGameId != 0) _network.ResignGame(_resignGameId); });
  }

  private static T Add<T>(Node parent, T node) where T : Node {
    parent.AddChild(node);
    return node;
  }
  private static void AddHeading(Node parent, string text, int fontSize) =>
    Add(parent, new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center })
      .AddThemeFontSizeOverride("font_size", fontSize);
  private static Button AddButton(Node parent, string text, Action onPressed, bool disabled = false) {
    var button = Add(parent, new Button { Text = text, Disabled = disabled });
    button.Pressed += onPressed;
    return button;
  }
  private ItemList AddList(Node parent) {
    var list = Add(parent, new ItemList { SizeFlagsVertical = SizeFlags.ExpandFill });
    list.ItemSelected += _ => UpdateButtons();
    return list;
  }
  private ConfirmationDialog AddDialog(string title, string okText, Action onConfirmed, string? text = null) {
    var dialog = Add(this, new ConfirmationDialog { Title = title, OkButtonText = okText });
    if (text != null) dialog.DialogText = text;
    dialog.Confirmed += onConfirmed;
    return dialog;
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
  private void RefreshList() => PopulateList(
    _lobbyList, _network.Lobbies.OrderBy(l => l.Id), SelectedLobby()?.Id ?? 0, l => l.Id,
    l => $"Lobby {l.Id} — {l.PlayersCount}/{l.MaxPlayers} players, {l.ReadyCount} ready, {(l.TimerMode == TIMER_LIVE ? "live" : "24h")}" +
         (l.Starting ? " (starting)" : "") + (l[_network.PlayerId] != null ? " (joined)" : ""));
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
    _createButton.Disabled = !_network.Authenticated;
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
    if (_network.Lobbies.FirstOrDefault(l => l.Id == packet.LobbyId) is { } lobby && lobby[_network.PlayerId] == null) return;
    _statusLabel.Text = $"Game {packet.LobbyId} started!";
    GD.Print($"Game started for lobby {packet.LobbyId} with {packet.Players.Count} players");
  }
  private void OnGameState(GameStatePacket packet) {
    if (packet.GameId != _openGameId && packet.GameId != _requestedGameId) return;
    if (packet.GameId == _requestedGameId) _requestedGameId = 0;
    if (packet.Result != GameActionResult.Ok) {
      _gameStatusLabel.Text = $"Game {packet.GameId}: {packet.Result}";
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
