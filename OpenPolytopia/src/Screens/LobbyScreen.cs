namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>
/// Where players meet: the tables where matches are being prepared, the matches that this account is playing, and what is left of the ones that are over.
/// Everything on the screen is a part of its own, see <c>src/Lobby</c>. This is only what connects them with each other and with the server.
/// </summary>
public partial class LobbyScreen : Control {
  private const int MARGIN = 24, BODY_TOP = 112;
  /// <summary>Tables tell what happens to them, matches have to be asked.</summary>
  private const double GAMES_INTERVAL = 10.0;

  private readonly Session _session = Session.Current;
  private readonly Ears _ears = new(Session.Current.News);
  private readonly MyTable _mine = new();
  private readonly Usher _usher;
  /// <summary>All the tribes of the data files, then the ones that only exist in the code.</summary>
  private readonly TribeType[] _tribes = [.. (EmbeddedResources.LoadTribes()?.Tribes ?? []).Select(tribe => tribe.TribeType).Concat(Enum.GetValues<TribeType>()).Distinct()];

  // What is on the screen: the header, the tabs, and what takes each other's place on the first of them.
  private readonly LobbyHeader _header;
  private readonly Control _play, _lobby;
  private readonly LeaderboardTab _leaderboard = new();
  private readonly TableList _tables = new();
  private readonly PlayerSheet _player = new();
  private readonly GamesPanel _games = new();
  private readonly TableSheet _table;
  private readonly RulesSheet _rules;
  private readonly LobbyChat _chat;

  // What comes up in front of it.
  private readonly ParcelWindow _parcel = new();
  private readonly ParcelOffer _offer;
  private readonly ReplayOverlay _replay = new() { Name = "ReplayOverlay" };
  private readonly TribePicker _picker = new();
  private readonly WorkbenchWindow _workbench = new();
  private readonly PaintWindow _paints = new();
  private readonly HouseWindow _house = new();
  private readonly SettingsWindow _settings;
  private readonly Question _question = new();
  private readonly Gazette _gazette = new();
  private readonly Postcard _postcard = new();

  private LobbyTab _tab = LobbyTab.Play;
  /// <summary>The tribe to play in the next match; the one of an open table is in its seat.</summary>
  private TribeType _tribe = Settings.Instance?.Tribe ?? TribeType.Imperius;
  /// <summary>Bot that the window of the tribes is open for, or 0.</summary>
  private uint _dressing;
  /// <summary>Table to join as soon as a free tribe is chosen.</summary>
  private ulong _joining;
  /// <summary>Matches that the player has asked to see, or to be let out of.</summary>
  private ulong _opening, _resigning;
  private bool _isMatchStarting, _isLeaving;

  /// <summary>What is about the player: their tribe and their matches.</summary>
  internal Control Side { get; }
  internal DailySheet Daily { get; }
  internal ProfileTab Profile { get; } = new();
  internal bool HasNewMedals => _header.HasNews;
  /// <summary>Whether everything that the player has asked for has been answered.</summary>
  internal bool IsSettled => _mine.IsSettled;
  internal OptionButton Clock => _rules.Clock;

  public LobbyScreen() {
    _usher = new Usher(_mine);
    _header = new LobbyHeader(_parcel);
    (_table, _rules, _chat) = (new TableSheet(_mine), new RulesSheet(_mine, _house), new LobbyChat(_mine));
    _settings = new SettingsWindow(_parcel);
    _offer = new ParcelOffer(_parcel, (words, isBad) => Say(words, isBad));
    Daily = new DailySheet(_postcard);
    // The table takes the place of the list, and what is about it the place of what is about the player.
    _lobby = Ui.Column(36, Daily, _tables).Tall();
    Side = Ui.Column(18, _player, _games);
    Side.CustomMinimumSize = new Vector2(LobbyParts.SIDE_WIDTH, 0f);
    _play = Ui.Row(24, Ui.InOnePlace(_lobby, _table).Grow(), Ui.InOnePlace(Side, _rules));
    Connect();
  }

