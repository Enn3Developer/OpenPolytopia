namespace OpenPolytopia;

using System;
using Godot;
using OpenPolytopia.Common.Gameplay;

/// <summary>Puts the interface together; shapes and fonts come from the project theme.</summary>
public partial class GameHud {
  private const float MARGIN = 16f;
  private const float SIDE_WIDTH = 360f;
  private const float SIDE_TOP = 94f;
  private const float TURN_TOKEN = 138f;

  // Always on screen
  private PanelContainer _purse = null!;
  private Label _starsLabel = null!;
  private Label _incomeLabel = null!;
  private Control _top = null!;
  private PanelContainer _spectatorPlaque = null!;
  private Label _spectatorNote = null!;
  private PanelContainer _turnPlaque = null!;
  private Medallion _turnHead = null!;
  private Label _turnLabel = null!;
  private Label _roundLabel = null!;
  private Label _clockLabel = null!;
  private Control _overdueRow = null!;
  private Control _awayPlaque = null!;
  private PanelContainer _unreadBadge = null!;
  private Label _unreadLabel = null!;
  private Button _nextUnitButton = null!;
  private Button _endTurnButton = null!;
  private Button _leaveSpectateButton = null!;

  // On the side, one at a time
  private VBoxContainer _side = null!;
  private PanelContainer _menuPanel = null!;
  private Button _playersToggle = null!;
  private Button _chatToggle = null!;
  private Button _mapToggle = null!;
  private Button _logToggle = null!;
  private Button _monumentsToggle = null!;
  private Button _lobbyButton = null!;
  private Button _resignButton = null!;
  private MinimapOverlay _minimap = null!;
  private PanelContainer _mapPanel = null!;
  private PanelContainer _scoreboardPanel = null!;
  private ScrollContainer _scoreboardScroll = null!;
  private VBoxContainer _scoreboardList = null!;
  private PanelContainer _monumentsPanel = null!;
  private VBoxContainer _monumentsList = null!;
  private PanelContainer _activityPanel = null!;
  private VBoxContainer _activityList = null!;
  private PanelContainer _chatPanel = null!;
  private ScrollContainer _chatScroll = null!;
  private VBoxContainer _chatList = null!;
  private LineEdit _chatInput = null!;

  // Messages
  private PanelContainer _toastPanel = null!;
  private Control _toastDot = null!;
  private Label _toastLabel = null!;
  private PanelContainer _turnBannerPanel = null!;
  private Label _turnBannerTitle = null!;
  private Label _turnBannerSubtitle = null!;

  // Windows
  private TechTreeOverlay _techTree = null!;
  private Control _cityRewardOverlay = null!;
  private Label _cityRewardTitle = null!;
  private readonly RewardCard[] _rewardCards = new RewardCard[2];
  private Control _gameOverOverlay = null!;
  private Button _rematchButton = null!;
  private Medallion _gameOverHead = null!;
  private Label _gameOverTitle = null!;
  private Label _gameOverSubtitle = null!;
  private VBoxContainer _gameOverLeaderboard = null!;
  private SettingsWindow _settings = null!;
  private Question _question = null!;

  /// <summary>One of the two gifts for a city that grew.</summary>
  private sealed class RewardCard {
    private readonly TextureRect _picture = Ui.Picture(UiTheme.Icon("star"), 200f, 176f);
    private readonly Label _title = Ui.Text("", "Title", align: HorizontalAlignment.Center);
    private readonly Label _description = Ui.Paragraph("", align: HorizontalAlignment.Center);

    public Button Button { get; }

    public RewardCard(Action chosen) {
      Button = Ui.Button("", "CardButton", chosen);
      Button.CustomMinimumSize = new Vector2(270f, 292f);
      Button.AddChild(Ui.Margin(18, 16, 18, 20, Ui.Column(4, _picture, _title, _description)));
      ((Control)Button.GetChild(0)).SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }

    public void Show(string title, string description, Texture2D picture) =>
      (_title.Text, _description.Text, _picture.Texture) = (title, description, picture);
  }

