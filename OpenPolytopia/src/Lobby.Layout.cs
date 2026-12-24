namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>How the lobby is laid out: open lobbies and seats on the left, the player and their games on the right.</summary>
public partial class Lobby {
  private const int MARGIN = 24;
  private const int BODY_TOP = 112;
  private const float SIDE_WIDTH = 372f;
  private const float LABEL_WIDTH = 78f;

  private Button _tabPlayButton = null!, _tabLeaderboardButton = null!, _tabHistoryButton = null!, _chatToggle = null!;
  private Control _playTab = null!, _leaderboardTab = null!, _historyTab = null!, _chatPanel = null!;

  private Control _lobbiesView = null!, _roomView = null!;
  private VBoxContainer _lobbyRows = null!;
  private Label _statusLabel = null!;

  private Label _roomTitle = null!, _roomNote = null!;
  private HFlowContainer _seats = null!;
  private Control _botRow = null!;
  private OptionButton _teamButton = null!, _botDifficultyButton = null!, _botTribeButton = null!, _botTeamButton = null!;
  private Button _addBotButton = null!, _removeBotButton = null!, _readyButton = null!;

  private Control _newMatchWindow = null!, _moreOptions = null!;
  private MapPreview _mapPreview = null!;
  private OptionButton _mapTypeButton = null!, _worldSizeButton = null!, _gameModeButton = null!, _timerButton = null!, _draftModeButton = null!;
  private SpinBox _maxPlayersBox = null!;
  private LineEdit _seedInput = null!;
  private CheckBox _fogCheck = null!, _spectatorsCheck = null!;
  private Button _newMatchButton = null!;

  private TribePicker _tribePicker = null!;
  private SettingsWindow _settings = null!;
  private Button _tribeButton = null!;
  private Medallion _tribeHead = null!;
  private Label _tribeName = null!, _tribeNote = null!;

  private Button _myGamesTab = null!, _spectateTab = null!;
  private Control _myGamesView = null!, _spectateView = null!, _openGameRow = null!;
  private VBoxContainer _gameRows = null!, _activeGameRows = null!;
  private Label _gameStatusLabel = null!, _clockLabel = null!;
  private Button _skipButton = null!, _kickButton = null!;

  private ScrollContainer _chatScroll = null!;
  private VBoxContainer _chatList = null!;
  private LineEdit _chatInput = null!;
  private Question _question = null!;
  private ReplayOverlay _replayOverlay = null!;

  private void BuildUi() {
    LoadTribes();
    var body = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
    AddChild(body);
    body.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    foreach (var (side, room) in ((string, int)[])[("left", MARGIN), ("top", BODY_TOP), ("right", MARGIN), ("bottom", MARGIN)]) body.AddThemeConstantOverride($"margin_{side}", room);

    _playTab = Ui.Row(24, BuildTable().Grow(), BuildSide());
    _leaderboardTab = BuildLeaderboard();
    _historyTab = BuildHistory();
    foreach (var tab in (Control[])[_playTab, _leaderboardTab, _historyTab]) body.AddChild(tab);
    BuildHeader();
    BuildChat();
    BuildNewMatch();

    _replayOverlay = new ReplayOverlay { Name = "ReplayOverlay" };
    _tribePicker = new TribePicker();
    _tribePicker.Picked += OnTribePicked;
    _settings = new SettingsWindow();
    _question = new Question();
    foreach (var layer in (Control[])[_replayOverlay, _tribePicker, _settings, _question]) {
      AddChild(layer);
      layer.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }
    ShowTab(TAB_PLAY);
  }

  /// <summary>All the tribes of the data files, then the ones that only exist in the code.</summary>
  private void LoadTribes() {
    _availableTribes.Clear();
    var seen = new HashSet<TribeType>();
    foreach (var entry in EmbeddedResources.LoadTribes()?.Tribes ?? []) {
      if (seen.Add(entry.TribeType)) _availableTribes.Add(entry.TribeType);
    }
    foreach (var tribe in Enum.GetValues<TribeType>()) {
      if (seen.Add(tribe)) _availableTribes.Add(tribe);
    }
  }

  // Top ---------------------------------------------------------------------------------------------------------

