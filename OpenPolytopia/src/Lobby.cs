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
  private static readonly Color[] CHAT_SENDER_COLORS = [
    new(125f / 255f, 211f / 255f, 252f / 255f), // sky-300
    new(110f / 255f, 231f / 255f, 183f / 255f), // emerald-300
    new(252f / 255f, 211f / 255f, 77f / 255f),  // amber-300
    new(196f / 255f, 181f / 255f, 253f / 255f), // violet-300
    new(253f / 255f, 164f / 255f, 175f / 255f), // rose-300
  ];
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

  private static readonly Color BG_DARK = new(15f / 255f, 23f / 255f, 42f / 255f); // #0F172A
  private static readonly Color CARD_BG = new(17f / 255f, 24f / 255f, 39f / 255f, 0.96f); // #111827
  private static readonly Color INPUT_BG = new(11f / 255f, 18f / 255f, 32f / 255f); // #0B1220
  private static readonly Color BORDER_SLATE = new(51f / 255f, 65f / 255f, 85f / 255f); // #334155
  private static readonly Color SKY_BG = new(2f / 255f, 132f / 255f, 199f / 255f); // #0284C7
  private static readonly Color SKY_BORDER = new(56f / 255f, 189f / 255f, 248f / 255f); // #38BDF8
  private static readonly Color EMERALD_BG = new(5f / 255f, 150f / 255f, 105f / 255f); // #059669
  private static readonly Color EMERALD_BORDER = new(52f / 255f, 211f / 255f, 153f / 255f); // #34D399
  private static readonly Color CRIMSON_BG = new(153f / 255f, 27f / 255f, 27f / 255f); // #991B1B
  private static readonly Color CRIMSON_BORDER = new(248f / 255f, 113f / 255f, 113f / 255f); // #F87171
  private static readonly Color AMBER_BG = new(180f / 255f, 83f / 255f, 9f / 255f); // #B45309
  private static readonly Color AMBER_BORDER = new(251f / 255f, 191f / 255f, 36f / 255f); // #FBBF24
  private static readonly Color SLATE_BG = new(30f / 255f, 41f / 255f, 59f / 255f); // #1E293B
  private static readonly Color SLATE_BORDER = new(71f / 255f, 85f / 255f, 105f / 255f); // #475569
  private static readonly Color TEXT_LIGHT = new(241f / 255f, 245f / 255f, 249f / 255f);
  private static readonly Color TEXT_SLATE = new(203f / 255f, 213f / 255f, 225f / 255f);
  private static readonly Color TEXT_MUTED = new(100f / 255f, 116f / 255f, 139f / 255f);

  private readonly List<Action> _cleanups = [];
  private readonly List<ActiveGameInfo> _activeGames = [];
  private ItemList _lobbyList = null!, _gameList = null!, _activeGameList = null!;
  private OptionButton _tribeButton = null!, _worldSizeButton = null!, _timerButton = null!, _gameModeButton = null!, _mapTypeButton = null!;
  private OptionButton _teamButton = null!, _draftModeButton = null!;
  private LineEdit _seedInput = null!;
  private CheckBox _fogCheck = null!, _spectatorsCheck = null!;
  private PanelContainer _tribePreviewPanel = null!;
  private ColorRect _tribePreviewDot = null!;
  private Label _tribePreviewLabel = null!;
  private SpinBox _maxPlayersBox = null!;
  private Button _createButton = null!, _joinButton = null!, _leaveButton = null!;
  private Button _openButton = null!, _closeButton = null!, _resignButton = null!, _skipButton = null!, _kickButton = null!;
  private Button _spectateButton = null!;
  private CheckButton _readyButton = null!;
  private ConfirmationDialog _kickDialog = null!, _resignDialog = null!;
  private Label _statusLabel = null!, _gameStatusLabel = null!, _clockLabel = null!, _activeGamesStatusLabel = null!;
  private ScrollContainer _chatScroll = null!;
  private VBoxContainer _chatList = null!;
  private LineEdit _chatInput = null!;

  private NetworkNode _network = null!;
  private GameStatePacket? _viewState;
  private (ulong GameId, uint Turn, uint Player)? _confirmedKick;
  private ulong _openGameId, _requestedGameId, _resignGameId, _pendingOverdueGameId, _clockReceivedAt;
  private uint _clockMode, _clockPlayerId, _myGamePlayerId;
  private long _clockRemainingMs;
  private bool _hasClock, _awaitingStartedGame, _switching, _syncingTeam;
  private long _lastClockSecond = long.MinValue;
  private bool _lastClockOverdue;
  private uint _lastClockPlayerId;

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
    Sub(() => _network.ActiveGamesReceived += OnActiveGamesReceived, () => _network.ActiveGamesReceived -= OnActiveGamesReceived);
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
    RefreshList();
    RefreshGameList();
    RefreshActiveGameList();
    UpdateButtons();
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
        _statusLabel.Text = "Creating rematch lobby...";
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
    _skipButton.Disabled = _kickButton.Disabled = !overdue;
    var who = _clockPlayerId == _myGamePlayerId ? "You have" : $"Player {_clockPlayerId} has";
    _clockLabel.Text = left <= 0 ? "Turn overdue" : $"{who} {TimeSpan.FromMilliseconds(left):hh\\:mm\\:ss} left";
  }

  private void Sub(Action subscribe, Action unsubscribe) {
    subscribe();
    _cleanups.Add(unsubscribe);
  }

  private void BuildUi() {
    var bg = Add(this, new ColorRect {
      Color = BG_DARK,
      MouseFilter = MouseFilterEnum.Ignore,
    });
    bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

    var margin = Add(this, new MarginContainer());
    margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    margin.AddThemeConstantOverride("margin_left", 24);
    margin.AddThemeConstantOverride("margin_top", 14);
    margin.AddThemeConstantOverride("margin_right", 24);
    margin.AddThemeConstantOverride("margin_bottom", 14);

    var root = Add(margin, new VBoxContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      SizeFlagsVertical = SizeFlags.ExpandFill,
    });
    root.AddThemeConstantOverride("separation", 10);

    // Header bar
    var headerBar = Add(root, new HBoxContainer());
    headerBar.AddThemeConstantOverride("separation", 10);
    var title = Add(headerBar, new Label {
      Text = "OpenPolytopia  •  Lobbies",
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      VerticalAlignment = VerticalAlignment.Center,
    });
    title.AddThemeFontSizeOverride("font_size", 28);
    title.AddThemeColorOverride("font_color", TEXT_LIGHT);
    title.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.55f));
    title.AddThemeConstantOverride("shadow_offset_x", 0);
    title.AddThemeConstantOverride("shadow_offset_y", 2);

    var refreshButton = AddButton(headerBar, "Refresh", () => {
      _network.RefreshLobbies();
      _network.RefreshMyGames();
      _network.RequestActiveGames();
    });
    StyleButton(refreshButton, SLATE_BG, SLATE_BORDER);
    var logoutButton = AddButton(headerBar, "Logout", () => {
      _network.Logout();
      GetTree().ChangeSceneToFile("res://src/Game.tscn");
    });
    StyleButton(logoutButton, SLATE_BG, SLATE_BORDER);

    // Lobbies card
    var lobbiesCard = AddCard(root, out var lobbiesBox);
    lobbiesCard.SizeFlagsVertical = SizeFlags.ExpandFill;

    var lobbiesHeadingRow = Add(lobbiesBox, new HBoxContainer());
    var lobbiesHeading = Add(lobbiesHeadingRow, new Label {
      Text = "Available Lobbies",
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
    });
    lobbiesHeading.AddThemeFontSizeOverride("font_size", 19);
    lobbiesHeading.AddThemeColorOverride("font_color", TEXT_LIGHT);

    var createBar = Add(lobbiesBox, new HBoxContainer());
    createBar.AddThemeConstantOverride("separation", 8);
    AddFieldLabel(createBar, "Tribe:");
    _tribeButton = Add(createBar, new OptionButton());
    var tribes = EmbeddedResources.LoadTribes()?.Tribes ?? [];
    foreach (var entry in tribes) _tribeButton.AddItem(entry.TribeType.ToString(), (int)entry.TribeType);
    if (_tribeButton.ItemCount > 0) _tribeButton.Select(0);
    StyleOptionButton(_tribeButton);

    AddFieldLabel(createBar, "Map:");
    _mapTypeButton = Add(createBar, new OptionButton());
    foreach (var (label, type) in MAP_TYPES) _mapTypeButton.AddItem(label, (int)type);
    _mapTypeButton.Select(_mapTypeButton.GetItemIndex((int)MapType.Continents));
    StyleOptionButton(_mapTypeButton);

    AddFieldLabel(createBar, "Size:");
    _worldSizeButton = Add(createBar, new OptionButton());
    foreach (var (label, size) in WORLD_SIZES) _worldSizeButton.AddItem(label, (int)size);
    _worldSizeButton.Select(_worldSizeButton.GetItemIndex((int)DEFAULT_WORLD_SIZE));
    StyleOptionButton(_worldSizeButton);

    AddFieldLabel(createBar, "Players:");
    _maxPlayersBox = Add(createBar, new SpinBox {
      MinValue = LobbyRules.MIN_PLAYERS,
      MaxValue = LobbyRules.MaxPlayersFor(DEFAULT_WORLD_SIZE),
      Step = 1,
      Rounded = true,
      Value = DEFAULT_MAX_PLAYERS,
    });
    StyleSpinBox(_maxPlayersBox);
    _worldSizeButton.ItemSelected += _ => ClampMaxPlayers();

    AddFieldLabel(createBar, "Team:");
    _teamButton = Add(createBar, new OptionButton());
    foreach (var (label, id) in TEAM_OPTIONS) _teamButton.AddItem(label, id);
    _teamButton.Select(_teamButton.GetItemIndex(0));
    StyleOptionButton(_teamButton);
    _teamButton.ItemSelected += _ => {
      if (_syncingTeam) return;
      if (SelectedLobby() is { } lobby && lobby[_network.PlayerId] != null)
        _network.SetTeam(lobby.Id, (byte)_teamButton.GetSelectedId());
    };

    var createSpacer = Add(createBar, new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
    createSpacer.MouseFilter = MouseFilterEnum.Ignore;

    _createButton = AddButton(createBar, "Create Lobby", () => {
      var worldSize = SelectedWorldSize();
      var maxPlayers = (uint)Math.Clamp((int)_maxPlayersBox.Value, (int)LobbyRules.MIN_PLAYERS, (int)LobbyRules.MaxPlayersFor(worldSize));
      _network.CreateLobby(
        maxPlayers,
        worldSize,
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
    });
    StyleButton(_createButton, EMERALD_BG, EMERALD_BORDER);

    var optionsBar = Add(lobbiesBox, new HBoxContainer());
    optionsBar.AddThemeConstantOverride("separation", 8);

    AddFieldLabel(optionsBar, "Mode:");
    _gameModeButton = Add(optionsBar, new OptionButton());
    foreach (var (label, mode) in GAME_MODES) _gameModeButton.AddItem(label, (int)mode);
    _gameModeButton.Select(_gameModeButton.GetItemIndex((int)GameMode.Might));
    StyleOptionButton(_gameModeButton);

    AddFieldLabel(optionsBar, "Timer:");
    _timerButton = Add(optionsBar, new OptionButton());
    _timerButton.AddItem("Live", TIMER_LIVE);
    _timerButton.AddItem("24h", TIMER_DAILY);
    _timerButton.Select(_timerButton.GetItemIndex(TIMER_LIVE));
    StyleOptionButton(_timerButton);

    AddFieldLabel(optionsBar, "Draft:");
    _draftModeButton = Add(optionsBar, new OptionButton());
    foreach (var (label, mode) in DRAFT_MODES) _draftModeButton.AddItem(label, mode);
    _draftModeButton.Select(_draftModeButton.GetItemIndex(0));
    StyleOptionButton(_draftModeButton);

    AddFieldLabel(optionsBar, "Seed:");
    _seedInput = Add(optionsBar, new LineEdit {
      CustomMinimumSize = new Vector2(78, 0),
      PlaceholderText = "Random",
      MaxLength = 11,
    });
    StyleLineEdit(_seedInput);

    _fogCheck = Add(optionsBar, new CheckBox {
      Text = "Fog",
      ButtonPressed = true,
      FocusMode = FocusModeEnum.None,
      MouseDefaultCursorShape = CursorShape.PointingHand,
    });
    StyleCheckBox(_fogCheck);

    _spectatorsCheck = Add(optionsBar, new CheckBox {
      Text = "Spec",
      ButtonPressed = true,
      TooltipText = "Allow spectators",
      FocusMode = FocusModeEnum.None,
      MouseDefaultCursorShape = CursorShape.PointingHand,
    });
    StyleCheckBox(_spectatorsCheck);

    // 1-line Tribe Preview pill
    _tribePreviewPanel = Add(optionsBar, new PanelContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
    });
    var previewRow = Add(_tribePreviewPanel, new HBoxContainer());
    previewRow.AddThemeConstantOverride("separation", 8);
    var dotFrame = Add(previewRow, new PanelContainer {
      CustomMinimumSize = new Vector2(14, 14),
      SizeFlagsVertical = SizeFlags.ShrinkCenter,
      MouseFilter = MouseFilterEnum.Ignore,
    });
    dotFrame.AddThemeStyleboxOverride("panel", MakeBox(Colors.Transparent, new Color(1f, 1f, 1f, 0.35f), cornerRadius: 4, borderWidth: 1, padX: 0, padY: 0));
    _tribePreviewDot = Add(dotFrame, new ColorRect {
      CustomMinimumSize = new Vector2(12, 12),
      MouseFilter = MouseFilterEnum.Ignore,
    });
    _tribePreviewLabel = Add(previewRow, new Label {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      ClipText = true,
    });
    _tribePreviewLabel.AddThemeFontSizeOverride("font_size", 13);
    _tribePreviewLabel.AddThemeColorOverride("font_color", TEXT_SLATE);
    _tribeButton.ItemSelected += _ => UpdateTribePreview();
    UpdateTribePreview();

    _lobbyList = AddList(lobbiesBox);
    var bottomBar = Add(lobbiesBox, new HBoxContainer());
    bottomBar.AddThemeConstantOverride("separation", 8);
    _joinButton = AddButton(bottomBar, "Join", () =>
      WithSelectedLobby(l => _network.JoinLobby(l.Id, (uint)_tribeButton.GetSelectedId(), (byte)_teamButton.GetSelectedId())));
    StyleButton(_joinButton, SKY_BG, SKY_BORDER);
    _leaveButton = AddButton(bottomBar, "Leave", () => WithSelectedLobby(l => _network.LeaveLobby(l.Id)));
    StyleButton(_leaveButton, CRIMSON_BG, CRIMSON_BORDER);
    _readyButton = Add(bottomBar, new CheckButton {
      Text = "Ready",
      FocusMode = FocusModeEnum.None,
      MouseDefaultCursorShape = CursorShape.PointingHand,
    });
    StyleCheckButton(_readyButton);
    _readyButton.Toggled += ready => WithSelectedLobby(l => {
      if (l[_network.PlayerId] != null) _network.SetReady(l.Id, ready);
    });
    _statusLabel = Add(bottomBar, new Label {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      VerticalAlignment = VerticalAlignment.Center,
    });
    _statusLabel.AddThemeFontSizeOverride("font_size", 13);
    _statusLabel.AddThemeColorOverride("font_color", TEXT_SLATE);

    // My Games + Active Games (Spectate) side-by-side
    var gamesRow = Add(root, new HBoxContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      SizeFlagsVertical = SizeFlags.ExpandFill,
    });
    gamesRow.AddThemeConstantOverride("separation", 12);

    var gamesCard = AddCard(gamesRow, out var gamesBox);
    gamesCard.SizeFlagsVertical = SizeFlags.ExpandFill;

    var gamesHeadingRow = Add(gamesBox, new HBoxContainer());
    var gamesHeading = Add(gamesHeadingRow, new Label {
      Text = "My Games",
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      HorizontalAlignment = HorizontalAlignment.Left,
    });
    gamesHeading.AddThemeFontSizeOverride("font_size", 19);
    gamesHeading.AddThemeColorOverride("font_color", TEXT_LIGHT);
    _clockLabel = Add(gamesHeadingRow, new Label {
      VerticalAlignment = VerticalAlignment.Center,
    });
    _clockLabel.AddThemeFontSizeOverride("font_size", 13);
    _clockLabel.AddThemeColorOverride("font_color", AMBER_BORDER);

    _gameList = AddList(gamesBox);
    _gameList.ItemActivated += index => {
      var id = _gameList.GetItemMetadata((int)index).AsUInt64();
      if (id != 0) OpenGame(id);
    };
    var gamesBar = Add(gamesBox, new HBoxContainer());
    gamesBar.AddThemeConstantOverride("separation", 6);
    _openButton = AddButton(gamesBar, "Open", () => WithSelectedGame(OpenGame));
    StyleButton(_openButton, SKY_BG, SKY_BORDER);
    _closeButton = AddButton(gamesBar, "Close", () => { if (_openGameId != 0) _network.CloseGame(_openGameId); });
    StyleButton(_closeButton, SLATE_BG, SLATE_BORDER);
    _resignButton = AddButton(gamesBar, "Resign", () => WithSelectedGame(PromptResign));
    StyleButton(_resignButton, CRIMSON_BG, CRIMSON_BORDER);
    _skipButton = AddButton(gamesBar, "Skip Turn", SkipOverdue, disabled: true);
    _skipButton.TooltipText = "Skip overdue turn";
    StyleButton(_skipButton, AMBER_BG, AMBER_BORDER);
    _kickButton = AddButton(gamesBar, "Kick", OnKickPressed, disabled: true);
    _kickButton.TooltipText = "Kick overdue player";
    StyleButton(_kickButton, CRIMSON_BG, CRIMSON_BORDER);
    _gameStatusLabel = Add(gamesBar, new Label {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      VerticalAlignment = VerticalAlignment.Center,
      ClipText = true,
    });
    _gameStatusLabel.AddThemeFontSizeOverride("font_size", 13);
    _gameStatusLabel.AddThemeColorOverride("font_color", TEXT_SLATE);

    var activeCard = AddCard(gamesRow, out var activeBox);
    activeCard.SizeFlagsVertical = SizeFlags.ExpandFill;

    var activeHeading = Add(activeBox, new Label {
      Text = "Active Games (Spectate)",
      HorizontalAlignment = HorizontalAlignment.Left,
    });
    activeHeading.AddThemeFontSizeOverride("font_size", 19);
    activeHeading.AddThemeColorOverride("font_color", TEXT_LIGHT);

    _activeGameList = AddList(activeBox);
    _activeGameList.CustomMinimumSize = new Vector2(0, 100);
    _activeGameList.ItemActivated += index => {
      var id = _activeGameList.GetItemMetadata((int)index).AsUInt64();
      if (id != 0) SpectateGame(id);
    };
    var activeBar = Add(activeBox, new HBoxContainer());
    activeBar.AddThemeConstantOverride("separation", 8);
    _spectateButton = AddButton(activeBar, "Spectate", () => WithSelectedActiveGame(SpectateGame), disabled: true);
    StyleButton(_spectateButton, SKY_BG, SKY_BORDER);
    _activeGamesStatusLabel = Add(activeBar, new Label {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      VerticalAlignment = VerticalAlignment.Center,
      ClipText = true,
    });
    _activeGamesStatusLabel.AddThemeFontSizeOverride("font_size", 13);
    _activeGamesStatusLabel.AddThemeColorOverride("font_color", TEXT_SLATE);

    // Compact Lobby Chat card (GameId == 0)
    var chatCard = Add(root, new PanelContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      SizeFlagsVertical = SizeFlags.ShrinkEnd,
    });
    var chatCardStyle = MakeBox(CARD_BG, BORDER_SLATE, cornerRadius: 14, borderWidth: 1, padX: 16, padY: 10);
    chatCardStyle.ShadowColor = new Color(0f, 0f, 0f, 0.36f);
    chatCardStyle.ShadowSize = 12;
    chatCard.AddThemeStyleboxOverride("panel", chatCardStyle);

    var chatBox = Add(chatCard, new VBoxContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
    });
    chatBox.AddThemeConstantOverride("separation", 6);

    var chatLogPanel = Add(chatBox, new PanelContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
    });
    chatLogPanel.AddThemeStyleboxOverride("panel", MakeBox(INPUT_BG, BORDER_SLATE, cornerRadius: 8, borderWidth: 1, padX: 8, padY: 4));

    _chatScroll = Add(chatLogPanel, new ScrollContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      CustomMinimumSize = new Vector2(0, 62),
      HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
    });
    _chatList = Add(_chatScroll, new VBoxContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
    });
    _chatList.AddThemeConstantOverride("separation", 2);

    var chatInputRow = Add(chatBox, new HBoxContainer());
    chatInputRow.AddThemeConstantOverride("separation", 8);
    AddFieldLabel(chatInputRow, "Lobby Chat:");
    _chatInput = Add(chatInputRow, new LineEdit {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      PlaceholderText = "Say hello to players in the lobby...",
      MaxLength = 200,
    });
    StyleLineEdit(_chatInput);
    _chatInput.TextSubmitted += _ => SubmitChat();
    var sendButton = AddButton(chatInputRow, "Send", SubmitChat);
    StyleButton(sendButton, SKY_BG, SKY_BORDER);

    _kickDialog = AddDialog("Kick overdue player", "Kick", OnKickConfirmed, "Eliminate the player whose turn is overdue?");
    _resignDialog = AddDialog("Resign", "Resign", () => { if (_resignGameId != 0) _network.ResignGame(_resignGameId); });
  }

  private static T Add<T>(Node parent, T node) where T : Node {
    parent.AddChild(node);
    return node;
  }
  private static PanelContainer AddCard(Node parent, out VBoxContainer content) {
    var card = Add(parent, new PanelContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
    });
    var style = MakeBox(CARD_BG, BORDER_SLATE, cornerRadius: 14, borderWidth: 1, padX: 16, padY: 10);
    style.ShadowColor = new Color(0f, 0f, 0f, 0.42f);
    style.ShadowSize = 16;
    card.AddThemeStyleboxOverride("panel", style);
    content = Add(card, new VBoxContainer {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      SizeFlagsVertical = SizeFlags.ExpandFill,
    });
    content.AddThemeConstantOverride("separation", 8);
    return card;
  }
  private static void AddFieldLabel(Node parent, string text) {
    var label = Add(parent, new Label {
      Text = text,
      VerticalAlignment = VerticalAlignment.Center,
    });
    label.AddThemeFontSizeOverride("font_size", 13);
    label.AddThemeColorOverride("font_color", TEXT_SLATE);
  }
  private static Button AddButton(Node parent, string text, Action onPressed, bool disabled = false) {
    var button = Add(parent, new Button {
      Text = text,
      Disabled = disabled,
      FocusMode = FocusModeEnum.None,
      MouseDefaultCursorShape = CursorShape.PointingHand,
    });
    button.Pressed += onPressed;
    return button;
  }
  private ItemList AddList(Node parent) {
    var list = Add(parent, new ItemList {
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      SizeFlagsVertical = SizeFlags.ExpandFill,
      CustomMinimumSize = new Vector2(0, 100),
      FocusMode = FocusModeEnum.None,
    });
    list.AddThemeStyleboxOverride("panel", MakeBox(INPUT_BG, BORDER_SLATE, cornerRadius: 8, borderWidth: 1, padX: 8, padY: 6));
    list.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
    list.AddThemeStyleboxOverride("selected", MakeBox(new Color(14f / 255f, 116f / 255f, 144f / 255f, 0.55f), SKY_BORDER, cornerRadius: 6, borderWidth: 1, padX: 6, padY: 3));
    list.AddThemeStyleboxOverride("selected_focus", MakeBox(new Color(14f / 255f, 116f / 255f, 144f / 255f, 0.65f), SKY_BORDER, cornerRadius: 6, borderWidth: 1, padX: 6, padY: 3));
    list.AddThemeStyleboxOverride("hovered", MakeBox(new Color(30f / 255f, 41f / 255f, 59f / 255f, 0.70f), new Color(71f / 255f, 85f / 255f, 105f / 255f, 0.50f), cornerRadius: 6, borderWidth: 1, padX: 6, padY: 3));
    list.AddThemeColorOverride("font_color", TEXT_LIGHT);
    list.AddThemeColorOverride("font_selected_color", Colors.White);
    list.AddThemeColorOverride("font_hovered_color", Colors.White);
    list.AddThemeColorOverride("guide_color", new Color(51f / 255f, 65f / 255f, 85f / 255f, 0.35f));
    list.AddThemeConstantOverride("v_separation", 4);
    list.AddThemeFontSizeOverride("font_size", 14);
    list.ItemSelected += _ => UpdateButtons();
    return list;
  }
  private ConfirmationDialog AddDialog(string title, string okText, Action onConfirmed, string? text = null) {
    var dialog = Add(this, new ConfirmationDialog { Title = title, OkButtonText = okText });
    if (text != null) dialog.DialogText = text;
    dialog.Confirmed += onConfirmed;
    return dialog;
  }

  private static void StyleButton(Button button, Color bg, Color border) {
    button.AddThemeFontSizeOverride("font_size", 13);
    button.AddThemeColorOverride("font_color", TEXT_LIGHT);
    button.AddThemeColorOverride("font_hover_color", Colors.White);
    button.AddThemeColorOverride("font_pressed_color", Colors.White);
    button.AddThemeColorOverride("font_disabled_color", TEXT_MUTED);
    button.AddThemeStyleboxOverride("normal", MakeBox(bg, border, cornerRadius: 8, borderWidth: 1, padX: 14, padY: 6));
    button.AddThemeStyleboxOverride("hover", MakeBox(bg.Lightened(0.14f), border.Lightened(0.18f), cornerRadius: 8, borderWidth: 1, padX: 14, padY: 6));
    button.AddThemeStyleboxOverride("pressed", MakeBox(bg.Darkened(0.14f), border, cornerRadius: 8, borderWidth: 1, padX: 14, padY: 6));
    button.AddThemeStyleboxOverride("disabled", MakeBox(bg.Darkened(0.40f), BORDER_SLATE.Darkened(0.25f), cornerRadius: 8, borderWidth: 1, padX: 14, padY: 6));
    button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
  }

  private static void StyleOptionButton(OptionButton button) {
    button.FocusMode = FocusModeEnum.None;
    button.MouseDefaultCursorShape = CursorShape.PointingHand;
    button.AddThemeFontSizeOverride("font_size", 13);
    button.AddThemeColorOverride("font_color", TEXT_LIGHT);
    button.AddThemeColorOverride("font_hover_color", Colors.White);
    button.AddThemeColorOverride("font_pressed_color", Colors.White);
    button.AddThemeColorOverride("font_disabled_color", TEXT_MUTED);
    button.AddThemeStyleboxOverride("normal", MakeBox(INPUT_BG, BORDER_SLATE, cornerRadius: 7, borderWidth: 1, padX: 10, padY: 5));
    button.AddThemeStyleboxOverride("hover", MakeBox(SLATE_BG, SKY_BORDER.Darkened(0.15f), cornerRadius: 7, borderWidth: 1, padX: 10, padY: 5));
    button.AddThemeStyleboxOverride("pressed", MakeBox(SLATE_BG, SKY_BORDER, cornerRadius: 7, borderWidth: 1, padX: 10, padY: 5));
    button.AddThemeStyleboxOverride("disabled", MakeBox(INPUT_BG.Darkened(0.2f), BORDER_SLATE.Darkened(0.3f), cornerRadius: 7, borderWidth: 1, padX: 10, padY: 5));
    button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());

    var popup = button.GetPopup();
    popup.AddThemeStyleboxOverride("panel", MakeBox(INPUT_BG, BORDER_SLATE, cornerRadius: 8, borderWidth: 1, padX: 6, padY: 6));
    popup.AddThemeStyleboxOverride("hover", MakeBox(SLATE_BG, SKY_BORDER, cornerRadius: 6, borderWidth: 1, padX: 8, padY: 4));
    popup.AddThemeColorOverride("font_color", TEXT_LIGHT);
    popup.AddThemeColorOverride("font_hover_color", Colors.White);
    popup.AddThemeFontSizeOverride("font_size", 13);
  }

  private static void StyleSpinBox(SpinBox spinBox) {
    var lineEdit = spinBox.GetLineEdit();
    StyleLineEdit(lineEdit);
  }

  private static void StyleLineEdit(LineEdit lineEdit) {
    lineEdit.AddThemeFontSizeOverride("font_size", 13);
    lineEdit.AddThemeColorOverride("font_color", TEXT_LIGHT);
    lineEdit.AddThemeColorOverride("font_placeholder_color", TEXT_MUTED);
    lineEdit.AddThemeColorOverride("caret_color", SKY_BORDER);
    lineEdit.AddThemeStyleboxOverride("normal", MakeBox(INPUT_BG, BORDER_SLATE, cornerRadius: 7, borderWidth: 1, padX: 8, padY: 5));
    lineEdit.AddThemeStyleboxOverride("focus", MakeBox(INPUT_BG, SKY_BORDER, cornerRadius: 7, borderWidth: 2, padX: 8, padY: 5));
  }

  private static void StyleCheckButton(CheckButton button) {
    button.AddThemeFontSizeOverride("font_size", 13);
    button.AddThemeColorOverride("font_color", TEXT_LIGHT);
    button.AddThemeColorOverride("font_hover_color", Colors.White);
    button.AddThemeColorOverride("font_pressed_color", EMERALD_BORDER);
    button.AddThemeColorOverride("font_disabled_color", TEXT_MUTED);
    button.AddThemeStyleboxOverride("normal", MakeBox(SLATE_BG, SLATE_BORDER, cornerRadius: 8, borderWidth: 1, padX: 10, padY: 5));
    button.AddThemeStyleboxOverride("hover", MakeBox(SLATE_BG.Lightened(0.10f), SLATE_BORDER.Lightened(0.15f), cornerRadius: 8, borderWidth: 1, padX: 10, padY: 5));
    button.AddThemeStyleboxOverride("pressed", MakeBox(new Color(6f / 255f, 78f / 255f, 59f / 255f, 0.85f), EMERALD_BORDER, cornerRadius: 8, borderWidth: 1, padX: 10, padY: 5));
    button.AddThemeStyleboxOverride("disabled", MakeBox(SLATE_BG.Darkened(0.35f), BORDER_SLATE.Darkened(0.25f), cornerRadius: 8, borderWidth: 1, padX: 10, padY: 5));
    button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
  }

  private static void StyleCheckBox(CheckBox box) {
    box.AddThemeFontSizeOverride("font_size", 13);
    box.AddThemeColorOverride("font_color", TEXT_SLATE);
    box.AddThemeColorOverride("font_hover_color", Colors.White);
    box.AddThemeColorOverride("font_pressed_color", TEXT_LIGHT);
    box.AddThemeColorOverride("font_hover_pressed_color", Colors.White);
    box.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
  }

  private static StyleBoxFlat MakeBox(Color bg, Color border, int cornerRadius, int borderWidth, float padX, float padY) {
    var style = new StyleBoxFlat {
      BgColor = bg,
      BorderColor = border,
      ContentMarginLeft = padX,
      ContentMarginRight = padX,
      ContentMarginTop = padY,
      ContentMarginBottom = padY,
    };
    style.SetCornerRadiusAll(cornerRadius);
    style.SetBorderWidthAll(borderWidth);
    return style;
  }

  private void UpdateTribePreview() {
    if (_tribeButton.ItemCount == 0) {
      _tribePreviewPanel.Visible = false;
      return;
    }
    _tribePreviewPanel.Visible = true;
    var selectedId = _tribeButton.GetSelectedId();
    var tribe = Enum.IsDefined((TribeType)selectedId) ? (TribeType)selectedId : TribeType.Imperius;
    var biomeColor = TechCatalog.BiomeGroundColor(tribe);
    _tribePreviewDot.Color = biomeColor;
    _tribePreviewLabel.Text = TechCatalog.TribeSummary(tribe);
    _tribePreviewPanel.AddThemeStyleboxOverride("panel", MakeBox(
      INPUT_BG,
      new Color(biomeColor.R, biomeColor.G, biomeColor.B, 0.45f),
      cornerRadius: 8,
      borderWidth: 1,
      padX: 12,
      padY: 4));
  }

  private static void SelectById(OptionButton button, int id) {
    var index = button.GetItemIndex(id);
    if (index >= 0) button.Select(index);
  }
  private uint SelectedWorldSize() =>
    _worldSizeButton.ItemCount > 0 ? (uint)_worldSizeButton.GetSelectedId() : DEFAULT_WORLD_SIZE;
  private int SelectedSeed() =>
    int.TryParse(_seedInput.Text.Trim(), out var parsedSeed) ? parsedSeed : 0;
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
    if (ok) {
      ResetGameView("");
      _network.RequestActiveGames();
    }
    else if (!_network.AuthenticationRetryable) {
      GetTree().ChangeSceneToFile("res://src/Game.tscn");
    }
  }
  private void OnNetworkDisconnected() {
    _readyButton.SetPressedNoSignal(false);
    _activeGames.Clear();
    RefreshActiveGameList();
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
    _lastClockSecond = long.MinValue;
    _lastClockOverdue = false;
    _lastClockPlayerId = 0;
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
  private static string FormatLobbyPlayer(LobbyPlayerData p) =>
    p.TeamId > 0
      ? $"{p.Name} [T{p.TeamId}] ({TribeName(p.Tribe)})"
      : $"{p.Name} ({TribeName(p.Tribe)})";
  private string FormatLobby(LobbyData l) {
    var mode = l.TimerMode == TIMER_LIVE ? "live" : "24h";
    var tags = new List<string>();
    if (l.MapSeed != 0) tags.Add($"Seed {l.MapSeed}");
    if (l.TribeDraftMode == 1) tags.Add("Unique");
    else if (l.TribeDraftMode == 2) tags.Add("Mirror");
    if (!l.FogEnabled) tags.Add("No Fog");
    if (l.AllowSpectators) tags.Add(l.SpectatorDelay ? "Spec 2T" : "Spec");
    var ruleTags = tags.Count == 0 ? "" : $", {string.Join(", ", tags)}";
    var players = l.Players.Count == 0
      ? ""
      : $" — [{string.Join(", ", l.Players.Select(FormatLobbyPlayer))}]";
    var flags = (l.Starting ? " (starting)" : "") + (l[_network.PlayerId] != null ? " (joined)" : "");
    return $"Lobby {l.Id} — {l.PlayersCount}/{l.MaxPlayers} players ({l.ReadyCount} ready), {MapTypeName(l.MapType)} {l.WorldSize}×{l.WorldSize}, {GameModeName(l.GameMode)}, {mode}{ruleTags}{players}{flags}";
  }
  private static string FormatActiveGame(ActiveGameInfo g) {
    var extras = (g.FogEnabled ? "" : " (No Fog)") + (g.SpectatorDelayed ? " (2T Delay)" : "");
    return $"Game {g.GameId} — Turn {g.Turn}, {MapTypeName(g.MapType)} {g.WorldSize}×{g.WorldSize}, {GameModeName(g.GameMode)}, {g.AliveCount}/{g.PlayerCount} alive{extras}";
  }
  private void RefreshList() => PopulateList(
    _lobbyList, _network.Lobbies.OrderBy(l => l.Id), SelectedLobby()?.Id ?? 0, l => l.Id, FormatLobby);
  private void RefreshGameList() => PopulateList(
    _gameList, _network.MyGames.OrderBy(id => id), SelectedId(_gameList), id => id,
    id => id == _openGameId ? $"Game {id} (open)" : $"Game {id}");
  private void RefreshActiveGameList() {
    PopulateList(_activeGameList, _activeGames.OrderBy(g => g.GameId), SelectedId(_activeGameList), g => g.GameId, FormatActiveGame);
    _activeGamesStatusLabel.Text = _activeGames.Count == 0 ? "No active games" : $"{_activeGames.Count} available";
  }

  private static ulong SelectedId(ItemList list) =>
    list.GetSelectedItems() is { Length: > 0 } selected ? list.GetItemMetadata(selected[0]).AsUInt64() : 0;
  private LobbyData? SelectedLobby() =>
    SelectedId(_lobbyList) is var id && id != 0 ? _network.Lobbies.FirstOrDefault(l => l.Id == id) : null;
  private void WithSelectedLobby(Action<LobbyData> action) { if (SelectedLobby() is { } lobby) action(lobby); }
  private void WithSelectedGame(Action<ulong> action) { if (SelectedId(_gameList) is var id && id != 0) action(id); }
  private void WithSelectedActiveGame(Action<ulong> action) { if (SelectedId(_activeGameList) is var id && id != 0) action(id); }

  private void UpdateButtons() {
    var lobby = SelectedLobby();
    var member = lobby?[_network.PlayerId];
    if (member != null) {
      _syncingTeam = true;
      SelectById(_teamButton, member.TeamId);
      _syncingTeam = false;
    }
    _createButton.Disabled = !_network.Authenticated || _tribeButton.ItemCount == 0;
    _joinButton.Disabled = lobby == null || member != null;
    _leaveButton.Disabled = _readyButton.Disabled = member == null;
    _readyButton.SetPressedNoSignal(member?.Ready ?? false);
    var gameId = SelectedId(_gameList);
    _openButton.Disabled = gameId == 0 || gameId == _openGameId;
    _closeButton.Disabled = _openGameId == 0;
    _resignButton.Disabled = gameId == 0;
    _spectateButton.Disabled = SelectedId(_activeGameList) == 0;
  }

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
  private void OnSetTeamResponded(SetTeamResponsePacket packet) {
    if (packet.Result != LobbyActionResult.Ok) _statusLabel.Text = $"Error: {packet.Result}";
    else _statusLabel.Text = $"Updated team in lobby {packet.LobbyId}";
    UpdateButtons();
  }
  private void OnActiveGamesReceived(ActiveGamesPacket packet) {
    _activeGames.Clear();
    _activeGames.AddRange(packet.Games);
    RefreshActiveGameList();
    UpdateButtons();
  }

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
    RefreshGameList();
    UpdateButtons();
  }

  private void SubmitChat() {
    var trimmed = _chatInput.Text.Trim();
    if (trimmed.Length == 0 || !_network.Authenticated) return;
    _network.SendChatMessage(0, trimmed);
    _chatInput.Text = "";
  }

  private void OnChatMessage(ChatMessagePacket packet) {
    if (packet.GameId != 0) return;
    var sender = string.IsNullOrWhiteSpace(packet.SenderName) ? $"Player {packet.SenderId}" : packet.SenderName;
    var senderColor = packet.SenderId == _network.PlayerId
      ? SKY_BORDER
      : CHAT_SENDER_COLORS[packet.SenderId % (uint)CHAT_SENDER_COLORS.Length];

    var row = Add(_chatList, new RichTextLabel {
      BbcodeEnabled = false,
      FitContent = true,
      ScrollActive = false,
      SelectionEnabled = true,
      SizeFlagsHorizontal = SizeFlags.ExpandFill,
      MouseFilter = MouseFilterEnum.Pass,
    });
    row.AddThemeFontSizeOverride("normal_font_size", 13);
    row.AddThemeColorOverride("default_color", TEXT_LIGHT);
    row.PushColor(senderColor);
    row.AddText($"{sender}: ");
    row.Pop();
    row.AddText(packet.Text);

    while (_chatList.GetChildCount() > MAX_CHAT_MESSAGES) {
      var oldest = _chatList.GetChild(0);
      _chatList.RemoveChild(oldest);
      oldest.QueueFree();
    }
    Callable.From(ScrollChatToBottom).CallDeferred();
  }

  private void ScrollChatToBottom() {
    if (!IsInstanceValid(_chatScroll)) return;
    var bar = _chatScroll.GetVScrollBar();
    if (bar != null) bar.Value = bar.MaxValue;
  }
}
