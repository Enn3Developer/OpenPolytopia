namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Common;
using Common.Gameplay;
using Godot;

/// <summary>How the lobby is laid out: tables on the left, the player and their matches on the right.</summary>
public partial class LobbyScreen {
  private const int MARGIN = 24;
  private const int BODY_TOP = 112;
  private const float SIDE_WIDTH = 372f;

  private Button _tabPlayButton = null!, _tabLeaderboardButton = null!, _tabHistoryButton = null!, _chatToggle = null!;
  private Control _playTab = null!, _leaderboardTab = null!, _historyTab = null!, _chatPanel = null!;

  private Control _lobbiesView = null!, _side = null!;
  private VBoxContainer _lobbyRows = null!;
  private Label _statusLabel = null!;
  private Button _newMatchButton = null!;

  private TribePicker _tribePicker = null!;
  private SettingsWindow _settings = null!;
  private Medallion _tribeHead = null!;
  private Label _tribeName = null!, _tribeNote = null!;

  private Button _myGamesTab = null!, _spectateTab = null!;
  private Control _myGamesView = null!, _spectateView = null!;
  private VBoxContainer _gameRows = null!, _activeGameRows = null!;
  private Label _gameStatusLabel = null!;

  private ScrollContainer _chatScroll = null!;
  /// <summary>What is said to everybody, and what is said at the table on show.</summary>
  private VBoxContainer _chatList = null!, _talkList = null!;
  private Label _chatTitle = null!;
  private LineEdit _chatInput = null!;
  private Question _question = null!;
  private Gazette _gazette = null!;
  private readonly ParcelWindow _parcel = new();
  private ParcelOffer _offer = null!;
  private Postcard _postcard = null!;
  private ReplayOverlay _replayOverlay = null!;