  private void BuildHeader() {
    var name = Ui.Picture(PortraitStudio.Wordmark(), 262f, 56f);
    _tabPlayButton = Ui.Toggle("Play", "WoodTabButton", _ => { });
    _tabLeaderboardButton = Ui.Toggle("Leaderboard", "WoodTabButton", _ => { });
    _tabHistoryButton = Ui.Toggle("Profile & History", "WoodTabButton", _ => { });
    _tabPlayButton.Pressed += () => SwitchTab(TAB_PLAY);
    _tabLeaderboardButton.Pressed += () => SwitchTab(TAB_LEADERBOARD);
    _tabHistoryButton.Pressed += () => SwitchTab(TAB_HISTORY);
    _chatToggle = Ui.Toggle("Chat", "FloatButton", ShowChat);
    _chatToggle.Dress(PortraitStudio.Token("bubble"), 32);
    var refresh = Ui.Button("", "FloatButton", Refresh, "refresh", "Refresh");
    var settings = Ui.TokenButton("", "FloatButton", "gear", 32, () => _settings.Open(), "Settings");
    // Whoever changes profile is still logged in with this one.
    var leave = Ui.Button("Profiles", "FloatButton", () => {
      _network.Leave();
      GetTree().ChangeSceneToFile("res://src/Game.tscn");
    }, tooltip: _network.Profile is { } profile ? $"Playing as {profile}. Go back to the profiles" : "Go back to the profiles");
    leave.Dress(Ui.PieceOf(_network.Profile?.Name ?? ""), 36);
    foreach (var button in (Button[])[_chatToggle, refresh, settings, leave]) button.CustomMinimumSize = new Vector2(0f, 56f);
    var header = Ui.Row(10, name, new Control().Grow(), Ui.Panel("Plaque", Ui.Row(2, _tabPlayButton, _tabLeaderboardButton, _tabHistoryButton)), new Control().Grow(), _chatToggle, refresh, settings, leave);
    AddChild(header);
    header.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
    (header.OffsetLeft, header.OffsetRight, header.OffsetTop) = (MARGIN - 4f, -MARGIN, 16f);
  }

  // Lobbies and seats --------------------------------------------------------------------------------------------

  private Control BuildTable() {
    _statusLabel = Ui.Text("", "Caption").Grow();
    _statusLabel.ClipText = true;
    _newMatchButton = Ui.TokenButton("New match", "PrimaryButton", "map", 30, OpenNewMatch);
    _lobbyRows = Ui.Column(8);
    var list = Ui.Scroll(_lobbyRows).Tall();
    _lobbiesView = Ui.Sheet("Open lobbies", Ui.Column(12, Ui.Row(14, _statusLabel, _newMatchButton), list).Tall()).Tall();

    _roomTitle = Ui.Text("", "Title");
    _roomNote = Ui.Text("", "Caption");
    var leave = Ui.Button("Leave", "SmallDangerButton", () => { if (Room() is { } lobby) _network.LeaveLobby(lobby.Id); });
    leave.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    var back = Ui.IconButton("back", () => ShowRoom(0), "Back to the lobbies, keeping your seat");
    _seats = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
    _seats.AddThemeConstantOverride("h_separation", 10);
    _seats.AddThemeConstantOverride("v_separation", 10);
    var seats = Ui.Scroll(_seats).Tall();

    _teamButton = Options(TEAM_OPTIONS, o => (o.Label, o.Id));
    _teamButton.ItemSelected += _ => {
      if (!_syncingTeam && Room() is { } lobby) _network.SetTeam(lobby.Id, (byte)_teamButton.GetSelectedId());
    };
    _readyButton = Ui.Toggle("I'm ready", "PrimaryButton", ready => { if (Room() is { } lobby) _network.SetReady(lobby.Id, ready); }, "check");
    _readyButton.CustomMinimumSize = new Vector2(190f, 52f);

    _botDifficultyButton = Options(BOT_DIFFICULTIES, o => (o.Label, o.Difficulty));
    SelectById(_botDifficultyButton, 2);
    _botTribeButton = new OptionButton();
    _botTribeButton.AddItem("Random Tribe", BOT_TRIBE_RANDOM_ID);
    AddTribes(_botTribeButton);
    _botTribeButton.Select(0);
    _botTeamButton = Options(TEAM_OPTIONS, o => (o.Label, o.Id));
    foreach (var (option, width) in ((OptionButton, float)[])[(_botDifficultyButton, 118f), (_botTribeButton, 176f), (_botTeamButton, 108f)]) {
      (option.FitToLongestItem, option.ClipText, option.CustomMinimumSize) = (false, true, new Vector2(width, 0f));
    }
    _addBotButton = Ui.Button("+ Add Bot", "SmallPrimaryButton", AddBot);
    _removeBotButton = Ui.Button("Remove Bot", "SmallButton", RemoveBot);
    _botRow = Ui.Panel("Inset", Ui.Row(9, Ui.Token("robot", 34f), _botDifficultyButton, _botTribeButton, _botTeamButton, new Control().Grow(), _addBotButton, _removeBotButton));

    _roomView = Ui.Panel("", Ui.Column(12,
      Ui.Row(12, back, Ui.Column(-2, _roomTitle, _roomNote).Grow(), leave),
      seats,
      _botRow,
      Ui.Row(12, Ui.Text("Team:", "Strong"), _teamButton, new Control().Grow(), _readyButton))).Tall();
    _roomView.Visible = false;

    // Both take the same place.
    var table = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
    table.AddChild(_lobbiesView);
    table.AddChild(_roomView);
    return table;
  }