  private void EnsureBuilt() {
    if (_built) return;
    _built = true;
    Layer = 10;

    BuildTopRow();
    BuildTurnButtons();
    BuildSelection();
    BuildNotes();
    BuildSidePanels();
    BuildMessages();
    BuildVoices();
    BuildWindows();
    BuildHoverTag();
    RefreshTurnButtons();
  }

  /// <summary>Hangs something from a corner or a side of the screen; it grows towards the middle.</summary>
  private void Pin(Control control, Control.LayoutPreset corner, float top = MARGIN, Control? parent = null) {
    if (parent == null) AddChild(control);
    else parent.AddChild(control);
    control.SetAnchorsAndOffsetsPreset(corner);
    var (right, bottom, middle) = (control.AnchorLeft == 1f, control.AnchorTop == 1f, control.AnchorLeft == 0.5f);
    control.GrowHorizontal = middle ? Control.GrowDirection.Both : right ? Control.GrowDirection.Begin : Control.GrowDirection.End;
    control.GrowVertical = bottom ? Control.GrowDirection.Begin : Control.GrowDirection.End;
    var x = middle ? 0f : right ? -MARGIN : MARGIN;
    var y = bottom ? -MARGIN : top;
    (control.OffsetLeft, control.OffsetRight, control.OffsetTop, control.OffsetBottom) = (x, x, y, y);
  }

  private static TextureRect Dot(Color color, float size = 12f) => Ui.Icon("dot", size, color);

  private void BuildTopRow() {
    _top = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
    AddChild(_top);
    _top.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    _starsLabel = Ui.Text("0", "OnWoodNumber");
    _incomeLabel = Ui.Text("+0", "OnWoodStrong", UiTheme.BrassLight).Sized(20);
    _purse = Ui.Plaque("star", _starsLabel, _incomeLabel);
    Pin(_purse, Control.LayoutPreset.TopLeft, parent: _top);
    _purse.OffsetLeft = _purse.OffsetRight = MARGIN + 8f;

    _spectatorNote = Ui.Text("", "OnWoodCaption");
    _spectatorPlaque = Ui.Panel("Plaque", Ui.Row(12, Ui.Token("spyglass", 44f), Ui.Text("SPECTATING", "OnWood"), _spectatorNote));
    _spectatorPlaque.Visible = false;
    Pin(_spectatorPlaque, Control.LayoutPreset.TopLeft, parent: _top);

    _turnHead = new Medallion(72f, UiTheme.PaperShade);
    _turnLabel = Ui.Text("Your turn", "OnWood");
    _roundLabel = Ui.Text("Turn 1", "OnWoodCaption");
    _clockLabel = Ui.Text("", "OnWood");
    _clockLabel.Visible = false;
    _turnPlaque = Ui.Panel("PaintedPlaque", Ui.Row(12, Ui.Overhang(_turnHead, new Vector2(58f, 44f), new Vector2(-14f, -11f)), _turnLabel, _roundLabel, _clockLabel));
    _turnPlaque.MouseFilter = Control.MouseFilterEnum.Ignore;
    _turnPlaque.Centered();

    _overdueRow = Ui.Panel("Plaque", Ui.Row(10,
      Ui.Token("hourglass", 32f), Ui.Text("Out of time", "OnWoodStrong"),
      Ui.Button("Skip", "SmallPrimaryButton", () => OnSkipOverduePressed?.Invoke(), tooltip: "Skip the overdue player's turn"),
      Ui.Button("Kick", "SmallDangerButton", AskKick, tooltip: "Kick the overdue player from this game")));
    _overdueRow.Visible = false;
    _overdueRow.Centered();
    Pin(Ui.Column(12, _turnPlaque, _overdueRow), Control.LayoutPreset.CenterTop, parent: _top);

    var tech = Ui.TokenButton("Tech", "FloatButton", "book", 36, () => {
      if (_lastState != null) ToggleTechTree(_lastState);
    }, "Technologies (T)");
    var menu = Ui.Button("Menu", "FloatButton", () => OpenSide(_menuPanel.Visible ? null : _menuPanel));
    menu.Dress(PortraitStudio.Model("table/compass", UiTheme.Sea, 45f, -62f), 36);
    _reactionButton = Ui.TokenButton("", "FloatButton", "face_laugh", 34, ToggleReactions, "Tokens to throw, and advice (E)");
    foreach (var button in (Button[])[_reactionButton, tech, menu]) button.CustomMinimumSize = new Vector2(0f, 56f);
    _techButton = tech;

    // Red dot on the corner of the menu while there are messages to read.
    _unreadLabel = Ui.Text("1", "Pill", Colors.White, HorizontalAlignment.Center);
    _unreadBadge = Ui.Panel("", _unreadLabel);
    var red = new StyleBoxFlat { BgColor = UiTheme.Danger, ContentMarginLeft = 7f, ContentMarginRight = 7f, ContentMarginBottom = 1f };
    (red.CornerDetail, red.ContentMarginTop) = (1, 1f);
    red.SetCornerRadiusAll(7);
    _unreadBadge.AddThemeStyleboxOverride("panel", red);
    _unreadBadge.MouseFilter = Control.MouseFilterEnum.Ignore;
    _unreadBadge.Visible = false;
    menu.AddChild(_unreadBadge);
    _unreadBadge.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
    _unreadBadge.GrowHorizontal = Control.GrowDirection.Begin;
    (_unreadBadge.OffsetLeft, _unreadBadge.OffsetRight, _unreadBadge.OffsetTop, _unreadBadge.OffsetBottom) = (6f, 6f, -7f, -7f);
    Pin(Ui.Row(10, _reactionButton, tech, menu), Control.LayoutPreset.TopRight, parent: _top);
  }

