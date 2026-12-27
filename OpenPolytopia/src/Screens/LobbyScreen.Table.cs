// cspell:ignore Ffa
namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;

/// <summary>
/// A table where a match is being prepared: the seats on the left, its rules on the right. Whoever decides changes
/// everything where it is, while the others are already sitting down.
/// </summary>
public partial class LobbyScreen {
  private const float FIELD_LABEL = 62f;
  private const float SIGN_RISE = 38f;
  private const float MAP_WIDTH = 250f;
  /// <summary>Whether a bot can be changed there or not, the third line of all the cards is as high.</summary>
  private const float LEVELS_HEIGHT = 32f;

  /// <summary>
  /// How large a seat is, so that all of them can be seen: up to how many there are, the card, the head, the piece where
  /// nobody is, the crown, the pencil and the levels of a bot.
  /// </summary>
  private readonly record struct SeatSize(int Most, float Width, float Head, float Piece, float Crown, float Pencil, float Levels, float Crest);
  private static readonly SeatSize[] SEAT_SIZES = [new(4, 186f, 112f, 100f, 34f, 32f, 108f, 27f), new(8, 186f, 92f, 78f, 30f, 32f, 108f, 24f), new(int.MaxValue, 118f, 58f, 46f, 22f, 25f, 84f, 18f)];

  private static readonly (string Label, uint Size)[] WORLD_SIZES = [
    ("Tiny (11×11)", 11), ("Small (14×14)", 14), ("Normal (16×16)", 16), ("Large (18×18)", 18), ("Huge (20×20)", 20), ("Giant (24×24)", 24), ("Massive (30×30)", 30),
  ];
  private static readonly (string Label, MapType Type)[] MAP_TYPES = [
    ("Dryland", MapType.Dryland), ("Lakes", MapType.Lakes), ("Continents", MapType.Continents), ("Pangea", MapType.Pangea), ("Archipelago", MapType.Archipelago), ("Water World", MapType.WaterWorld),
  ];
  private static readonly (string Label, GameMode Mode, string Aim)[] GAME_MODES = [
    ("Might", GameMode.Might, "The last one standing wins"),
    ("Perfection", GameMode.Perfection, "The best score after 30 turns wins"),
    ("Glory", GameMode.Glory, "The first to 10,000 points wins"),
  ];
  private static readonly (string Label, int Id)[] TIMERS = [("Live", TIMER_LIVE), ("24 hours each", TIMER_DAILY), ("No clock", TIMER_NONE)];
  private static readonly (string Label, byte Count)[] TEAMS = [("None", 0), ("Two", 2), ("Three", 3), ("Four", 4)];
  private static readonly (string Label, byte Mode)[] DRAFTS = [("Any", DRAFT_FREE), ("All different", DRAFT_UNIQUE), ("Like the host", DRAFT_MIRROR)];
  private static readonly (string Label, byte Difficulty)[] BOTS = [("Easy", 1), ("Normal", 2), ("Hard", 3), ("Crazy", 4)];

  private Control _tableView = null!, _tableSide = null!;
  private Label _tableTitle = null!, _tableStatus = null!;
  private HFlowContainer _seats = null!;
  private RollingDie _die = null!;
  private Control _sign = null!;
  private Tween? _jolt;
  private Button _addSeatButton = null!, _addFriendButton = null!, _startButton = null!, _readyButton = null!;
  private CheckBox _aloneCheck = null!;

  private Control _choices = null!, _moreOptions = null!;
  private VBoxContainer _facts = null!;
  private MapPreview _mapPreview = null!;
  private OptionButton _mapTypeButton = null!, _worldSizeButton = null!, _gameModeButton = null!, _timerButton = null!, _teamsButton = null!, _draftModeButton = null!;
  private Label _aim = null!;
  private LineEdit _seedInput = null!;
  private CheckBox _fogCheck = null!, _spectatorsCheck = null!;

  /// <summary>Table on show; 0 while the list of tables is.</summary>
  private ulong _tableId;
  /// <summary>The table as it was the last time, to tell what has changed.</summary>
  private LobbyData? _seen;
  private string _seatsOnShow = "";
  /// <summary>The last news about the rules and about the name: whoever tries them all doesn't fill the chat.</summary>
  private Label? _lastChange, _lastName;
  private (MapType, uint, int, int) _mapOnShow;
  /// <summary>What the server has just refused to do. It goes away as soon as something else happens.</summary>
  private string _complaint = "";
  private bool _reading;
  /// <summary>Bot that the window of the tribes is open for, or 0.</summary>
  private uint _dressing;