  // The player -----------------------------------------------------------------------------------------------------

  private Control BuildSide() {
    _tribeHead = new Medallion(110f, UiTheme.PaperShade);
    _tribeName = Ui.Text("", "Title");
    _tribeNote = Ui.Paragraph("", "Caption");
    _tribeButton = Ui.Button("Change tribe", "SmallButton", () => ChooseTribe());
    _tribeButton.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
    var words = Ui.Column(4, _tribeName, _tribeNote, _tribeButton).Grow();
    words.CustomMinimumSize = new Vector2(0f, 122f);
    var me = Ui.Sheet("You play as", Ui.Row(16, Ui.Overhang(_tribeHead, new Vector2(104f, 102f), new Vector2(-6f, -2f)), words));
    ShowMyTribe();

    _myGamesTab = Ui.Toggle("Your games", "TabButton", _ => ShowGames(spectate: false));
    _spectateTab = Ui.Toggle("Spectate", "TabButton", _ => ShowGames(spectate: true));
    _gameRows = Ui.Column(7);
    _gameStatusLabel = Ui.Paragraph("", "Caption");
    _clockLabel = Ui.Text("", "Strong", UiTheme.Brass).Grow();
    _skipButton = Ui.Button("Skip Turn", "SmallButton", SkipOverdue);
    _kickButton = Ui.Button("Kick", "SmallDangerButton", OnKickPressed);
    (_skipButton.Visible, _kickButton.Visible) = (false, false);
    _openGameRow = Ui.Row(8, _clockLabel, _skipButton, _kickButton, Ui.Button("Close", "SmallButton", () => { if (_openGameId != 0) _network.CloseGame(_openGameId); }));
    _openGameRow.Visible = false;
    _myGamesView = Ui.Column(8, Ui.Scroll(_gameRows).Tall(), _gameStatusLabel, _openGameRow).Tall();
    _activeGameRows = Ui.Column(7);
    _spectateView = Ui.Column(8, Ui.Text("Active Games (Spectate)", "Caption"), Ui.Scroll(_activeGameRows).Tall()).Tall();
    var games = Ui.Panel("", Ui.Column(12, Ui.Row(6, _myGamesTab.Grow(), _spectateTab.Grow()), _myGamesView, _spectateView)).Tall();
    ShowGames(spectate: false);

    var side = Ui.Column(18, me, games);
    side.CustomMinimumSize = new Vector2(SIDE_WIDTH, 0f);
    return side;
  }

  private void ShowGames(bool spectate) {
    _myGamesTab.SetPressedNoSignal(!spectate);
    _spectateTab.SetPressedNoSignal(spectate);
    (_myGamesView.Visible, _spectateView.Visible) = (!spectate, spectate);
  }

  private void ShowMyTribe() {
    var (tribe, color) = (MyTribe, MySeatColor);
    (_tribeHead.Disc, _tribeHead.Portrait) = (color, PortraitStudio.Head(tribe, color));
    (_tribeName.Text, _tribeNote.Text) = (TechCatalog.TribeName(tribe), TechCatalog.TribeStory(tribe));
  }

  // A new match ------------------------------------------------------------------------------------------------------