  public override void _Ready() {
    if (Settings.Instance is { } settings) settings.AtHome = _session.AtHome;
    LayOut();
    MusicPlayer.Instance?.Welcome([]);
    MusicPlayer.Instance?.Play(Mood.Menu);
    Listen();
    var clock = new Timer { WaitTime = GAMES_INTERVAL, Autostart = true };
    clock.Timeout += AskAboutGames;
    AddChild(clock);

    ShowTab(LobbyTab.Play);
    _session.RefreshLobbies();
    _session.RequestDaily();
    _session.Chronicle.RequestMedals();
    AskAboutGames();
    RefreshTables();
    _games.RefreshMine();
    _games.ShowOthers([]);
    _gazette.Deliver();
    if (!_session.WantsRematch) return;
    _session.WantsRematch = false;
    if (_session.Authenticated && _session.LastTable is { } last) SetTable(last);
  }

  private void LayOut() {
    var body = this.Cover(Ui.Margin(MARGIN, BODY_TOP, MARGIN, MARGIN, _play));
    foreach (var tab in (Control[])[_leaderboard, Profile]) body.AddChild(tab);
    AddChild(_header);
    _header.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
    (_header.OffsetLeft, _header.OffsetRight, _header.OffsetTop) = (MARGIN - 4f, -MARGIN, 16f);
    AddChild(_chat);
    _chat.SetAnchorsAndOffsetsPreset(LayoutPreset.RightWide);
    (_chat.OffsetLeft, _chat.OffsetRight, _chat.OffsetTop, _chat.OffsetBottom) = (-MARGIN - LobbyParts.SIDE_WIDTH, -MARGIN, BODY_TOP, -MARGIN);
    foreach (var window in (Control[])[_replay, _picker, _workbench, _paints, _house, _settings, _question, _gazette, _parcel, _postcard]) this.Cover(window);
  }

  /// <summary>What happens when somebody presses something.</summary>
  private void Connect() {
    _header.TabPressed += SwitchTab;
    _header.ChatToggled += OpenChat;
    _header.SettingsPressed += _settings.Open;
    // Whoever changes profile is still logged in with this one.
    _header.LeavePressed += () => {
      _session.Leave();
      this.GoTo(Scenes.START);
    };
    _chat.UnreadChanged += unread => _header.Unread = unread;

    _tables.NewPressed += () => SetTable();
    _tables.BackPressed += table => ShowTable(table.Id);
    _tables.JoinPressed += Join;
    Daily.BoardPressed += () => {
      _leaderboard.ChooseToday();
      SwitchTab(LobbyTab.Leaderboard);
    };
    _player.TribePressed += () => ChooseTribe();
    _player.WorkbenchPressed += OpenWorkbench;
    _games.OpenPressed += OpenGame;
    _games.ResignPressed += game => _question.Ask("Resign", $"You will be out of \"{game.Name}\" right away.", "Resign", () => {
      _resigning = game.GameId;
      _session.ResignGame(game.GameId);
    });
    Profile.NewsChanged += hasNews => _header.HasNews = hasNews;
    Profile.LogoutPressed += () => {
      _session.Logout();
      this.GoTo(Scenes.START);
    };

    _table.BackPressed += () => ShowTable(0);
    _table.SeatAdded += () => _rules.Send(seats: 1);
    _table.FriendPressed += AskFriend;
    _table.Seats.SeatRemoved += () => _rules.Send(seats: -1);
    _table.Seats.FriendPressed += AskFriend;
    _table.Seats.FreePressed += FreeUp;
    _table.Seats.WorkbenchPressed += OpenWorkbench;
    _table.Seats.TribePressed += player => ChooseTribe(player);
    _table.Seats.PaintPressed += player => { if (_mine.Now is { Starting: false } table) _paints.Open(table, player, _mine.IsMe(player)); };
    _paints.Taken += (player, paint) => { if (_mine.Now is { } table) _mine.Ask(() => _session.SetPaint(table.Id, player.PlayerId, paint)); };
    _picker.Picked += OnTribePicked;
  }