  private void BuildTurnButtons() {
    _nextUnitButton = Ui.Button("Next Unit", "FloatPrimaryButton", () => OnNextUnitPressed?.Invoke(), tooltip: "Go to the next unit that can act (Tab)");
    _nextUnitButton.Disabled = true;
    _nextUnitButton.SizeFlagsVertical = Control.SizeFlags.ShrinkEnd;

    // The token that goes around the table: whoever ends the turn passes it on.
    _endTurnButton = Ui.Button("End Turn", "TurnButton");
    _endTurnButton.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    _endTurnButton.CustomMinimumSize = new Vector2(TURN_TOKEN, TURN_TOKEN - 8f);
    _endTurnButton.Pressed += HandleEndTurnPressed;
    _leaveSpectateButton = Ui.TokenButton("Leave", "FloatButton", "door", 36, () => OnLeaveSpectatePressed?.Invoke(), "Return to the lobby");
    _leaveSpectateButton.Visible = false;
    _awayPlaque = Ui.Panel("Plaque", Ui.Row(10, Ui.Token("hourglass", 32f), Ui.Text("While you were away", "OnWoodStrong")));
    _awayPlaque.Visible = false;
    var turn = Ui.Column(12, _awayPlaque, _nextUnitButton, _endTurnButton, _leaveSpectateButton);
    foreach (var button in (Control[])[_awayPlaque, _nextUnitButton, _endTurnButton, _leaveSpectateButton]) button.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
    Pin(turn, Control.LayoutPreset.BottomRight);
  }

  // On the side -------------------------------------------------------------------------------------------------------

  private void BuildSidePanels() {
    _side = Ui.Column(0);
    Pin(_side, Control.LayoutPreset.TopRight, SIDE_TOP);
    BuildMenu();
    BuildReactions();

    _minimap = new MinimapOverlay();
    _minimap.OnTileSelected += tile => OnMinimapJump?.Invoke(tile);
    _mapPanel = AddSide("Map", _minimap);

    _scoreboardList = Ui.Column(8);
    _scoreboardScroll = Ui.Scroll(_scoreboardList);
    _scoreboardPanel = AddSide("Players", _scoreboardScroll);

    _monumentsList = Ui.Column(8);
    _monumentsPanel = AddSide("Monuments", Ui.Scroll(_monumentsList, SCOREBOARD_HEIGHT));

    _activityList = Ui.Column(8);
    _activityPanel = AddSide("What happened", _activityList);
    _activityPanel.VisibilityChanged += () => OnActivityShown?.Invoke(_activityPanel.Visible);
    RefreshActivityLog();

    _chatList = Ui.Column(10);
    _chatScroll = Ui.Scroll(_chatList, 260f);
    _chatInput = new LineEdit { PlaceholderText = "Write a message", MaxLength = 200 }.Grow();
    _chatInput.TextSubmitted += _ => SubmitChat();
    _chatInput.GuiInput += ev => {
      if (ev is InputEventKey { Pressed: true, Keycode: Key.Escape }) {
        _chatInput.ReleaseFocus();
        GetViewport().SetInputAsHandled();
      }
    };
    _chatPanel = AddSide("Match chat", Ui.Column(12, _chatScroll, _chatInput));
  }