  private void BuildNewMatch() {
    _mapTypeButton = Options(MAP_TYPES, o => (o.Label, (int)o.Type));
    _worldSizeButton = Options(WORLD_SIZES, o => (o.Label, (int)o.Size));
    _maxPlayersBox = new SpinBox { MinValue = LobbyRules.MIN_PLAYERS, MaxValue = LobbyRules.MaxPlayersFor(DEFAULT_WORLD_SIZE), Step = 1, Rounded = true, Value = DEFAULT_MAX_PLAYERS };
    _gameModeButton = Options(GAME_MODES, o => (o.Label, (int)o.Mode));
    _timerButton = Options([("Live", TIMER_LIVE), ("24h", TIMER_DAILY)], o => o);
    _draftModeButton = Options(DRAFT_MODES, o => (o.Label, o.Mode));
    _seedInput = new LineEdit { PlaceholderText = "Random", MaxLength = 11 };
    _fogCheck = Check("Fog", "The map is hidden until somebody explores it");
    _spectatorsCheck = Check("Spec", "Other players can watch the match");
    SelectById(_mapTypeButton, (int)MapType.Continents);
    SelectById(_worldSizeButton, (int)DEFAULT_WORLD_SIZE);
    SelectById(_gameModeButton, (int)GameMode.Might);

    _mapPreview = new MapPreview(330f) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
    _worldSizeButton.ItemSelected += _ => ClampMaxPlayers();
    foreach (var option in (OptionButton[])[_mapTypeButton, _worldSizeButton]) option.ItemSelected += _ => DrawExample();
    _maxPlayersBox.ValueChanged += _ => DrawExample();
    _seedInput.TextChanged += _ => DrawExample();

    _moreOptions = Ui.Column(9, Field("Draft:", _draftModeButton), Field("Seed:", _seedInput), Ui.Row(22, Spacer(LABEL_WIDTH - 10f), _fogCheck, _spectatorsCheck));
    _moreOptions.Visible = false;
    var more = Ui.Toggle("More options", "QuietButton", open => _moreOptions.Visible = open, "chevron");
    more.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
    var form = Ui.Column(9, Field("Map:", _mapTypeButton), Field("Size:", _worldSizeButton), Field("Players:", _maxPlayersBox), Field("Mode:", _gameModeButton), Field("Timer:", _timerButton), more, _moreOptions);
    form.CustomMinimumSize = new Vector2(320f, 0f);

    var create = Ui.Button("Create Lobby", "PrimaryButton", CreateLobby);
    var cancel = Ui.Button("Cancel", "Button", () => _newMatchWindow.Visible = false);
    foreach (var button in (Button[])[create, cancel]) button.CustomMinimumSize = new Vector2(150f, 50f);
    _newMatchWindow = Ui.Stage(Ui.Panel("Modal", Ui.Column(18,
      Ui.NamePlate(Ui.Text("New match"), 56f, centered: true, room: 6f),
      Ui.Row(32, Ui.Column(8, _mapPreview, Ui.Text("An example of this map", "Caption", align: HorizontalAlignment.Center)), form),
      Ui.Row(12, new Control().Grow(), cancel, create))), () => _newMatchWindow.Visible = false);
    AddChild(_newMatchWindow);
    _newMatchWindow.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
  }

  private void OpenNewMatch() {
    _newMatchWindow.Visible = true;
    DrawExample();
  }

  private void DrawExample() {
    if (_newMatchWindow.Visible) _mapPreview.Draw((MapType)_mapTypeButton.GetSelectedId(), SelectedWorldSize(), (int)SelectedPlayers(), SelectedSeed());
  }

  // Chat ----------------------------------------------------------------------------------------------------------------

  private void BuildChat() {
    _chatList = Ui.Column(8);
    _chatScroll = Ui.Scroll(_chatList).Tall();
    _chatInput = new LineEdit { PlaceholderText = "Write to everybody in the lobby", MaxLength = 200 };
    _chatInput.TextSubmitted += _ => SubmitChat();
    _chatPanel = Ui.Sheet("Lobby chat", Ui.Column(12, _chatScroll, _chatInput));
    _chatPanel.CustomMinimumSize = new Vector2(SIDE_WIDTH, 0f);
    _chatPanel.Visible = false;
    AddChild(_chatPanel);
    _chatPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.RightWide);
    (_chatPanel.OffsetLeft, _chatPanel.OffsetRight, _chatPanel.OffsetTop, _chatPanel.OffsetBottom) = (-MARGIN - SIDE_WIDTH, -MARGIN, BODY_TOP, -MARGIN);
  }

  private void ShowChat(bool shown) {
    _chatPanel.Visible = shown;
    if (!shown) return;
    _unreadChat = 0;
    _chatToggle.Text = "Chat";
    _chatInput.GrabFocus();
    Callable.From(ScrollChatToBottom).CallDeferred();
  }

  // Pieces ----------------------------------------------------------------------------------------------------------------

  private static Color MyColor => TechCatalog.PlayerColor(1);

  private static OptionButton Options<T>(IReadOnlyList<T> options, Func<T, (string Label, int Id)> read) {
    var button = new OptionButton { FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
    foreach (var option in options) {
      var (label, id) = read(option);
      button.AddItem(label, id);
    }
    button.Select(0);
    return button;
  }

  private void AddTribes(OptionButton button) {
    foreach (var tribe in _availableTribes) button.AddIconItem(PortraitStudio.Head(tribe, MyColor), TechCatalog.TribeName(tribe), (int)tribe);
  }

  private static CheckBox Check(string text, string tooltip) => new() {
    Text = text, TooltipText = tooltip, ButtonPressed = true, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand,
  };

  private static HBoxContainer Field(string label, Control input) {
    var text = Ui.Text(label, "Strong");
    text.CustomMinimumSize = new Vector2(LABEL_WIDTH, 0f);
    return Ui.Row(12, text, input.Grow());
  }

  private static Control Spacer(float width) => new() { CustomMinimumSize = new Vector2(width, 0f), MouseFilter = MouseFilterEnum.Ignore };
}