  private void BuildUi() {
    LoadTribes();
    var body = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
    AddChild(body);
    body.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    foreach (var (side, room) in ((string, int)[])[("left", MARGIN), ("top", BODY_TOP), ("right", MARGIN), ("bottom", MARGIN)]) body.AddThemeConstantOverride($"margin_{side}", room);

    // The table takes the place of the list, and what is about it the place of what is about the player.
    _playTab = Ui.Row(24, InOnePlace(BuildList(), BuildTable()).Grow(), InOnePlace(_side = BuildSide(), BuildTableSide()));
    _leaderboardTab = BuildLeaderboard();
    _historyTab = BuildHistory();
    foreach (var tab in (Control[])[_playTab, _leaderboardTab, _historyTab]) body.AddChild(tab);
    BuildHeader();
    BuildChat();

    _replayOverlay = new ReplayOverlay { Name = "ReplayOverlay" };
    _tribePicker = new TribePicker();
    _tribePicker.Picked += OnTribePicked;
    _settings = new SettingsWindow(_parcel);
    _question = new Question();
    _gazette = new Gazette();
    _postcard = new Postcard();
    foreach (var layer in (Control[])[_replayOverlay, _tribePicker, _workbench, BuildPots(), BuildHouse(), _settings, _question, _gazette, _parcel, _postcard]) {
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
    var name = Ui.Picture(PortraitStudio.Wordmark(), 236f, 56f);
    _tabPlayButton = Ui.Toggle("Play", "WoodTabButton", _ => { });
    _tabLeaderboardButton = Ui.Toggle("Leaderboard", "WoodTabButton", _ => { });
    _tabHistoryButton = Ui.Toggle("Profile & History", "WoodTabButton", _ => { });
    _tabHistoryButton.AddChild(_newMedals = Ui.NewsDot());
    _tabPlayButton.Pressed += () => SwitchTab(TAB_PLAY);
    _tabLeaderboardButton.Pressed += () => SwitchTab(TAB_LEADERBOARD);
    _tabHistoryButton.Pressed += () => SwitchTab(TAB_HISTORY);
    _chatToggle = Ui.Toggle("Chat", "FloatButton", ShowChat);
    _chatToggle.Dress(PortraitStudio.Token("bubble"), 32);
    var settings = Ui.TokenButton("", "FloatButton", "gear", 32, () => _settings.Open(), "Settings");
    settings.AddChild(new ParcelSign(_parcel));
    // Whoever changes profile is still logged in with this one.
    var leave = Ui.Button("Profiles", "FloatButton", () => {
      _session.Leave();
      GetTree().ChangeSceneToFile("res://src/Screens/StartScreen.tscn");
    });
    leave.Dress(Ui.PieceOf(_session.Profile?.Name ?? ""), 36);
    // Alone there is nobody to talk to, and nobody to be better than.
    _chatToggle.Visible = _tabLeaderboardButton.Visible = !_session.AtHome;
    foreach (var button in (Button[])[_chatToggle, settings, leave]) button.CustomMinimumSize = new Vector2(0f, 56f);
    var header = Ui.Row(10, name, new Control().Grow(), Ui.Panel("Plaque", Ui.Row(2, _tabPlayButton, _tabLeaderboardButton, _tabHistoryButton)), new Control().Grow(), _chatToggle, settings, leave);
    AddChild(header);
    header.SetAnchorsAndOffsetsPreset(LayoutPreset.TopWide);
    (header.OffsetLeft, header.OffsetRight, header.OffsetTop) = (MARGIN - 4f, -MARGIN, 16f);
    settings.LeaveRulebook();
  }

  // Tables --------------------------------------------------------------------------------------------------------

  private Control BuildList() {
    _statusLabel = Ui.Text("", "Caption").Grow();
    _statusLabel.ClipText = true;
    _newMatchButton = Ui.TokenButton("New match", "PrimaryButton", "map", 30, () => SetTable());
    _lobbyRows = Ui.Column(8);
    _lobbiesView = Ui.Column(36, BuildDaily(), Ui.Sheet(_session.AtHome ? "Your tables" : "Open tables", Ui.Column(12, Ui.Row(14, _statusLabel, _newMatchButton), Ui.Scroll(_lobbyRows).Tall()).Tall()).Tall()).Tall();
    return _lobbiesView;
  }

  private static MarginContainer InOnePlace(params Control[] views) {
    var place = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
    foreach (var view in views) place.AddChild(view);
    return place;
  }

  // The player -----------------------------------------------------------------------------------------------------

  private Control BuildSide() {
    _tribeHead = new Medallion(110f, UiTheme.PaperShade);
    _tribeName = Ui.Text("", "Title");
    _tribeNote = Ui.Paragraph("", "Caption");
    var words = Ui.Column(4, _tribeName, _tribeNote).Grow();
    words.CustomMinimumSize = new Vector2(0f, 88f);
    // Their coat of arms leans against the portrait.
    var portrait = Ui.Overhang(_tribeHead, new Vector2(104f, 102f), new Vector2(-6f, -2f));
    _myCrest = Ui.Picture(Crests.Picture(MySet.Kit, MyColor), CREST_AT_HOME, CREST_AT_HOME);
    portrait.AddChild(_myCrest);
    (_myCrest.Position, _myCrest.Size) = (new Vector2(-16f, 54f), _myCrest.CustomMinimumSize);
    _paintButton = Ui.Button(WorkbenchWindow.INVITATION, "SmallButton", OpenWorkbench).Grow();
    _paintButton.AddChild(_keyNews = Ui.NewsDot());
    var me = Ui.Sheet("You play as", Ui.Column(12, Ui.Row(16, portrait, words), Ui.Row(8, Ui.Button("Change tribe", "SmallButton", () => ChooseTribe()).Grow(), _paintButton)));
    ShowMyTribe();

    _myGamesTab = Ui.Toggle("Your games", "TabButton", _ => ShowGames(spectate: false));
    _spectateTab = Ui.Toggle("Spectate", "TabButton", _ => ShowGames(spectate: true));
    _spectateTab.Visible = !_session.AtHome;
    _gameRows = Ui.Column(7);
    _gameStatusLabel = Ui.Paragraph("", "Caption");
    _myGamesView = Ui.Column(8, Ui.Scroll(_gameRows).Tall(), _gameStatusLabel).Tall();
    _activeGameRows = Ui.Column(7);
    _spectateView = Ui.Scroll(_activeGameRows).Tall();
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
    var (tribe, color) = (MyTribe, MyColor);
    (_tribeHead.Disc, _tribeHead.Portrait) = (color, PortraitStudio.Head(new Edition(tribe, MySet.Kit), color));
    (_tribeName.Text, _tribeNote.Text) = (TechCatalog.TribeName(tribe), TechCatalog.TribeStory(tribe));
    PortraitStudio.Hang(_myCrest, Crests.Picture(MySet.Kit, color));
    _paintButton.Dress(WorkbenchWindow.Sign, 24);
  }

  // Chat ----------------------------------------------------------------------------------------------------------------

  private void BuildChat() {
    (_chatList, _talkList) = (Ui.Column(8), Ui.Column(8));
    _chatScroll = Ui.Scroll(InOnePlace(_chatList, _talkList)).Tall();
    _chatInput = new LineEdit { MaxLength = 200 };
    _chatInput.TextSubmitted += text => {
      _session.SendChatMessage(0, text, Table()?.Id ?? 0);
      _chatInput.Clear();
    };
    _chatTitle = Ui.Text("");
    _chatPanel = Ui.Panel("", Ui.Column(8, Ui.NamePlate(_chatTitle, 38f, room: 6f), Ui.Column(12, _chatScroll, _chatInput).Tall()));
    _chatPanel.CustomMinimumSize = new Vector2(SIDE_WIDTH, 0f);
    _chatPanel.Visible = false;
    AddChild(_chatPanel);
    _chatPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.RightWide);
    (_chatPanel.OffsetLeft, _chatPanel.OffsetRight, _chatPanel.OffsetTop, _chatPanel.OffsetBottom) = (-MARGIN - SIDE_WIDTH, -MARGIN, BODY_TOP, -MARGIN);
  }

