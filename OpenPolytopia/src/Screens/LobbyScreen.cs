namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>Where players meet: the tables where matches are being prepared, and the matches this account is playing.</summary>
public partial class LobbyScreen : Control {
  private const string POLY_GAME_SCENE = "res://src/Screens/MatchScreen.tscn";
  private const int TIMER_LIVE = 0, TIMER_DAILY = 1, TIMER_NONE = 2;
  private const byte DRAFT_FREE = 0, DRAFT_UNIQUE = 1, DRAFT_MIRROR = 2;
  private const byte BRACKET_1V1 = 0, BRACKET_FFA = 1, BRACKET_TEAM = 2; // cspell:ignore Ffa
  private const int TAB_PLAY = 0, TAB_LEADERBOARD = 1, TAB_HISTORY = 2;
  private const int MAX_CHAT_MESSAGES = 30;
  /// <summary>Tables tell what happens to them, matches have to be asked.</summary>
  private const double GAMES_INTERVAL = 10.0;

  private readonly List<Action> _cleanups = [];
  private readonly List<ActiveGameInfo> _activeGames = [];
  private readonly List<TribeType> _availableTribes = [];
  /// <summary>The tribe to play in the next match; the one of an open table is in its seat.</summary>
  private TribeType _tribe;

  private NetworkNode _network = null!;
  private ulong _requestedGameId, _resignGameId;
  /// <summary>A match that is waiting for whoever is here.</summary>
  private ulong _callingId;
  /// <summary>Table to join as soon as a free tribe is chosen.</summary>
  private ulong _joiningId;
  /// <summary>Bots that sit down again as soon as the table for another match is there.</summary>
  private List<LobbyPlayerData> _oldBots = [];
  /// <summary>The same for who plays at this computer.</summary>
  private List<LobbyPlayerData> _oldFriends = [];
  private bool _awaitingStartedGame, _switching;
  /// <summary>Whether the server is still busy finding a table for the player: whoever presses twice doesn't want two of them.</summary>
  private bool _isSittingDown;
  private int _activeTab = TAB_PLAY;
  private byte _leaderboardBracket = BRACKET_1V1;