  /// <summary>What happens when the server says something.</summary>
  private void Listen() {
    _ears.To(() => _session.OnLobbiesChanged += RefreshTables, () => _session.OnLobbiesChanged -= RefreshTables);
    _ears.To(() => _session.OnMyGamesChanged += _games.RefreshMine, () => _session.OnMyGamesChanged -= _games.RefreshMine);
    _ears.To(() => _session.OnAuthenticated += OnAuthenticated, () => _session.OnAuthenticated -= OnAuthenticated);
    _ears.To(() => _session.OnDisconnected += OnDisconnected, () => _session.OnDisconnected -= OnDisconnected);
    _ears.To(() => MySet.Changed += OnPainted, () => MySet.Changed -= OnPainted);
    if (Postman.Instance is { } postman) _ears.To(() => postman.Changed += _offer.Read, () => postman.Changed -= _offer.Read);

    _ears.On<CreateLobbyResponsePacket>(answer => OnSeated(answer.Result, answer.LobbyId));
    _ears.On<JoinLobbyResponsePacket>(answer => OnSeated(answer.Result, answer.LobbyId));
    _ears.On<LeaveLobbyResponsePacket>(answer => { if (IsFine(answer.Result) && _mine.Id == answer.LobbyId) ShowTable(0); });
    _ears.On<SetReadyResponsePacket>(answer => {
      _mine.HeardReady();
      IsFine(answer.Result);
    });
    _ears.On<HostActionResponsePacket>(answer => {
      _mine.Answered();
      IsFine(answer.Result);
    });
    _ears.On<SetTeamResponsePacket>(answer => IsFine(answer.Result));
    _ears.On<SetTribeResponsePacket>(answer => IsFine(answer.Result));
    _ears.On<BotActionResponsePacket>(answer => IsFine(answer.Result));

    _ears.On<DailyPacket>(today => {
      Daily.Show(today);
      _leaderboard.Show(today);
    });
    _ears.On<DailyReadyPacket>(today => {
      if (today.GameId != 0) OpenGame(today.GameId);
      else _session.RequestDaily();
    });
    _ears.On<ActiveGamesPacket>(others => _games.ShowOthers(others.Games));
    _ears.On<LeaderboardPacket>(_leaderboard.Show);
    _ears.On<MatchHistoryPacket>(Profile.Show);
    _ears.On<MedalsPacket>(shelf => {
      _player.Show(shelf);
      Profile.Show(shelf);
    });
    _ears.On<HeadToHeadPacket>(_ => {
      _table.Seats.Forget();
      if (_mine.Now is { } table) _table.Seats.Show(table);
    });
    _ears.On<ChatMessagePacket>(_chat.Hear);
    _ears.On<YourTurnPacket>(OnCalled);
    _ears.On<MatchReplayPacket>(OnReplay);
    _ears.On<GameStartedPacket>(OnGameStarted);
    _ears.On<GameStatePacket>(OnGameState);
    _ears.On<MembershipResultPacket>(answer => {
      if (answer.GameId != _resigning) return;
      _resigning = 0;
      _games.Say(answer.Result == GameActionResult.Ok ? "You are out of that match" : TechCatalog.ActionResultMessage(answer.Result));
    });
  }

  public override void _ExitTree() {
    base._ExitTree();
    _ears.Dispose();
  }