  private void ShowChat(bool shown) {
    _chatPanel.Visible = shown;
    // The chat takes the place of what is on the right, and nothing of it has to stick out.
    _side.Modulate = _tableSide.Modulate = shown ? Colors.Transparent : Colors.White;
    ShowUnread();
    if (!shown) return;
    _chatInput.GrabFocus();
    Callable.From(ScrollChatToEnd).CallDeferred();
  }

  /// <summary>At a table the chat is only for those who sit there.</summary>
  private void ShowUnread() {
    var table = Table() != null;
    if (_chatPanel.Visible && table) _unreadTalk = 0;
    else if (_chatPanel.Visible) _unreadChat = 0;
    (_chatList.Visible, _talkList.Visible) = (!table, table);
    (_chatTitle.Text, _chatInput.PlaceholderText) = table ? ("Table chat", "Write to this table") : ("Lobby chat", "Write to everybody in the lobby");
    var unread = table ? _unreadTalk : _unreadChat;
    _chatToggle.Text = unread > 0 ? $"Chat ({unread})" : "Chat";
  }

  // Pieces ----------------------------------------------------------------------------------------------------------------

  private static Color MyColor => MySet.Color;

  private static OptionButton Options<T>(IReadOnlyList<T> options, Func<T, (string Label, int Id)> read) {
    var button = new OptionButton { FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
    foreach (var option in options) {
      var (label, id) = read(option);
      button.AddItem(label, id);
    }
    button.Select(0);
    return button;
  }

  private static CheckBox Check(string text, string tooltip) => new() {
    Text = text, TooltipText = tooltip, ButtonPressed = true, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand,
  };

  private static HBoxContainer Field(string label, Control input) {
    var text = Ui.Text(label, "Strong");
    text.CustomMinimumSize = new Vector2(FIELD_LABEL, 0f);
    return Ui.Row(12, text, input.Grow());
  }

  private static Control Spacer(float width) => new() { CustomMinimumSize = new Vector2(width, 0f), MouseFilter = MouseFilterEnum.Ignore };
}