  private PanelContainer AddSide(string title, Control content) {
    var header = Ui.Row(8, Ui.NamePlate(Ui.Text(title), 34f), Ui.IconButton("close", () => OpenSide(null), "Close"));
    var panel = Ui.Panel("", Ui.Column(8, header, content));
    panel.CustomMinimumSize = new Vector2(SIDE_WIDTH, 0f);
    panel.Visible = false;
    _side.AddChild(panel);
    return panel;
  }

  private void BuildMenu() {
    _playersToggle = MenuToggle("Players", "meeple", null, on => OpenSide(on ? _scoreboardPanel : null));
    _monumentsToggle = MenuToggle("Monuments", "trophy", null, on => OpenSide(on ? _monumentsPanel : null));
    _chatToggle = MenuToggle("Chat", "bubble", null, on => OpenSide(on ? _chatPanel : null));
    _mapToggle = MenuToggle("Map", "map", "G", on => OpenSide(on ? _mapPanel : null));
    _logToggle = MenuToggle("What happened", "chronicle", null, on => OpenSide(on ? _activityPanel : null));
    var capital = MenuRow(Ui.Button("Go to capital", "RowButton", () => OnFocusCapitalPressed?.Invoke()), "crown", "C");
    var picture = MenuRow(Ui.Button("Take a picture", "RowButton", () => {
      OpenSide(null);
      OnPicturePressed?.Invoke();
    }), "camera", "P");
    var rulebook = MenuRow(Ui.Button("Rulebook", "RowButton", () => {
      OpenSide(null);
      Rulebook.Instance?.Open();
    }), "rulebook", "F1");
    var settings = MenuRow(Ui.Button("Settings", "RowButton", () => {
      OpenSide(null);
      _settings.Open();
    }), "gear");
    _lobbyButton = MenuRow(Ui.Button("Lobby", "RowButton", () => OnBackToLobbyPressed?.Invoke(), tooltip: "The match goes on without you"), "door");
    _resignButton = MenuRow(Ui.Button("Resign", "RowButton", AskResign), "flag");

    _menuPanel = Ui.Panel("", Ui.Column(0,
      _playersToggle, _monumentsToggle, _chatToggle, _mapToggle, _logToggle, capital, picture, Ui.Rule(), rulebook, settings, _lobbyButton, _resignButton));
    _menuPanel.CustomMinimumSize = new Vector2(290f, 0f);
    _menuPanel.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd;
    _menuPanel.Visible = false;
    _side.AddChild(_menuPanel);
  }

  private static Button MenuToggle(string text, string token, string? key, Action<bool> toggled) => MenuRow(Ui.Toggle(text, "RowButton", toggled), token, key);

  private static Button MenuRow(Button row, string token, string? key = null) {
    row.Dress(PortraitStudio.Token(token), 32);
    row.Alignment = HorizontalAlignment.Left;
    row.CustomMinimumSize = new Vector2(0f, 46f);
    if (key == null) return row;
    var hint = Ui.Text(key, "Caption", UiTheme.InkFaint, HorizontalAlignment.Right);
    row.AddChild(hint);
    hint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    hint.OffsetRight = -14f;
    return row;
  }

  // Messages ----------------------------------------------------------------------------------------------------------