  public override void _Ready() {
    _network = NetworkNode.Instance!;
    if (Settings.Instance is { } settings) settings.AtHome = _network.AtHome;
    _tribe = Settings.Instance?.Tribe ?? TribeType.Imperius;
    BuildUi();
    MusicPlayer.Instance?.Welcome([]);
    MusicPlayer.Instance?.Play(Mood.Menu);
    Sub(() => _network.OnLobbiesChanged += RefreshLobbies, () => _network.OnLobbiesChanged -= RefreshLobbies);
    Sub(() => _network.OnMyGamesChanged += RefreshGames, () => _network.OnMyGamesChanged -= RefreshGames);
    Sub(() => _network.OnLobbyCreated += OnTableJoined, () => _network.OnLobbyCreated -= OnTableJoined);
    Sub(() => _network.OnLobbyJoined += OnTableJoined, () => _network.OnLobbyJoined -= OnTableJoined);
    Sub(() => _network.OnLobbyLeft += OnTableLeft, () => _network.OnLobbyLeft -= OnTableLeft);
    Sub(() => _network.OnReadySet += OnReadySet, () => _network.OnReadySet -= OnReadySet);
    Sub(() => _network.SetTeamResponded += OnSetTeamResponded, () => _network.SetTeamResponded -= OnSetTeamResponded);
    Sub(() => _network.SetTribeResponded += OnSetTribeResponded, () => _network.SetTribeResponded -= OnSetTribeResponded);
    Sub(() => _network.BotActionResponded += OnBotActionResponded, () => _network.BotActionResponded -= OnBotActionResponded);
    Sub(() => _network.HostActionResponded += OnHostActionResponded, () => _network.HostActionResponded -= OnHostActionResponded);
    Sub(() => _network.ActiveGamesReceived += OnActiveGamesReceived, () => _network.ActiveGamesReceived -= OnActiveGamesReceived);
    Sub(() => _network.OnDaily += OnDaily, () => _network.OnDaily -= OnDaily);
    Sub(() => _network.OnDailyReady += OnDailyReady, () => _network.OnDailyReady -= OnDailyReady);
    Sub(() => _network.LeaderboardReceived += OnLeaderboardReceived, () => _network.LeaderboardReceived -= OnLeaderboardReceived);
    Sub(() => _network.MatchHistoryReceived += OnMatchHistoryReceived, () => _network.MatchHistoryReceived -= OnMatchHistoryReceived);
    Sub(() => _network.MatchReplayReceived += OnMatchReplayReceived, () => _network.MatchReplayReceived -= OnMatchReplayReceived);
    Sub(() => _network.OnGameStarted += OnGameStarted, () => _network.OnGameStarted -= OnGameStarted);
    Sub(() => _network.OnGameState += OnGameState, () => _network.OnGameState -= OnGameState);
    Sub(() => _network.OnMembershipResult += OnMembershipResult, () => _network.OnMembershipResult -= OnMembershipResult);
    Sub(() => _network.OnChatMessage += OnChatMessage, () => _network.OnChatMessage -= OnChatMessage);
    Sub(() => _network.OnCalledBack += OnCalledBack, () => _network.OnCalledBack -= OnCalledBack);
    Sub(() => _network.OnAuthenticated += OnAuthenticated, () => _network.OnAuthenticated -= OnAuthenticated);
    Sub(() => _network.OnDisconnected += OnNetworkDisconnected, () => _network.OnDisconnected -= OnNetworkDisconnected);
    ListenAboutMedals();
    ListenAboutPaint();
    _offer = new ParcelOffer(_parcel, (words, isBad) => Say(words, isBad));
    if (Postman.Instance is { } postman) Sub(() => postman.Changed += _offer.Read, () => postman.Changed -= _offer.Read);
    var clock = new Timer { WaitTime = GAMES_INTERVAL, Autostart = true };
    clock.Timeout += AskAboutGames;
    AddChild(clock);

    _network.RefreshLobbies();
    _network.RequestDaily();
    AskAboutGames();
    RefreshLobbies();
    RefreshGames();
    RefreshActiveGames();
    _gazette.Deliver();
    if (!NetworkNode.PendingRematch) return;
    NetworkNode.PendingRematch = false;
    if (_network.Authenticated) SetTable(NetworkNode.LastTable);
  }

  public override void _ExitTree() {
    base._ExitTree();
    foreach (var cleanup in _cleanups) cleanup();
    _cleanups.Clear();
  }