  /// <summary>Goes back one step: closes what was opened last, down to the list of tables.</summary>
  public override void _UnhandledKeyInput(InputEvent @event) {
    if (@event is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } || _replay.Visible) return;
    if (_chat.Visible) _header.IsChatOpen = false;
    else if (_tab != LobbyTab.Play) SwitchTab(LobbyTab.Play);
    else if (_table.Visible) ShowTable(0);
    else return;
    GetViewport().SetInputAsHandled();
  }

  // Tabs ---------------------------------------------------------------------------------------------------------------------------

  private void SwitchTab(LobbyTab tab) {
    ShowTab(tab);
    if (tab == LobbyTab.Leaderboard) _leaderboard.Refresh();
    else if (tab == LobbyTab.Profile) Profile.Refresh();
    else {
      _session.RefreshLobbies();
      AskAboutGames();
    }
  }

  private void ShowTab(LobbyTab tab) {
    _tab = tab;
    _header.Mark(tab);
    (_play.Visible, _leaderboard.Visible, Profile.Visible) = (tab == LobbyTab.Play, tab == LobbyTab.Leaderboard, tab == LobbyTab.Profile);
  }

  private void OpenChat(bool isOpen) {
    // The chat takes the place of what is on the right, and nothing of it has to stick out.
    Side.Modulate = _rules.Modulate = isOpen ? Colors.Transparent : Colors.White;
    _chat.Open(isOpen);
  }

  private void AskAboutGames() {
    if (_tab != LobbyTab.Play) return;
    _session.RefreshMyGames();
    _session.RequestActiveGames();
  }

  /// <summary>Says something about the table on screen, or above the list of all of them.</summary>
  private void Say(string text, bool isError = false) {
    _tables.Say(text, isError);
    _table.Complain(isError ? text : "");
  }

  // Tables -------------------------------------------------------------------------------------------------------------------------

  private void RefreshTables() {
    _tables.Refresh();
    ShowTable(_mine.Id);
  }

  /// <summary>
  /// Shows a table where the player has a seat, or the list of all of them. A table just set or joined is not in the list
  /// yet: it opens as soon as it gets there.
  /// </summary>
  private void ShowTable(ulong id) {
    if (_mine.GoTo(id)) {
      _table.Seats.Forget();
      _table.Complain("");
      _chat.LeaveTable();
      _header.IsChatOpen = false;
    }
    var table = _mine.Now;
    if (table == null && _mine.Before is { } before && !_isMatchStarting) {
      // It was not the player who left.
      Say(_session.Lobbies.Any(other => other.Id == id) ? $"{TableWords.HostOf(before)} has freed your seat" : "That table is not there any more", isError: true);
      _mine.GoTo(0);
    }
    (_lobby.Visible, Side.Visible, _table.Visible, _rules.Visible) = (table == null, table == null, table != null, table != null);
    _chat.Refresh();
    // Nobody can change anything any more where there is no table, or where the match is about to begin.
    if (table is not { Starting: false }) {
      _house.Close();
      _paints.Close();
    }
    if (table == null) {
      _mine.Forget();
      _player.Show(_tribe);
      return;
    }
    if (_mine.Before is { } was && !ReferenceEquals(was, table)) Tell(TableNews.Between(was, table, _mine.Me));
    _session.Chronicle.MeetPeople(table.Players.Where(player => !player.IsBot).Select(player => player.PlayerId));
    _table.Show(table);
    _rules.Show(table);
    _mine.Before = table;
  }

  private void Tell(TableNews news) {
    _table.Complain("");
    foreach (var (topic, words) in news.Lines) _chat.Tell(words, topic);
    if (news.IsNoticed) SoundManager.Instance?.PlaySelect();
    if (news.EverybodyIsReady) SoundManager.Instance?.PlayYourTurn();
    if (news.CallsBack) CallBack();
  }

  /// <summary>For those who are doing something else while they wait.</summary>
  private static void CallBack() {
    if (!DisplayServer.WindowIsFocused()) DisplayServer.WindowRequestAttention();
  }

  /// <summary>Sets a table: like another one, or like the last time.</summary>
  internal void SetTable(LobbyData? like = null) => _usher.SetTable(_tribe, like);

  /// <summary>Sits down at a table, after choosing another tribe if somebody there already has this one.</summary>
  private void Join(LobbyData table) {
    if (table.TribeDraftMode == TableWords.DRAFT_UNIQUE && table.Players.Any(player => player.Tribe == (uint)_tribe)) ChooseTribe(joining: table);
    else _usher.Join(table.Id, _tribe);
  }

  private void OnSeated(LobbyActionResult result, ulong id) {
    _usher.Arrive();
    if (!IsFine(result)) return;
    ShowTable(id);
    _usher.SeatTheOthers(id);
  }

  /// <summary>Tells the player if something could not be done, and puts everything back as it is on the server.</summary>
  private bool IsFine(LobbyActionResult result) {
    if (result == LobbyActionResult.Ok) {
      Say("");
      return true;
    }
    Say(TableWords.Refusal(result), isError: true);
    SoundManager.Instance?.PlayError();
    // Whatever has been pressed can be pressed again.
    _table.Seats.Forget();
    RefreshTables();
    return false;
  }

  private void FreeUp(LobbyPlayerData player) {
    if (_mine.Now is not { } table) return;
    void Free() => _mine.Ask(() => _session.EmptySeat(table.Id, player.PlayerId));
    if (player.IsBot || !player.Online || _session.AtHome) Free();
    else _question.Ask("Free the seat", $"{player.Name} has to leave this table.", "Free the seat", Free);
  }

  /// <summary>Whoever is in the room can have a seat: at the end of every turn the computer goes to the next one.</summary>
  private void AskFriend() {
    if (_mine.Now is not { } table) return;
    bool IsSitting(string name) => table.Players.Any(player => !player.IsBot && player.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    var known = (Settings.Instance?.Friends ?? []).Concat(Profiles.All.Where(profile => profile.Server.IsHere).Select(profile => profile.Name))
      .Distinct(StringComparer.OrdinalIgnoreCase).Where(name => name.Length > 0 && !IsSitting(name)).Take(4).ToList();
    _question.AskName("Who is it?", "Everybody plays at this computer, and passes it on at the end of the turn.", known, "Sit down",
      name => !AccountRules.IsUsername(name) ? $"{AccountRules.MIN_USERNAME_LENGTH} to {AccountRules.MAX_USERNAME_LENGTH} letters, digits and underscores"
        : IsSitting(name) ? $"{name} is already sitting here" : null,
      name => {
        Settings.Instance?.Meet(name);
        _mine.Ask(() => _session.SeatFriend(table.Id, name));
      });
  }

  // The pieces of the player --------------------------------------------------------------------------------------------------------

  /// <summary>What the player has at the table on screen, or will have at the next one.</summary>
  private TribeType MyTribe => _mine.Now?[_mine.Me] is { } seat ? (TribeType)seat.Tribe : _tribe;

  private void OpenWorkbench() => _workbench.Open(MyTribe);

  private void OnPainted() {
    _player.Show(MyTribe);
    RefreshTables();
  }

  /// <summary>
  /// Opens the window of the tribes. At a table the choice counts right away, and the tribes that nobody else can have
  /// there are marked.
  /// </summary>
  /// <param name="player">Who is changing: the player, or a bot.</param>
  /// <param name="joining">Table that is waiting for the choice to let the player in.</param>
  private void ChooseTribe(LobbyPlayerData? player = null, LobbyData? joining = null) {
    var table = joining ?? _mine.Now;
    if (table is { Starting: true }) return;
    var other = player != null && !_mine.IsMe(player) ? player : null;
    (_joining, _dressing) = (joining?.Id ?? 0, other?.PlayerId ?? 0);
    var color = table != null && player != null ? TableWords.ColorOf(table, player) : MySet.Color;
    string? TakenBy(TribeType tribe) => table is { TribeDraftMode: TableWords.DRAFT_UNIQUE }
      && table.Players.FirstOrDefault(one => one.Tribe == (uint)tribe && one.PlayerId != (player?.PlayerId ?? _mine.Me)) is { } owner ? TableWords.NameOf(owner) : null;
    // When somebody else is choosing, it's nobody's business how often the player has won.
    uint WinsWith(TribeType tribe) => other != null ? 0 : _session.Chronicle.Medals?.Tribes.Find(won => won.Tribe == (uint)tribe)?.Wins ?? 0;
    _picker.Open(_tribes, player != null ? (TribeType)player.Tribe : MyTribe, color, TakenBy, other?.Name, WinsWith, other?.Kit);
  }

  private void OnTribePicked(TribeType tribe) {
    if (_dressing != 0) {
      if (_mine.Now?[_dressing] is { } bot) _mine.ChangeSeat(bot, seat => seat.Tribe = (uint)tribe);
      _dressing = 0;
      return;
    }
    _tribe = tribe;
    if (Settings.Instance is { } settings) settings.Tribe = tribe;
    if (_joining != 0) _usher.Join(_joining, tribe);
    else if (_mine.Now is { } table) _session.SetTribe(table.Id, tribe);
    _joining = 0;
    _player.Show(MyTribe);
  }

  // The line -----------------------------------------------------------------------------------------------------------------------

  private void OnAuthenticated(bool isIn) {
    if (isIn) {
      Say("");
      _session.RefreshLobbies();
      _session.RequestDaily();
      _session.Chronicle.RequestMedals();
      AskAboutGames();
    }
    else if (!_session.AuthenticationRetryable) this.GoTo(Scenes.START);
  }

  private void OnDisconnected() {
    if (_session.IsElsewhere) {
      this.GoTo(Scenes.START);
      return;
    }
    (_opening, _isMatchStarting, _mine.Before) = (0, false, null);
    _usher.Arrive();
    _mine.Forget();
    _table.Seats.Forget();
    RefreshTables();
    _games.RefreshMine();
    _games.ShowOthers([]);
    Say(_session.Incompatible ? StartScreen.IncompatibleMessage : _session.AtHome ? "The table is changing hands. One moment..." : "The connection is gone. Trying again...", isError: !_session.AtHome);
    if (_session.Incompatible) _offer.TurnedAway(_session.Server);
  }

  // Matches ------------------------------------------------------------------------------------------------------------------------

  private void OpenGame(ulong id, bool isWatching = false) {
    if (_opening == id) return;
    _opening = id;
    _games.Say("Opening the match...");
    if (isWatching) _session.SpectateGame(id);
    // At this computer a match opens for whoever has to play.
    else if (_session.AtHome && _session.MyGames.FirstOrDefault(game => game.GameId == id) is { } match &&
             match.Players.FirstOrDefault(player => player.PlayerId == match.CurrentPlayer) is { IsBot: false, Alive: true } next && next.AccountId != _mine.Me)
      _session.SitDown(id, next.PlayerId);
    else _session.OpenGame(id);
  }

  /// <summary>The bell rings, and the row of that match knocks as soon as it's up to date.</summary>
  private void OnCalled(YourTurnPacket call) {
    _games.Call(call.GameId);
    SoundManager.Instance?.PlayYourTurn();
    CallBack();
    var words = Calls.Of(call, _session.AccountName);
    Rulebook.Tell(words);
    if (_table.Visible) _chat.Tell(words);
  }

  private void OnReplay(MatchReplayPacket replay) {
    if (replay.Result == GameActionResult.Ok) _replay.Open(replay);
    Profile.Say(replay.Result == GameActionResult.Ok ? "" : $"Replay unavailable: {TechCatalog.ActionResultMessage(replay.Result)}");
  }

  private void OnGameStarted(GameStartedPacket match) {
    if (!match.Players.Any(player => player.PlayerId == _mine.Me)) return;
    _isMatchStarting = true;
    CallBack();
  }

  private void OnGameState(GameStatePacket match) {
    if (match.GameId != _opening && !_isMatchStarting) return;
    _opening = 0;
    if (match.Result != GameActionResult.Ok) {
      _games.Say($"The match can't be opened: {TechCatalog.ActionResultMessage(match.Result)}");
      return;
    }
    if (_isLeaving) return;
    _isLeaving = true;
    this.GoTo(Scenes.MATCH);
  }
}