  private LobbyData? Table() => _tableId == 0 ? null : _session.Lobbies.FirstOrDefault(l => l.Id == _tableId && l[_session.PlayerId] != null);
  private bool Decides(LobbyData table) => table.Host?.PlayerId == _session.PlayerId;

  // The seats ---------------------------------------------------------------------------------------------------------------

  private Control BuildTable() {
    _tableTitle = Ui.Text("");
    _die = new RollingDie(() => { if (Table() is { } table) AsHost(() => _session.RollName(table.Id)); }, "Roll another name");
    _die.Landed += KnockTheSign;
    _sign = Ui.NamePlate(_tableTitle, SIGN_RISE, room: 2f, before: _die);
    _tableStatus = Ui.Text("", "Strong").Sized(19).Grow();
    _tableStatus.ClipText = true;
    _addSeatButton = Ui.Button("+ Add Seat", "SmallButton", () => SendRules(seats: 1));
    _addFriendButton = Ui.Button("+ Add Friend", "SmallButton", () => { if (Table() is { } table) AskFriend(table); });
    _seats = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
    _seats.AddThemeConstantOverride("h_separation", 8);
    _seats.AddThemeConstantOverride("v_separation", 10);

    var back = Ui.Button("Back to the lobby", "QuietButton", () => ShowTable(0), "back", "Your seat stays yours");
    var leave = Ui.Button("Leave the table", "QuietButton", () => { if (Table() is { } table) _session.LeaveLobby(table.Id); }, "close");
    _aloneCheck = new CheckBox { Text = "Start without me", TooltipText = "Once everybody is ready", FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
    _aloneCheck.Toggled += on => { if (!_reading) SetReady(on); };
    _readyButton = Ui.Toggle("I'm ready", "PrimaryButton", SetReady, "check");
    _startButton = Ui.TokenButton("Start match", "PrimaryButton", "map", 30, () => {
      if (Table() is not { } table) return;
      _startButton.Disabled = _isStarting = true;
      AsHost(() => _session.StartLobby(table.Id));
    });
    foreach (var button in (Button[])[_readyButton, _startButton]) button.CustomMinimumSize = new Vector2(196f, 52f);

    _tableView = Ui.Panel("", Ui.Column(12,
      _sign,
      Ui.Row(8, _tableStatus, _addFriendButton, _addSeatButton),
      Ui.Scroll(_seats).Tall(),
      Ui.Row(10, back, leave, new Control().Grow(), _aloneCheck, _readyButton, _startButton))).Tall();
    _tableView.Visible = false;
    return _tableView;
  }

  /// <summary>The die knocks the new name out of the sign.</summary>
  private void KnockTheSign() {
    ShowName();
    var plate = _sign.GetChild<Control>(0);
    _jolt?.Kill();
    _jolt = plate.CreateTween();
    _jolt.TweenProperty(plate, "position:y", -SIGN_RISE, 0.28).From(-SIGN_RISE + 4f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
  }

  /// <summary>A name that comes while the die is in the air waits for it.</summary>
  private void ShowName() {
    if (!_die.IsInTheAir && Table() is { } table) _tableTitle.Text = table.Name;
  }

  /// <summary>
  /// Shows a table where the player has a seat, or the list of all of them. A table just set or joined is not in the list
  /// yet: it opens as soon as it gets there.
  /// </summary>
  private void ShowTable(ulong lobbyId) {
    if (lobbyId != _tableId) {
      (_seen, _seatsOnShow, _complaint, _unreadTalk) = (null, "", "", 0);
      Ui.Clear(_talkList);
      _chatToggle.ButtonPressed = false;
    }
    if (lobbyId != _tableId) (_unanswered, _readyUnheard, _isStarting) = (0, 0, false);
    _tableId = lobbyId;
    var table = Table();
    if (table == null && _seen != null && !_awaitingStartedGame) {
      // It was not the player who left.
      Say(_session.Lobbies.Any(l => l.Id == _tableId) ? $"{NameOf(_seen)} has freed your seat" : "That table is not there any more", error: true);
      (_tableId, _seen) = (0, null);
    }
    (_lobbiesView.Visible, _tableView.Visible) = (table == null, table != null);
    (_side.Visible, _tableSide.Visible) = (table == null, table != null);
    ShowUnread();
    // Nobody can change anything any more where there is no table, or where the match is about to begin.
    if (table is not { Starting: false }) (_house.Visible, _pots.Visible) = (false, false);
    if (table == null) {
      (_unanswered, _readyUnheard, _isStarting) = (0, 0, false);
      ShowMyTribe();
      return;
    }

    var decides = Decides(table);
    if (_seen != null && !ReferenceEquals(_seen, table)) TellNews(_seen, table);
    ShowName();
    _die.Visible = decides && !table.Starting;
    _session.Chronicle.MeetPeople(table.Players.Where(p => !p.IsBot).Select(p => p.PlayerId));
    ShowSeats(table, decides);
    ShowRules(table, decides);
    ShowWaiting(table, decides);
    _seen = table;
  }

  private static string TimerName(LobbyData table) => TIMERS.FirstOrDefault(timer => timer.Id == table.TimerMode).Label ?? "";
  private static string NameOf(LobbyData table) => table.Host is { } host ? host.Name : "Nobody";
  /// <summary>What everybody at the table knows about a bot.</summary>
  private static string Temperament(string bot) => BotCast.TemperOf(bot) switch {
    Temper.Brawler => "Hits first, and asks later",
    Temper.Builder => "Would rather build than fight",
    Temper.Explorer => "Wants to see what is under every tile",
    Temper.Diplomat => "Always has a treaty at hand",
    Temper.Schemer => "Smiles until you turn around",
    Temper.Grump => "Wants to be left alone, and makes sure of it",
    _ => "Nobody knows much about this one",
  };
  private static string NameOf(LobbyPlayerData player) => player.IsBot ? $"{BOTS.FirstOrDefault(bot => bot.Difficulty == player.BotDifficulty).Label ?? ""} bot".TrimStart() : player.Name;

  /// <summary>Says what the table is waiting for, and gives everybody the button that they need.</summary>
  private void ShowWaiting(LobbyData table, bool decides) {
    var me = table[_session.PlayerId]!;
    var (words, ready) = Waiting(table, me, decides);
    _tableStatus.Text = _complaint.Length > 0 ? _complaint : words;
    _tableStatus.Paint(_complaint.Length > 0 ? UiTheme.Danger : ready ? UiTheme.Success : UiTheme.Ink);
    (_startButton.Visible, _readyButton.Visible) = (decides, !decides);
    _startButton.Disabled = !decides || !ready || _isStarting;
    _readyButton.Disabled = table.Starting;
    // Whoever changes their mind is faster than the server, and what it says then is about a moment ago.
    if (_readyUnheard == 0) ShowReady(me.Ready);
    // Only who plays a turn a day has a reason to go away before the match starts.
    _aloneCheck.Visible = decides && table.TimerMode != TIMER_LIVE && !table.Starting && !_session.AtHome;
    _addSeatButton.Visible = decides && !table.Starting && table.MaxPlayers < LobbyRules.MaxPlayersFor(table.WorldSize);
    // A free chair asks for itself who wants it.
    _addFriendButton.Visible = decides && !table.Starting && _session.AtHome && table.PlayersCount >= table.MaxPlayers && table.Players.Any(p => p.IsBot);
  }

  private void ShowReady(bool ready) {
    _readyButton.SetPressedNoSignal(ready);
    _aloneCheck.SetPressedNoSignal(ready);
    (_readyButton.Text, _readyButton.ThemeTypeVariation) = ready ? ("Ready!", "SuccessButton") : ("I'm ready", "PrimaryButton");
  }

  private void SetReady(bool ready) {
    if (Table() is not { } table) return;
    _readyUnheard++;
    ShowReady(ready);
    _session.SetReady(table.Id, ready);
  }

  /// <summary>In one sentence, and whether the host can start.</summary>
  private static (string Words, bool Ready) Waiting(LobbyData table, LobbyPlayerData me, bool decides) {
    if (table.Starting) return ("The match is about to start", true);
    if (table.PlayersCount < LobbyRules.MIN_PLAYERS) return ("Add a bot, or wait for somebody to sit down", false);
    if (table.IsOneTeam) return ("Everybody is in the same team: somebody has to change", false);
    var missing = table.Players.Where(p => !p.Ready && p != table.Host).ToList();
    if (missing.Contains(me)) return ("Press the button when you are ready", false);
    if (missing.Count > 0) {
      var away = missing.FirstOrDefault(p => !p.Online);
      return decides && away != null ? ($"{away.Name} is away: wait, or free the seat", false) : ($"Waiting for {List([.. missing.Select(p => p.Name)])}", false);
    }
    if (!decides) return ($"Waiting for {NameOf(table)} to start", false);
    return (table.PlayersCount < table.MaxPlayers ? "Everybody is ready. The free seats stay empty" : "Everybody is ready", true);
  }

  /// <summary>Clara, Dario and Bea.</summary>
  internal static string List(IReadOnlyList<string> names) => names.Count switch {
    0 => "",
    1 => names[0],
    _ => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}",
  };

  private void ShowSeats(LobbyData table, bool decides) {
    // Whoever is choosing something on a card would lose it if the cards were made again for no reason.
    var state = string.Join("|", table.Players.Select(p => $"{p.PlayerId} {p.Name} {p.Tribe} {p.Ready} {p.TeamId} {p.BotDifficulty} {p.Online} {p.Paint} {p.Kit.GetHashCode()}")) + $"|{table.MaxPlayers} {decides} {table.Host?.PlayerId} {table.Starting} {table.Teams} {table.TribeDraftMode}";
    if (state == _seatsOnShow) return;
    _seatsOnShow = state;
    Ui.Clear(_seats);
    var size = SEAT_SIZES.First(seat => table.MaxPlayers <= seat.Most);
    // People of the same team sit next to each other.
    foreach (var player in table.Players.OrderBy(p => table.Teams > 0 && p.TeamId == 0 ? LobbyRules.MAX_TEAMS + 1 : p.TeamId)) _seats.AddChild(Seat(table, player, decides && !table.Starting, size));
    for (var i = table.PlayersCount; i < table.MaxPlayers; i++) _seats.AddChild(FreeSeat(table, decides && !table.Starting, size));
  }

  private Control Seat(LobbyData table, LobbyPlayerData player, bool decides, SeatSize size) {
    var color = SeatColor(table, player);
    var mine = player.PlayerId == _session.PlayerId;
    var portrait = new Medallion(size.Head, color, PortraitStudio.Head(Edition.Of(player), color));
    if (!player.Online) portrait.Modulate = new Color(1f, 1f, 1f, 0.45f);
    var head = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
    head.AddChild(portrait);
    // In a mirror match only the host chooses, and does it for everybody.
    if (!table.Starting && (table.TribeDraftMode == DRAFT_MIRROR ? mine && Decides(table) : mine || (decides && (player.IsBot || _session.AtHome)))) {
      var change = Corner(Ui.Button("", "SmallButton", () => ChooseTribe(player), "pencil", "Change tribe"), SizeFlags.ShrinkEnd, SizeFlags.ShrinkEnd);
      change.CustomMinimumSize = new Vector2(size.Pencil, size.Pencil - 2f);
      if (size.Pencil < 30f) change.AddThemeConstantOverride("icon_max_width", 13);
      head.AddChild(change);
    }
    head.AddChild(SeatPaint(table, player, !table.Starting && (mine || (decides && (player.IsBot || _session.AtHome))), size.Pencil - 2f));

    var name = Ui.Text(player.Name, "Strong", align: HorizontalAlignment.Center);
    name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
    Control state = mine && !table.Starting ? WayToTheWorkbench(size) : decides && player.IsBot ? BotLevels(table, player, size.Levels) : Ui.Text(StateOf(table, player), "Pill", player.Ready ? UiTheme.Success : UiTheme.InkSoft, HorizontalAlignment.Center);
    if (decides) state.CustomMinimumSize = state.CustomMinimumSize with { Y = LEVELS_HEIGHT };
    // Next to their coat of arms.
    var crest = Ui.Picture(Crests.Picture(player.Kit, color), size.Crest, size.Crest);
    name.ClipText = true;
    var sign = Ui.Row(4, crest, name);
    name.CustomMinimumSize = new Vector2(Mathf.Min(name.GetThemeFont("font").GetStringSize(player.Name, fontSize: name.GetThemeFontSize("font_size")).X + 2f, size.Width - size.Crest - 26f), 0f);
    var words = Ui.Column(2, Spacer(0f), head, sign.Centered(), state);
    if (table.Teams > 0) words.AddChild(TeamSign(table, player, !table.Starting && (mine || decides)));
    var seat = Ui.Panel(mine ? "InsetMine" : "Inset", words);
    seat.CustomMinimumSize = new Vector2(size.Width, 0f);
    seat.TooltipText = $"{player.Name}, {TribeName(player.Tribe)}" + (player.IsBot ? $"\n{Temperament(player.Name)}" : Past(player));
    if (player == table.Host) {
      var crown = Ui.Token("crown", size.Crown);
      (crown.MouseFilter, crown.TooltipText) = (MouseFilterEnum.Pass, "The host");
      seat.AddChild(Corner(crown, SizeFlags.ShrinkBegin, SizeFlags.ShrinkBegin));
    }
    if (decides && !mine) seat.AddChild(Corner(Ui.IconButton("close", () => FreeUp(table, player), player.IsBot ? "Take the bot away" : "Give this seat to somebody else"), SizeFlags.ShrinkEnd, SizeFlags.ShrinkBegin));
    return seat;
  }

  private string StateOf(LobbyData table, LobbyPlayerData player) =>
    player.IsBot ? NameOf(player) : _session.AtHome ? player == table.Host ? "Host" : "At this computer" : !player.Online ? "Away" : player == table.Host ? "Host" : player.Ready ? "Ready" : "Not ready";

  private OptionButton BotLevels(LobbyData table, LobbyPlayerData bot, float width) {
    var levels = Options(BOTS, o => (o.Label, o.Difficulty));
    (levels.FitToLongestItem, levels.CustomMinimumSize, levels.SizeFlagsHorizontal) = (false, new Vector2(width, LEVELS_HEIGHT), SizeFlags.ShrinkCenter);
    var narrow = width < 100f;
    levels.AddThemeFontSizeOverride("font_size", narrow ? 12 : 15);
    if (narrow) levels.AddThemeConstantOverride("arrow_margin", 5);
    SelectById(levels, bot.BotDifficulty);
    levels.ItemSelected += _ => {
      if (Settings.Instance is { } settings) settings.BotDifficulty = (byte)levels.GetSelectedId();
      ChangeSeat(table, bot, seat => seat.BotDifficulty = (byte)levels.GetSelectedId());
    };
    return levels;
  }

  /// <summary>The team is written on a sign: a click moves on to the next one.</summary>
  private Button TeamSign(LobbyData table, LobbyPlayerData player, bool canChange) {
    var sign = Ui.Button(player.TeamId == 0 ? "Alone" : $"Team {player.TeamId}", "SmallButton", () => {
      var next = (byte)((player.TeamId % table.Teams) + 1);
      if (player.PlayerId == _session.PlayerId) _session.SetTeam(table.Id, next);
      else ChangeSeat(table, player, seat => seat.TeamId = next);
    });
    var color = player.TeamId == 0 ? UiTheme.PaperEdge : BoardRenderer.TeamColor(player.TeamId).Darkened(0.12f);
    foreach (var state in (string[])["normal", "hover", "pressed", "disabled"]) sign.AddThemeStyleboxOverride(state, UiTheme.Sign(state == "hover" ? color.Lightened(0.12f) : color));
    foreach (var state in (string[])["font_color", "font_hover_color", "font_pressed_color", "font_disabled_color"]) sign.AddThemeColorOverride(state, Colors.White);
    (sign.Disabled, sign.CustomMinimumSize) = (!canChange, new Vector2(86f, 28f));
    return sign.Centered();
  }

  private Control FreeSeat(LobbyData table, bool decides, SeatSize size) {
    var meeple = Ui.Token("meeple", size.Piece, UiTheme.PaperEdge);
    meeple.Modulate = new Color(1f, 1f, 1f, 0.55f);
    Control words = decides
      ? Ui.Button("+ Add Bot", "SmallPrimaryButton", () => _session.AddBot(table.Id, Settings.Instance?.BotDifficulty ?? 2)).OnlyOnce().Centered()
      : Ui.Text("Free seat", "Caption", UiTheme.InkFaint, HorizontalAlignment.Center);
    if (decides && _session.AtHome) words = Ui.Column(6, words, Ui.Button("+ Add Friend", "SmallButton", () => AskFriend(table)).Centered());
    var seat = Ui.Panel("Inset", Ui.Column(8, Spacer(0f), meeple.Centered(), words));
    seat.CustomMinimumSize = new Vector2(size.Width, size.Head + 72f);
    seat.SelfModulate = new Color(1f, 1f, 1f, 0.5f);
    if (decides && table.MaxPlayers > LobbyRules.MIN_PLAYERS) seat.AddChild(Corner(Ui.IconButton("close", () => SendRules(seats: -1), "Take this seat away"), SizeFlags.ShrinkEnd, SizeFlags.ShrinkBegin));
    return seat;
  }

  /// <summary>Whoever is in the room can have a seat: at the end of every turn the computer goes to the next one.</summary>
  private void AskFriend(LobbyData table) {
    bool IsSitting(string name) => table.Players.Any(p => !p.IsBot && p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    var known = (Settings.Instance?.Friends ?? []).Concat(Profiles.All.Where(profile => profile.Server.IsHere).Select(profile => profile.Name))
      .Distinct(StringComparer.OrdinalIgnoreCase).Where(name => name.Length > 0 && !IsSitting(name)).Take(4).ToList();
    _question.AskName("Who is it?", "Everybody plays at this computer, and passes it on at the end of the turn.", known, "Sit down",
      name => !AccountRules.IsUsername(name) ? $"{AccountRules.MIN_USERNAME_LENGTH} to {AccountRules.MAX_USERNAME_LENGTH} letters, digits and underscores"
        : IsSitting(name) ? $"{name} is already sitting here" : null,
      name => {
        Settings.Instance?.Meet(name);
        AsHost(() => _session.SeatFriend(table.Id, name));
      });
  }

  private static Control Corner(Control control, SizeFlags across, SizeFlags down) {
    (control.SizeFlagsHorizontal, control.SizeFlagsVertical) = (across, down);
    return control;
  }

  private void FreeUp(LobbyData table, LobbyPlayerData player) {
    void Free() => AsHost(() => _session.EmptySeat(table.Id, player.PlayerId));
    if (player.IsBot || !player.Online || _session.AtHome) Free();
    else _question.Ask("Free the seat", $"{player.Name} has to leave this table.", "Free the seat", Free);
  }

  private void ChangeSeat(LobbyData table, LobbyPlayerData player, Action<LobbyPlayerData> change) {
    var seat = new LobbyPlayerData { PlayerId = player.PlayerId, TeamId = player.TeamId, Tribe = player.Tribe, BotDifficulty = player.BotDifficulty };
    change(seat);
    AsHost(() => _session.ChangeSeat(table.Id, seat));
  }

  // The match -----------------------------------------------------------------------------------------------------------------

  private Control BuildTableSide() {
    _mapPreview = new MapPreview(MAP_WIDTH).Centered();
    _mapTypeButton = Options(MAP_TYPES, o => (o.Label, (int)o.Type));
    _worldSizeButton = Options(WORLD_SIZES, o => (o.Label, (int)o.Size));
    _gameModeButton = Options(GAME_MODES, o => (o.Label, (int)o.Mode));
    _timerButton = Options(TIMERS, o => o);
    _teamsButton = Options(TEAMS, o => (o.Label, o.Count));
    _draftModeButton = Options(DRAFTS, o => (o.Label, o.Mode));
    foreach (var choice in (OptionButton[])[_mapTypeButton, _worldSizeButton, _gameModeButton, _timerButton, _teamsButton, _draftModeButton]) {
      choice.FitToLongestItem = false;
      choice.ItemSelected += _ => {
        SoundManager.Instance?.PlayClick();
        SendRules();
      };
    }
    _aim = Ui.Text("", "Caption");
    _seedInput = new LineEdit { PlaceholderText = "Random", MaxLength = 11, TooltipText = "Same number, same map" };
    _seedInput.TextSubmitted += _ => _seedInput.ReleaseFocus();
    _seedInput.FocusExited += () => SendRules();
    _fogCheck = Check("Fog", "The map is hidden until somebody explores it");
    _spectatorsCheck = Check("Spectators", "Other players can watch the match");
    foreach (var check in (CheckBox[])[_fogCheck, _spectatorsCheck]) check.Toggled += _ => SendRules();

    _houseButton = Ui.Button("", "SmallButton", () => _house.Visible = true);
    _moreOptions = Ui.Column(8, Field("Tribes", _draftModeButton), Field("Seed", _seedInput), Ui.Row(18, Spacer(FIELD_LABEL - 6f), _fogCheck, _spectatorsCheck));
    _moreOptions.Visible = false;
    var more = Ui.Toggle("More options", "QuietButton", open => _moreOptions.Visible = open, "chevron");
    more.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
    _choices = Ui.Column(8, Field("Map", _mapTypeButton), Field("Size", _worldSizeButton), Field("Mode", _gameModeButton), Ui.Row(12, Spacer(FIELD_LABEL), _aim), Field("Turns", _timerButton), Field("Teams", _teamsButton), Field("Rules", _houseButton), more, _moreOptions);
    _facts = Ui.Column(9);
    _tableSide = Ui.Sheet("The match", Ui.Scroll(Ui.Column(10, _mapPreview, _choices, _facts)).Tall()).Tall();
    (_tableSide.Visible, _tableSide.CustomMinimumSize) = (false, new Vector2(SIDE_WIDTH, 0f));
    return _tableSide;
  }

  private void ShowRules(LobbyData table, bool decides) {
    var map = ((MapType)table.MapType, table.WorldSize, (int)table.MaxPlayers, table.MapSeed);
    if (map != _mapOnShow) {
      _mapOnShow = map;
      _mapPreview.Draw(map.Item1, map.WorldSize, map.Item3, map.MapSeed);
    }
    (_choices.Visible, _facts.Visible) = (decides && !table.Starting, !decides || table.Starting);
    if (!_choices.Visible) {
      ListFacts(table);
      return;
    }

    // What is on the screen is ahead of the table then: whatever comes in between would turn it back.
    if (_unanswered > 0) return;
    _reading = true;
    SelectById(_mapTypeButton, (int)table.MapType);
    SelectById(_worldSizeButton, (int)table.WorldSize);
    SelectById(_gameModeButton, (int)table.GameMode);
    // Only at home nobody minds if somebody never comes back.
    var none = _timerButton.GetItemIndex(TIMER_NONE);
    if (none >= 0 && !_session.AtHome) _timerButton.RemoveItem(none);
    SelectById(_timerButton, (int)table.TimerMode);
    SelectById(_teamsButton, table.Teams);
    SelectById(_draftModeButton, table.TribeDraftMode);
    if (!_seedInput.HasFocus()) _seedInput.Text = table.MapSeed == 0 ? "" : $"{table.MapSeed}";
    (_fogCheck.ButtonPressed, _spectatorsCheck.ButtonPressed) = (table.FogEnabled, table.AllowSpectators);
    _houseRules = table.House;
    ShowHouse();
    _aim.Text = AimOf(table.GameMode);
    // Sizes that would leave somebody standing.
    for (var i = 0; i < WORLD_SIZES.Length; i++) _worldSizeButton.SetItemDisabled(i, LobbyRules.MaxPlayersFor(WORLD_SIZES[i].Size) < table.PlayersCount);
    _reading = false;
  }

  /// <summary>The rules, for those who can only read them: what is as usual is left out.</summary>
  private void ListFacts(LobbyData table) {
    Ui.Clear(_facts);
    void Fact(string name, string value) {
      var label = Ui.Text(name, "Caption");
      (label.CustomMinimumSize, label.SizeFlagsVertical) = (new Vector2(FIELD_LABEL, 0f), SizeFlags.ShrinkBegin);
      _facts.AddChild(Ui.Row(12, label, Ui.Paragraph(value, "Strong")));
    }
    Fact("Map", $"{MapTypeName(table.MapType)} {table.WorldSize}×{table.WorldSize}");
    Fact("Mode", $"{GameModeName(table.GameMode)}. {AimOf(table.GameMode)}");
    Fact("Turns", TimerName(table));
    if (table.House != HouseRules.None) Fact("House rules", string.Join(", ", NamesOf(table.House)));
    if (table.Teams > 0) Fact("Teams", TEAMS.First(teams => teams.Count == table.Teams).Label);
    if (table.TribeDraftMode != DRAFT_FREE) Fact("Tribes", DRAFTS.First(draft => draft.Mode == table.TribeDraftMode).Label);
    if (table.MapSeed != 0) Fact("Seed", $"{table.MapSeed}");
    if (!table.FogEnabled) Fact("Fog", "None: the whole map can be seen");
    if (!table.AllowSpectators) Fact("Watching", "Nobody else can");
  }

  private static string AimOf(uint mode) => GAME_MODES.FirstOrDefault(m => m.Mode == (GameMode)mode).Aim ?? "";

  /// <summary>How many times the player has changed something that the server hasn't answered yet. Whoever changes several things in a row is faster than it.</summary>
  private int _unanswered;
  /// <summary>How many seats there will be when everything has been answered.</summary>
  private uint _seatsAsked;
  /// <summary>The same for those who aren't sure whether they are ready.</summary>
  private int _readyUnheard;
  /// <summary>Whether the player has pressed the button that starts the match.</summary>
  private bool _isStarting;

  /// <summary>Asks for something that only the host can do. There is one answer for each of them.</summary>
  private void AsHost(Action ask) {
    _unanswered++;
    ask();
  }

  /// <param name="seats">How many seats to add, or to take away.</param>
  private void SendRules(int seats = 0) {
    if (_reading || Table() is not { Starting: false } table || !Decides(table)) return;
    var size = (uint)_worldSizeButton.GetSelectedId();
    // Two seats in a row are two more, also when the server has only heard of the first one.
    _seatsAsked = Math.Max(table.PlayersCount, Math.Min((uint)((_unanswered > 0 && _seatsAsked > 0 ? _seatsAsked : table.MaxPlayers) + seats), LobbyRules.MaxPlayersFor(size)));
    var rules = new ChangeLobbyPacket {
      LobbyId = table.Id,
      MaxPlayers = _seatsAsked,
      WorldSize = size,
      MapType = (uint)_mapTypeButton.GetSelectedId(),
      GameMode = (uint)_gameModeButton.GetSelectedId(),
      TimerMode = (uint)_timerButton.GetSelectedId(),
      Teams = (byte)_teamsButton.GetSelectedId(),
      TribeDraftMode = (byte)_draftModeButton.GetSelectedId(),
      MapSeed = int.TryParse(_seedInput.Text.Trim(), out var seed) ? seed : 0,
      FogEnabled = _fogCheck.ButtonPressed,
      AllowSpectators = _spectatorsCheck.ButtonPressed,
      House = (uint)_houseRules,
    };
    Settings.Instance?.KeepTable(rules);
    AsHost(() => _session.ChangeLobby(rules));
  }

  // What happens at the table ---------------------------------------------------------------------------------------------------

  /// <summary>Tells what is different from a moment ago, between one message and the next.</summary>
  private void TellNews(LobbyData before, LobbyData now) {
    _complaint = "";
    foreach (var player in now.Players) {
      if (player.IsBot || player.PlayerId == _session.PlayerId) continue;
      if (before[player.PlayerId] is not { } was) {
        Tell($"{player.Name} sits down");
        SoundManager.Instance?.PlaySelect();
        CallBack();
      }
      else if (was.Online != player.Online) Tell(player.Online ? $"{player.Name} is back" : $"{player.Name} is away");
    }
    foreach (var player in before.Players) {
      if (!player.IsBot && now[player.PlayerId] == null) Tell($"{player.Name} leaves the table");
    }
    if (before.Host?.PlayerId != now.Host?.PlayerId) Tell(Decides(now) ? "Now you decide about the match" : $"{NameOf(now)} decides about the match now");
    if (!Decides(now) && (before.MapType, before.WorldSize, Rules(before)) != (now.MapType, now.WorldSize, Rules(now))) {
      TellAgain(ref _lastChange, $"{NameOf(now)} has changed the match: {MapTypeName(now.MapType)} {now.WorldSize}×{now.WorldSize}, {Rules(now)}");
      SoundManager.Instance?.PlaySelect();
    }
    if (!Decides(now) && before.Name != now.Name) TellAgain(ref _lastName, $"{NameOf(now)} has rolled the die, and now this is \"{now.Name}\"");
    if (Decides(now) && now[_session.PlayerId] is { } me && !Waiting(before, me, true).Ready && Waiting(now, me, true).Ready && now.Players.Any(p => !p.IsBot && p != me)) {
      SoundManager.Instance?.PlayYourTurn();
      CallBack();
    }
  }

  private void TellAgain(ref Label? last, string news) {
    if (_talkList.GetChildCount() > 0 && _talkList.GetChild(-1) == last) last!.Text = news;
    else last = Tell(news);
  }

  private Label Tell(string news) {
    var words = Ui.Paragraph(news, "Caption");
    _talkList.AddChild(words);
    Forget(_talkList);
    Callable.From(ScrollChatToEnd).CallDeferred();
    return words;
  }

  /// <summary>For those who are doing something else while they wait.</summary>
  private static void CallBack() {
    if (!DisplayServer.WindowIsFocused()) DisplayServer.WindowRequestAttention();
  }
}