  private void BuildMessages() {
    _turnBannerTitle = Ui.Text("", "Display", align: HorizontalAlignment.Center);
    _turnBannerSubtitle = Ui.Text("", "Heading", align: HorizontalAlignment.Center);
    _turnBannerPanel = Ui.Panel("Ribbon", Ui.Column(-8, _turnBannerTitle, _turnBannerSubtitle));
    _turnBannerPanel.Visible = false;
    _turnBannerPanel.MouseFilter = Control.MouseFilterEnum.Ignore;
    AddCentered(_turnBannerPanel, 170f, 150f);

    _toastDot = Dot(UiTheme.Sea, 14f);
    _toastLabel = Ui.Text("", "OnWoodStrong");
    _toastPanel = Ui.Panel("Toast", Ui.Row(11, _toastDot, _toastLabel));
    _toastPanel.Visible = false;
    _toastPanel.MouseFilter = Control.MouseFilterEnum.Ignore;
    AddCentered(_toastPanel, 98f, 50f);
  }

  private void AddCentered(Control panel, float top, float height) {
    var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    center.AddChild(panel);
    AddChild(center);
    center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
    (center.OffsetTop, center.OffsetBottom) = (top, top + height);
  }

  // Windows -----------------------------------------------------------------------------------------------------------

  private void BuildWindows() {
    _techTree = new TechTreeOverlay();
    _techTree.OnResearchRequested += techId => OnResearchPressed?.Invoke(techId);
    AddChild(_techTree);
    _techTree.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    _techTree.VisibilityChanged += () => _top.Visible = !_techTree.Visible;

    _cityRewardTitle = Ui.Text("");
    var cards = Ui.Row(20);
    for (var i = 0; i < _rewardCards.Length; i++) {
      var choice = (uint)i;
      _rewardCards[i] = new RewardCard(() => {
        CloseCityRewardModal();
        OnCityRewardChosen?.Invoke(_pendingRewardPos, choice);
      });
      cards.AddChild(_rewardCards[i].Button);
    }
    _cityRewardOverlay = AddWindow(Ui.Panel("Modal", Ui.Column(16,
      Ui.NamePlate(_cityRewardTitle, 56f, centered: true, room: 8f),
      cards,
      Ui.Button("Decide Later", "SmallButton", CloseCityRewardModal).Centered())));

    _gameOverHead = new Medallion(150f, UiTheme.PaperShade);
    _gameOverTitle = Ui.Text("", "Display", align: HorizontalAlignment.Center).Sized(66);
    _gameOverSubtitle = Ui.Text("", "Caption", align: HorizontalAlignment.Center).Sized(18);
    _gameOverLeaderboard = Ui.Column(5);
    var window = Ui.Panel("Modal", Ui.Column(18,
      Ui.Overhang(_gameOverHead, new Vector2(150f, 42f), new Vector2(0f, -108f)).Centered(),
      Ui.Column(-8, _gameOverTitle, _gameOverSubtitle),
      _gameOverLeaderboard,
      Ui.Row(12,
        _rematchButton = Ui.Button("Rematch", "PrimaryButton", () => OnRematchPressed?.Invoke()).Grow(),
        Ui.Button("Watch Replay", "Button", () => OnWatchReplayPressed?.Invoke()).Grow(),
        Ui.Button("Back to Lobby", "Button", () => OnBackToLobbyPressed?.Invoke()).Grow())));
    window.CustomMinimumSize = new Vector2(600f, 0f);
    _gameOverOverlay = AddWindow(window);

    _settings = new SettingsWindow();
    _question = new Question();
    foreach (var layer in (Control[])[_settings, _question]) {
      AddChild(layer);
      layer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }
  }

  private Control AddWindow(Control window) {
    var stage = Ui.Stage(window);
    AddChild(stage);
    stage.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    return stage;
  }

  private void AskResign() =>
    _question.Ask("Resign", "You will be eliminated from this match right away.", "Resign", () => OnResignConfirmed?.Invoke());

  private void AskKick() =>
    _question.Ask("Kick player", "Remove the player who ran out of time from this match?", "Kick", () => OnKickOverdueConfirmed?.Invoke());

  private void AskBreakPeace(uint playerId) =>
    _question.Ask("Break peace", "Your troops leave their territory and you cannot attack them for one turn.", "Break Peace",
      () => OnDiplomacyActionPressed?.Invoke(playerId, DiplomacyAction.BreakPeace));
}