  /// <summary>What lies on top of a table is the first to go, whoever has the keyboard below it.</summary>
  public override void _Input(InputEvent @event) {
    if (@event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } || ((Control[])[_house, _pots]).FirstOrDefault(window => window.Visible) is not { } window) return;
    window.Visible = false;
    GetViewport().SetInputAsHandled();
  }

  /// <summary>Goes back one step: closes what was opened last, down to the list of tables.</summary>
  public override void _UnhandledKeyInput(InputEvent @event) {
    if (@event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
    if (_replayOverlay.Visible) return;
    if (_chatPanel.Visible) _chatToggle.ButtonPressed = false;
    else if (_activeTab != TAB_PLAY) SwitchTab(TAB_PLAY);
    else if (_tableView.Visible) ShowTable(0);
    else return;
    GetViewport().SetInputAsHandled();
  }

  private void Sub(Action subscribe, Action unsubscribe) {
    subscribe();
    _cleanups.Add(unsubscribe);
  }

  private void AskAboutGames() {
    if (_activeTab != TAB_PLAY) return;
    _network.RefreshMyGames();
    _network.RequestActiveGames();
  }

  // Going to a table, and away from it ------------------------------------------------------------------------------------

  /// <summary>Sets a table right away: everything about it can be changed while the others sit down.</summary>
  /// <param name="like">Another table to do it like; otherwise, like the last one.</param>
  private void SetTable(LobbyData? like = null) {
    if (_isSittingDown) return;
    _isSittingDown = true;
    var rules = Settings.Instance?.Table ?? new CreateLobbyPacket { WorldSize = 14, MaxPlayers = 4, TimerMode = TIMER_LIVE };
    _oldBots = like?.Players.Where(p => p.IsBot).ToList() ?? [];
    _oldFriends = _network.AtHome ? like?.Players.Where(p => !p.IsBot && p.PlayerId != _network.PlayerId).ToList() ?? [] : [];
    if (like != null) {
      (rules.MapType, rules.WorldSize, rules.MaxPlayers, rules.GameMode, rules.TimerMode) = (like.MapType, like.WorldSize, like.MaxPlayers, like.GameMode, like.TimerMode);
      (rules.TribeDraftMode, rules.Teams, rules.FogEnabled, rules.AllowSpectators, rules.House) = (like.TribeDraftMode, like.Teams, like.FogEnabled, like.AllowSpectators, (uint)like.House);
      // The match of the day has no clock, but among people somebody has to keep the time.
      if (rules.TimerMode == TIMER_NONE && !_network.AtHome) rules.TimerMode = TIMER_LIVE;
    }
    // At home there is nobody else to wait for.
    else if (_network.AtHome)
      _oldBots = [.. Enumerable.Range(1, (int)rules.MaxPlayers - 1).Select(_ => new LobbyPlayerData { IsBot = true, BotDifficulty = Settings.Instance?.BotDifficulty ?? 2, Tribe = uint.MaxValue })];
    rules.Tribe = (uint)_tribe;
    _network.CreateLobby(rules);
  }

  /// <summary>Sits down at a table, after choosing another tribe if somebody there already has this one.</summary>
  private void Join(LobbyData table) {
    if (table.TribeDraftMode == DRAFT_UNIQUE && table.Players.Any(p => p.Tribe == (uint)_tribe)) ChooseTribe(joining: table);
    else Join(table.Id, _tribe);
  }

  private void Join(ulong table, TribeType tribe) {
    if (_isSittingDown) return;
    _isSittingDown = true;
    _network.JoinLobby(table, tribe);
  }

  /// <summary>What the player has at the table on screen, or will have at the next one.</summary>
  private TribeType MyTribe => Table()?[_network.PlayerId] is { } seat ? (TribeType)seat.Tribe : _tribe;

  /// <summary>
  /// Opens the window of the tribes. At a table the choice counts right away, and the tribes that nobody else can have
  /// there are marked.
  /// </summary>
  /// <param name="player">Who is changing: the player, or a bot.</param>
  /// <param name="joining">Table that is waiting for the choice to let the player in.</param>
  private void ChooseTribe(LobbyPlayerData? player = null, LobbyData? joining = null) {
    var table = joining ?? Table();
    if (table is { Starting: true }) return;
    (_joiningId, _dressing) = (joining?.Id ?? 0, player != null && player.PlayerId != _network.PlayerId ? player.PlayerId : 0);
    var color = table != null && player != null ? SeatColor(table, player) : MyColor;
    _tribePicker.Open(_availableTribes, player != null ? (TribeType)player.Tribe : MyTribe, color, tribe => table is { TribeDraftMode: DRAFT_UNIQUE }
      ? table.Players.FirstOrDefault(p => p.Tribe == (uint)tribe && p.PlayerId != (player?.PlayerId ?? _network.PlayerId)) is { } owner ? NameOf(owner) : null
      : null, _dressing != 0 ? player!.Name : null, WinsWith, _dressing != 0 ? player!.Kit : null);
  }

  private void OnTribePicked(TribeType tribe) {
    if (_dressing != 0) {
      if (Table() is { } mine && mine[_dressing] is { } bot) ChangeSeat(mine, bot, seat => seat.Tribe = (uint)tribe);
      _dressing = 0;
      return;
    }
    _tribe = tribe;
    if (Settings.Instance is { } settings) settings.Tribe = tribe;
    if (_joiningId != 0) Join(_joiningId, tribe);
    else if (Table() is { } table) _network.SetTribe(table.Id, tribe);
    _joiningId = 0;
    ShowMyTribe();
  }

  // Answers of the server ------------------------------------------------------------------------------------------------------

  private void OnTableJoined(LobbyActionResult result, ulong id) {
    _isSittingDown = false;
    if (!Accepted(result)) return;
    ShowTable(id);
    foreach (var friend in _oldFriends) AsHost(() => _network.SeatFriend(id, friend.Name, friend.Tribe));
    foreach (var bot in _oldBots) _network.AddBot(id, bot.BotDifficulty, bot.Tribe, bot.TeamId);
    _oldFriends.Clear();
    _oldBots.Clear();
  }
  private void OnTableLeft(LobbyActionResult result, ulong id) {
    if (Accepted(result) && _tableId == id) ShowTable(0);
  }
  private void OnReadySet(LobbyActionResult result, ulong id) {
    _readyUnheard = Math.Max(0, _readyUnheard - 1);
    Accepted(result);
  }
  private void OnSetTeamResponded(SetTeamResponsePacket packet) => Accepted(packet.Result);
  private void OnSetTribeResponded(SetTribeResponsePacket packet) => Accepted(packet.Result);
  private void OnBotActionResponded(BotActionResponsePacket packet) => Accepted(packet.Result);
  private void OnHostActionResponded(HostActionResponsePacket packet) {
    _unanswered = Math.Max(0, _unanswered - 1);
    if (_unanswered == 0) (_isStarting, _seatsAsked) = (false, 0);
    Accepted(packet.Result);
  }

  /// <summary>Tells the player if something could not be done, and puts everything back as it is on the server.</summary>
  private bool Accepted(LobbyActionResult result) {
    if (result == LobbyActionResult.Ok) {
      Say("");
      return true;
    }
    Say(Refusal(result), error: true);
    SoundManager.Instance?.PlayError();
    // Whatever has been pressed can be pressed again.
    _seatsOnShow = "";
    RefreshLobbies();
    return false;
  }

  private static string Refusal(LobbyActionResult result) => result switch {
    LobbyActionResult.LobbyNotFound => "That table is not there any more",
    LobbyActionResult.LobbyAlreadyStarted => "That match has already started",
    LobbyActionResult.LobbyFull => "Somebody took the last seat",
    LobbyActionResult.TribeTaken => "Somebody already plays that tribe here: choose another one",
    LobbyActionResult.TooManyLobbies => "You are already sitting at too many tables",
    LobbyActionResult.NoRoom => "There are too many people here for that map",
    LobbyActionResult.NotEnoughPlayers => "A match needs at least two players",
    LobbyActionResult.NotEverybodyReady => "Somebody is not ready yet",
    LobbyActionResult.OneTeam => "Everybody is in the same team: somebody has to change",
    LobbyActionResult.NotHost => "Only the host can do that",
    LobbyActionResult.PaintTaken => "Somebody has just taken that paint",
    _ => $"The server answered: {TechCatalog.Spaced(result.ToString()).ToLowerInvariant()}",
  };

  /// <summary>Says something about the table on screen, or above the list of all of them.</summary>
  private void Say(string text, bool error = false) {
    _statusLabel.Text = text;
    _statusLabel.Paint(error ? UiTheme.Danger : UiTheme.InkSoft);
    if (_complaint == text) return;
    _complaint = error ? text : "";
    if (Table() is { } table) ShowWaiting(table, Decides(table));
  }

  private void OnAuthenticated(bool ok) {
    if (ok) {
      Say("");
      _network.RefreshLobbies();
      _network.RequestDaily();
      _network.RequestMedals();
      AskAboutGames();
    }
    else if (!_network.AuthenticationRetryable) GetTree().ChangeSceneToFile("res://src/Screens/StartScreen.tscn");
  }

  private void OnNetworkDisconnected() {
    if (_network.IsElsewhere) {
      GetTree().ChangeSceneToFile("res://src/Screens/StartScreen.tscn");
      return;
    }
    _activeGames.Clear();
    RefreshActiveGames();
    (_requestedGameId, _awaitingStartedGame, _isSittingDown, _seen) = (0, false, false, null);
    (_unanswered, _readyUnheard, _isStarting, _seatsOnShow) = (0, 0, false, "");
    RefreshLobbies();
    RefreshGames();
    Say(_network.Incompatible ? StartScreen.IncompatibleMessage : _network.AtHome ? "The table is changing hands. One moment..." : "The connection is gone. Trying again...", error: !_network.AtHome);
    if (_network.Incompatible) _offer.TurnedAway(_network.Server);
  }

  private static string TribeName(uint tribe) => TechCatalog.TribeName((TribeType)tribe);
  internal static string MapTypeName(uint mapType) => MAP_TYPES.FirstOrDefault(map => map.Type == (MapType)mapType).Label ?? $"Map {mapType}";
  private static string GameModeName(uint gameMode) => GAME_MODES.FirstOrDefault(mode => mode.Mode == (GameMode)gameMode).Label ?? $"Mode {gameMode}";
  private static void SelectById(OptionButton button, int id) {
    var index = button.GetItemIndex(id);
    if (index >= 0) button.Select(index);
  }

  // Matches ------------------------------------------------------------------------------------------------------------------------

  private void OpenGame(ulong gameId, bool spectate = false) {
    if (_requestedGameId == gameId) return;
    _requestedGameId = gameId;
    _gameStatusLabel.Text = "Opening the match...";
    if (spectate) _network.SpectateGame(gameId);
    // At this computer a match opens for whoever has to play.
    else if (_network.AtHome && _network.MyGames.FirstOrDefault(game => game.GameId == gameId) is { } match &&
             match.Players.FirstOrDefault(p => p.PlayerId == match.CurrentPlayer) is { IsBot: false, Alive: true } next && next != MeIn(match))
      _network.SitDown(gameId, next.PlayerId);
    else _network.OpenGame(gameId);
  }

  private void PromptResign(MyGameInfo game) =>
    _question.Ask("Resign", $"You will be out of \"{game.Name}\" right away.", "Resign", () => {
      _resignGameId = game.GameId;
      _network.ResignGame(game.GameId);
    });

  private void OnMatchReplayReceived(MatchReplayPacket packet) {
    if (packet.Result == GameActionResult.Ok) {
      _replayOverlay.Open(packet);
      SayOfHistory("");
    }
    else SayOfHistory($"Replay unavailable: {TechCatalog.ActionResultMessage(packet.Result)}");
  }

  private void OnActiveGamesReceived(ActiveGamesPacket packet) {
    _activeGames.Clear();
    _activeGames.AddRange(packet.Games);
    RefreshActiveGames();
  }

  private void OnGameStarted(GameStartedPacket packet) {
    if (!packet.Players.Any(p => p.PlayerId == _network.PlayerId)) return;
    _awaitingStartedGame = true;
    CallBack();
  }

  private void OnGameState(GameStatePacket packet) {
    if (packet.GameId != _requestedGameId && !_awaitingStartedGame) return;
    _requestedGameId = 0;
    if (packet.Result != GameActionResult.Ok) {
      _gameStatusLabel.Text = $"The match can't be opened: {TechCatalog.ActionResultMessage(packet.Result)}";
      return;
    }
    if (_switching) return;
    _switching = true;
    GetTree().ChangeSceneToFile(POLY_GAME_SCENE);
  }

  private void OnMembershipResult(MembershipResultPacket packet) {
    if (packet.GameId != _resignGameId) return;
    _resignGameId = 0;
    _gameStatusLabel.Text = packet.Result == GameActionResult.Ok ? "You are out of that match" : TechCatalog.ActionResultMessage(packet.Result);
  }
}
