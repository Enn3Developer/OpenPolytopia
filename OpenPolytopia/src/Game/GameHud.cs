namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Polished in-game HUD overlay with top status bar, scoreboard, contextual tile actions, toasts, tech tree, and game-over modal.</summary>
public partial class GameHud : CanvasLayer {
  private const float TOAST_HOLD_SECONDS = 2.4f;
  private const float TOAST_HOLD_QUEUED_SECONDS = 1.4f;
  private const float TOAST_FADE_IN_SECONDS = 0.16f;
  private const float TOAST_FADE_OUT_SECONDS = 0.44f;
  private const int MAX_QUEUED_TOASTS = 5;
  private const int MAX_ACTIVITY_ITEMS = 5;

  private readonly Queue<(string Message, Color Accent)> _toastQueue = new();
  private readonly List<(string Message, Color Accent)> _activityLog = [];

  private bool _built;
  private bool _toastActive;
  private ClientGameState? _lastState;
  private string _lastActionsFingerprint = "";
  private string _lastBadgesFingerprint = "";
  private Tween? _toastTween;

  // Top bar
  private ColorRect _myColorDot = null!;
  private Label _myNameLabel = null!;
  private Label _starsLabel = null!;
  private Label _scoreLabel = null!;
  private Label _citiesLabel = null!;
  private PanelContainer _turnBadge = null!;
  private Label _turnLabel = null!;
  private Label _clockLabel = null!;
  private Button _skipButton = null!;
  private Button _kickButton = null!;
  private Button _playersToggle = null!;
  private Button _logToggle = null!;

  // Scoreboard
  private PanelContainer _scoreboardPanel = null!;
  private ScrollContainer _scoreboardScroll = null!;
  private VBoxContainer _scoreboardList = null!;

  // Activity log
  private PanelContainer _activityPanel = null!;
  private VBoxContainer _activityList = null!;

  // Toast
  private PanelContainer _toastPanel = null!;
  private ColorRect _toastAccent = null!;
  private Label _toastLabel = null!;

  // Bottom bar
  private HBoxContainer _tileBadgesRow = null!;
  private Label _tileInfoLabel = null!;
  private Label _combatPreviewLabel = null!;
  private ScrollContainer _actionsScroll = null!;
  private HBoxContainer _actionsRow = null!;
  private Button _nextUnitButton = null!;
  private Button _endTurnButton = null!;

  // Modals & dialogs
  private TechTreeOverlay _techTree = null!;
  private Control _gameOverOverlay = null!;
  private Label _gameOverTitle = null!;
  private Label _gameOverSubtitle = null!;
  private VBoxContainer _gameOverLeaderboard = null!;
  private ConfirmationDialog _resignDialog = null!;
  private ConfirmationDialog _kickDialog = null!;

  public bool IsModalOpen => _built && (_techTree.Visible || _gameOverOverlay.Visible);

  public event Action? OnEndTurnPressed;
  public event Action? OnNextUnitPressed;
  public event Action? OnBackToLobbyPressed;
  public event Action? OnResignConfirmed;
  public event Action? OnSkipOverduePressed;
  public event Action? OnKickOverdueConfirmed;
  public event Action<Vector2I>? OnCapturePressed;
  public event Action<Vector2I, BuildingType>? OnBuildPressed;
  public event Action<Vector2I, TroopType>? OnTrainPressed;
  public event Action<string>? OnResearchPressed;
  public event Action? OnFocusCapitalPressed;

  public override void _Ready() {
    EnsureBuilt();
  }

  public void RefreshState(
    ClientGameState state,
    Vector2I? selectedTile,
    Vector2I? hoveredTile = null,
    AttackTargetInfo? hoveredAttack = null,
    HashSet<Vector2I>? reachableTiles = null) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureBuilt();
    _lastState = state;

    RefreshTopBar(state);
    RefreshScoreboard(state);
    RefreshBottomBar(state, selectedTile, hoveredTile, hoveredAttack, reachableTiles);

    if (_techTree.Visible)
      _techTree.Refresh(state);
  }

  public void UpdateClock(uint timerMode, uint clockPlayerId, long remainingMs, bool hasClock, bool canResolveOverdue) {
    EnsureBuilt();

    _skipButton.Visible = canResolveOverdue;
    _kickButton.Visible = canResolveOverdue;

    if (!hasClock) {
      _clockLabel.Visible = false;
      return;
    }

    _clockLabel.Visible = true;
    if (remainingMs <= 0) {
      _clockLabel.Text = "Overdue";
      _clockLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.38f, 0.38f));
      return;
    }

    var span = TimeSpan.FromMilliseconds(remainingMs);
    _clockLabel.Text = span.TotalHours >= 1.0
      ? $"{(int)span.TotalHours:D2}:{span.Minutes:D2}:{span.Seconds:D2}"
      : $"{span.Minutes:D2}:{span.Seconds:D2}";

    var isUrgent = timerMode == 0 && remainingMs < 30_000;
    var color = isUrgent
      ? new Color(0.98f, 0.44f, 0.36f)
      : clockPlayerId != 0 && _lastState?.MyPlayerId == clockPlayerId
        ? new Color(0.76f, 0.96f, 0.84f)
        : new Color(0.84f, 0.88f, 0.95f);
    _clockLabel.AddThemeColorOverride("font_color", color);
  }

  public void ShowToast(string message, Color? accent = null) {
    EnsureBuilt();

    var color = accent ?? new Color(0.32f, 0.72f, 0.98f);
    if (_toastQueue.Count >= MAX_QUEUED_TOASTS)
      _toastQueue.Dequeue();

    _toastQueue.Enqueue((message, color));
    if (!_toastActive)
      PlayNextToast();
  }

  private void PlayNextToast() {
    if (_toastQueue.Count == 0) {
      _toastActive = false;
      _toastPanel.Visible = false;
      return;
    }

    var (message, color) = _toastQueue.Dequeue();
    _toastActive = true;
    _toastTween?.Kill();
    _toastLabel.Text = message;
    _toastAccent.Color = color;
    _toastPanel.Visible = true;
    _toastPanel.Modulate = new Color(1f, 1f, 1f, 0f);

    var holdSeconds = _toastQueue.Count > 0 ? TOAST_HOLD_QUEUED_SECONDS : TOAST_HOLD_SECONDS;
    _toastTween = CreateTween();
    _toastTween.TweenProperty(_toastPanel, "modulate:a", 1f, TOAST_FADE_IN_SECONDS)
      .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    _toastTween.TweenInterval(holdSeconds);
    _toastTween.TweenProperty(_toastPanel, "modulate:a", 0f, TOAST_FADE_OUT_SECONDS)
      .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    _toastTween.TweenCallback(Callable.From(PlayNextToast));
  }

  public void AddActivity(string message, Color? accent = null) {
    EnsureBuilt();
    _activityLog.Add((message, accent ?? new Color(0.38f, 0.74f, 0.98f)));
    while (_activityLog.Count > MAX_ACTIVITY_ITEMS)
      _activityLog.RemoveAt(0);
    RefreshActivityLog();
  }

  public void ShowGameOver(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureBuilt();
    _lastState = state;
    _techTree.Close();

    var winner = state.GetPlayer(state.Winner);
    var iWon = state.Winner != 0 && state.Winner == state.MyPlayerId;

    if (iWon) {
      _gameOverTitle.Text = "VICTORY!";
      _gameOverTitle.AddThemeColorOverride("font_color", new Color(0.99f, 0.84f, 0.30f));
      _gameOverSubtitle.Text = $"Congratulations, {PlayerDisplayName(winner)}! You conquered the square.";
    } else if (state.Winner == 0) {
      _gameOverTitle.Text = "GAME OVER";
      _gameOverTitle.AddThemeColorOverride("font_color", new Color(0.84f, 0.88f, 0.96f));
      _gameOverSubtitle.Text = "The match has ended.";
    } else {
      _gameOverTitle.Text = "DEFEAT";
      _gameOverTitle.AddThemeColorOverride("font_color", new Color(0.98f, 0.44f, 0.44f));
      _gameOverSubtitle.Text = $"{PlayerDisplayName(winner)} wins the match!";
    }

    ClearChildren(_gameOverLeaderboard);
    var ranked = SortedPlayers(state);
    for (var i = 0; i < ranked.Count; i++) {
      var p = ranked[i];
      var isWinner = state.Winner != 0 && p.PlayerId == state.Winner;
      var isMe = p.PlayerId == state.MyPlayerId;
      _gameOverLeaderboard.AddChild(BuildLeaderboardRow(i + 1, p, isWinner, isMe));
    }

    _gameOverOverlay.Visible = true;
  }

  public void ToggleTechTree(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureBuilt();
    _lastState = state;
    if (_techTree.Visible) _techTree.Close();
    else _techTree.Open(state);
  }

  private void EnsureBuilt() {
    if (_built) return;
    _built = true;
    Layer = 10;

    BuildTopBar();
    BuildScoreboard();
    BuildActivityLog();
    BuildToast();
    BuildBottomBar();
    BuildTechTree();
    BuildGameOverOverlay();
    BuildDialogs();
  }

  private void BuildTopBar() {
    var topBar = new PanelContainer {
      MouseFilter = Control.MouseFilterEnum.Stop,
    };
    topBar.SetAnchorsPreset(Control.LayoutPreset.TopWide);
    topBar.OffsetBottom = 50;
    var barStyle = MakeBox(new Color(0.05f, 0.07f, 0.12f, 0.90f), new Color(0.22f, 0.30f, 0.44f, 0.65f), 0, 0, 14, 7);
    barStyle.BorderWidthBottom = 1;
    topBar.AddThemeStyleboxOverride("panel", barStyle);
    AddChild(topBar);

    var row = new HBoxContainer {
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    row.AddThemeConstantOverride("separation", 10);
    topBar.AddChild(row);

    // Left: Player info, stars, score, cities
    var left = new HBoxContainer {
      MouseFilter = Control.MouseFilterEnum.Ignore,
      SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
    };
    left.AddThemeConstantOverride("separation", 8);
    row.AddChild(left);

    var colorFrame = new PanelContainer {
      CustomMinimumSize = new Vector2(14, 14),
      SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    colorFrame.AddThemeStyleboxOverride("panel", MakeBox(Colors.Transparent, new Color(1, 1, 1, 0.45f), 4, 1, 0, 0));
    _myColorDot = new ColorRect {
      CustomMinimumSize = new Vector2(12, 12),
      Color = TechCatalog.PlayerColor(0),
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    colorFrame.AddChild(_myColorDot);
    left.AddChild(colorFrame);

    _myNameLabel = MakeHudLabel("—", 13, new Color(0.95f, 0.97f, 1.0f));
    left.AddChild(_myNameLabel);

    left.AddChild(MakeVerticalSep());

    _starsLabel = MakeHudLabel("★ 0 (+0)", 13, new Color(0.99f, 0.82f, 0.30f));
    left.AddChild(_starsLabel);

    _scoreLabel = MakeHudLabel("Score: 0", 13, new Color(0.82f, 0.88f, 0.98f));
    left.AddChild(_scoreLabel);

    _citiesLabel = MakeHudLabel("Cities: 0", 13, new Color(0.76f, 0.86f, 0.96f));
    left.AddChild(_citiesLabel);

    row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });

    // Center: Turn badge + countdown clock
    var center = new HBoxContainer {
      MouseFilter = Control.MouseFilterEnum.Ignore,
      SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
    };
    center.AddThemeConstantOverride("separation", 8);
    row.AddChild(center);

    _turnBadge = new PanelContainer {
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    _turnBadge.AddThemeStyleboxOverride("panel", MakeBox(
      new Color(0.10f, 0.16f, 0.26f, 0.94f),
      new Color(0.32f, 0.44f, 0.62f, 0.70f),
      14, 1, 12, 4));
    _turnLabel = MakeHudLabel("Turn 1", 13, new Color(0.95f, 0.97f, 1.0f));
    _turnBadge.AddChild(_turnLabel);
    center.AddChild(_turnBadge);

    _clockLabel = MakeHudLabel("", 13, new Color(0.84f, 0.88f, 0.95f));
    _clockLabel.Visible = false;
    center.AddChild(_clockLabel);

    row.AddChild(new Control { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore });

    // Right: Action buttons
    var right = new HBoxContainer {
      MouseFilter = Control.MouseFilterEnum.Ignore,
      SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
    };
    right.AddThemeConstantOverride("separation", 5);
    row.AddChild(right);

    _skipButton = MakeTopButton("Skip", new Color(0.46f, 0.30f, 0.10f, 0.92f), new Color(0.86f, 0.60f, 0.22f, 0.80f));
    _skipButton.TooltipText = "Skip the overdue player's turn";
    _skipButton.Visible = false;
    _skipButton.Pressed += () => OnSkipOverduePressed?.Invoke();
    right.AddChild(_skipButton);

    _kickButton = MakeTopButton("Kick", new Color(0.46f, 0.14f, 0.16f, 0.92f), new Color(0.86f, 0.32f, 0.32f, 0.80f));
    _kickButton.TooltipText = "Kick the overdue player from this game";
    _kickButton.Visible = false;
    _kickButton.Pressed += () => _kickDialog.PopupCentered();
    right.AddChild(_kickButton);

    var capitalBtn = MakeTopButton("Capital", new Color(0.11f, 0.16f, 0.26f, 0.92f), new Color(0.30f, 0.42f, 0.60f, 0.72f));
    capitalBtn.TooltipText = "Center camera on your capital";
    capitalBtn.Pressed += () => OnFocusCapitalPressed?.Invoke();
    right.AddChild(capitalBtn);

    var techBtn = MakeTopButton("Tech Tree", new Color(0.13f, 0.24f, 0.40f, 0.95f), new Color(0.34f, 0.64f, 0.94f, 0.85f));
    techBtn.TooltipText = "Open Technology Tree";
    techBtn.Pressed += () => {
      if (_lastState != null) ToggleTechTree(_lastState);
    };
    right.AddChild(techBtn);

    _playersToggle = MakeTopButton("Players", new Color(0.11f, 0.16f, 0.26f, 0.92f), new Color(0.30f, 0.42f, 0.60f, 0.72f));
    _playersToggle.ToggleMode = true;
    _playersToggle.TooltipText = "Toggle scoreboard";
    _playersToggle.Toggled += pressed => _scoreboardPanel.Visible = pressed;
    right.AddChild(_playersToggle);

    _logToggle = MakeTopButton("Log", new Color(0.11f, 0.16f, 0.26f, 0.92f), new Color(0.30f, 0.42f, 0.60f, 0.72f));
    _logToggle.ToggleMode = true;
    _logToggle.TooltipText = "Toggle recent match activity log";
    _logToggle.Toggled += pressed => _activityPanel.Visible = pressed;
    right.AddChild(_logToggle);

    var lobbyBtn = MakeTopButton("Lobby", new Color(0.11f, 0.16f, 0.26f, 0.92f), new Color(0.30f, 0.42f, 0.60f, 0.72f));
    lobbyBtn.TooltipText = "Return to lobby without resigning";
    lobbyBtn.Pressed += () => OnBackToLobbyPressed?.Invoke();
    right.AddChild(lobbyBtn);

    var resignBtn = MakeTopButton("Resign", new Color(0.28f, 0.11f, 0.14f, 0.92f), new Color(0.74f, 0.28f, 0.32f, 0.75f));
    resignBtn.TooltipText = "Forfeit this match";
    resignBtn.Pressed += () => _resignDialog.PopupCentered();
    right.AddChild(resignBtn);
  }

  private void BuildScoreboard() {
    _scoreboardPanel = new PanelContainer {
      Visible = false,
      MouseFilter = Control.MouseFilterEnum.Stop,
      CustomMinimumSize = new Vector2(276, 0),
    };
    _scoreboardPanel.SetAnchorsPreset(Control.LayoutPreset.TopRight);
    _scoreboardPanel.OffsetLeft = -290;
    _scoreboardPanel.OffsetRight = -14;
    _scoreboardPanel.OffsetTop = 58;
    _scoreboardPanel.OffsetBottom = 58;
    var style = MakeBox(new Color(0.06f, 0.09f, 0.15f, 0.94f), new Color(0.26f, 0.36f, 0.52f, 0.80f), 10, 1, 12, 10);
    style.ShadowColor = new Color(0f, 0f, 0f, 0.40f);
    style.ShadowSize = 10;
    _scoreboardPanel.AddThemeStyleboxOverride("panel", style);
    AddChild(_scoreboardPanel);

    var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    box.AddThemeConstantOverride("separation", 6);
    _scoreboardPanel.AddChild(box);

    var header = MakeHudLabel("Scoreboard", 13, new Color(0.86f, 0.92f, 1.0f));
    box.AddChild(header);

    box.AddChild(new ColorRect {
      Color = new Color(0.24f, 0.32f, 0.46f, 0.55f),
      CustomMinimumSize = new Vector2(0, 1),
      MouseFilter = Control.MouseFilterEnum.Ignore,
    });

    _scoreboardScroll = new ScrollContainer {
      HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
      VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
      MouseFilter = Control.MouseFilterEnum.Pass,
    };
    box.AddChild(_scoreboardScroll);

    _scoreboardList = new VBoxContainer {
      SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    _scoreboardList.AddThemeConstantOverride("separation", 4);
    _scoreboardScroll.AddChild(_scoreboardList);
  }

  private void BuildActivityLog() {
    _activityPanel = new PanelContainer {
      Visible = false,
      MouseFilter = Control.MouseFilterEnum.Stop,
      CustomMinimumSize = new Vector2(310, 0),
    };
    _activityPanel.SetAnchorsPreset(Control.LayoutPreset.TopLeft);
    _activityPanel.OffsetLeft = 14;
    _activityPanel.OffsetRight = 324;
    _activityPanel.OffsetTop = 58;
    _activityPanel.OffsetBottom = 58;
    var style = MakeBox(new Color(0.06f, 0.09f, 0.15f, 0.94f), new Color(0.26f, 0.36f, 0.52f, 0.80f), 10, 1, 12, 10);
    style.ShadowColor = new Color(0f, 0f, 0f, 0.40f);
    style.ShadowSize = 10;
    _activityPanel.AddThemeStyleboxOverride("panel", style);
    AddChild(_activityPanel);

    var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    box.AddThemeConstantOverride("separation", 6);
    _activityPanel.AddChild(box);

    var header = MakeHudLabel("Activity Log", 13, new Color(0.86f, 0.92f, 1.0f));
    box.AddChild(header);

    box.AddChild(new ColorRect {
      Color = new Color(0.24f, 0.32f, 0.46f, 0.55f),
      CustomMinimumSize = new Vector2(0, 1),
      MouseFilter = Control.MouseFilterEnum.Ignore,
    });

    _activityList = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    _activityList.AddThemeConstantOverride("separation", 5);
    box.AddChild(_activityList);

    RefreshActivityLog();
  }

  private void RefreshActivityLog() {
    ClearChildren(_activityList);
    if (_activityLog.Count == 0) {
      _activityList.AddChild(MakeHudLabel("No events yet.", 12, new Color(0.60f, 0.68f, 0.80f)));
      _activityPanel.ResetSize();
      return;
    }

    for (var i = _activityLog.Count - 1; i >= 0; i--) {
      var (message, accent) = _activityLog[i];
      var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
      row.AddThemeConstantOverride("separation", 8);

      var dot = new ColorRect {
        CustomMinimumSize = new Vector2(8, 8),
        Color = accent,
        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      row.AddChild(dot);

      var label = MakeHudLabel(message, 12, new Color(0.90f, 0.94f, 1.0f));
      label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
      label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
      row.AddChild(label);

      _activityList.AddChild(row);
    }

    _activityPanel.ResetSize();
  }

  private void BuildToast() {
    var anchor = new Control {
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    anchor.SetAnchorsPreset(Control.LayoutPreset.TopWide);
    anchor.OffsetTop = 60;
    anchor.OffsetBottom = 110;
    AddChild(anchor);

    var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
    anchor.AddChild(center);

    _toastPanel = new PanelContainer {
      Visible = false,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    var style = MakeBox(new Color(0.06f, 0.09f, 0.16f, 0.94f), new Color(0.28f, 0.38f, 0.54f, 0.85f), 10, 1, 0, 0);
    style.ShadowColor = new Color(0f, 0f, 0f, 0.45f);
    style.ShadowSize = 10;
    _toastPanel.AddThemeStyleboxOverride("panel", style);
    center.AddChild(_toastPanel);

    var hbox = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    hbox.AddThemeConstantOverride("separation", 0);
    _toastPanel.AddChild(hbox);

    _toastAccent = new ColorRect {
      CustomMinimumSize = new Vector2(5, 0),
      Color = new Color(0.32f, 0.72f, 0.98f),
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    hbox.AddChild(_toastAccent);

    var pad = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    pad.AddThemeConstantOverride("margin_left", 14);
    pad.AddThemeConstantOverride("margin_right", 16);
    pad.AddThemeConstantOverride("margin_top", 8);
    pad.AddThemeConstantOverride("margin_bottom", 8);
    hbox.AddChild(pad);

    _toastLabel = MakeHudLabel("", 13, new Color(0.95f, 0.97f, 1.0f));
    pad.AddChild(_toastLabel);
  }

  private void BuildBottomBar() {
    var bottomMargin = new MarginContainer {
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    bottomMargin.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
    bottomMargin.GrowVertical = Control.GrowDirection.Begin;
    bottomMargin.OffsetTop = -168;
    bottomMargin.OffsetBottom = 0;
    bottomMargin.AddThemeConstantOverride("margin_left", 12);
    bottomMargin.AddThemeConstantOverride("margin_right", 12);
    bottomMargin.AddThemeConstantOverride("margin_bottom", 12);
    AddChild(bottomMargin);

    var bar = new HBoxContainer {
      MouseFilter = Control.MouseFilterEnum.Ignore,
      Alignment = BoxContainer.AlignmentMode.Center,
    };
    bar.AddThemeConstantOverride("separation", 12);
    bottomMargin.AddChild(bar);

    // Contextual info & actions card
    var card = new PanelContainer {
      SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
      SizeFlagsVertical = Control.SizeFlags.ShrinkEnd,
      MouseFilter = Control.MouseFilterEnum.Stop,
    };
    var cardStyle = MakeBox(new Color(0.05f, 0.08f, 0.14f, 0.91f), new Color(0.24f, 0.34f, 0.50f, 0.80f), 12, 1, 14, 8);
    cardStyle.ShadowColor = new Color(0f, 0f, 0f, 0.42f);
    cardStyle.ShadowSize = 12;
    card.AddThemeStyleboxOverride("panel", cardStyle);
    bar.AddChild(card);

    var cardBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    cardBox.AddThemeConstantOverride("separation", 5);
    card.AddChild(cardBox);

    _tileBadgesRow = new HBoxContainer {
      Visible = false,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    _tileBadgesRow.AddThemeConstantOverride("separation", 6);
    cardBox.AddChild(_tileBadgesRow);

    _tileInfoLabel = MakeHudLabel(
      "Click a tile, city, or unit to act  •  Drag or WASD to pan  •  Scroll to zoom",
      13,
      new Color(0.86f, 0.90f, 0.96f));
    _tileInfoLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    cardBox.AddChild(_tileInfoLabel);

    _combatPreviewLabel = MakeHudLabel("", 13, new Color(1.0f, 0.56f, 0.42f));
    _combatPreviewLabel.Visible = false;
    cardBox.AddChild(_combatPreviewLabel);

    _actionsScroll = new ScrollContainer {
      HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
      VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
      Visible = false,
      CustomMinimumSize = new Vector2(0, 52),
      MouseFilter = Control.MouseFilterEnum.Pass,
    };
    cardBox.AddChild(_actionsScroll);

    _actionsRow = new HBoxContainer {
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    _actionsRow.AddThemeConstantOverride("separation", 10);
    _actionsScroll.AddChild(_actionsRow);

    // Next Unit cycle button
    _nextUnitButton = new Button {
      Text = "Next Unit\n[Tab]",
      CustomMinimumSize = new Vector2(138, 66),
      SizeFlagsVertical = Control.SizeFlags.ShrinkEnd,
      FocusMode = Control.FocusModeEnum.None,
      TooltipText = "Select next unit with actions left (Tab / N)",
      Disabled = true,
    };
    _nextUnitButton.AddThemeFontSizeOverride("font_size", 13);
    _nextUnitButton.Pressed += () => OnNextUnitPressed?.Invoke();
    ApplyNextUnitStyle(false);
    bar.AddChild(_nextUnitButton);

    // Big End Turn button
    _endTurnButton = new Button {
      Text = "End Turn",
      CustomMinimumSize = new Vector2(158, 66),
      SizeFlagsVertical = Control.SizeFlags.ShrinkEnd,
      FocusMode = Control.FocusModeEnum.None,
      Disabled = true,
    };
    _endTurnButton.AddThemeFontSizeOverride("font_size", 18);
    _endTurnButton.Pressed += () => OnEndTurnPressed?.Invoke();
    ApplyEndTurnStyle(false, false);
    bar.AddChild(_endTurnButton);
  }

  private void BuildTechTree() {
    _techTree = new TechTreeOverlay();
    _techTree.OnResearchRequested += techId => OnResearchPressed?.Invoke(techId);
    AddChild(_techTree);
  }

  private void BuildGameOverOverlay() {
    _gameOverOverlay = new Control {
      Visible = false,
      MouseFilter = Control.MouseFilterEnum.Stop,
    };
    _gameOverOverlay.SetAnchorsPreset(Control.LayoutPreset.FullRect);
    AddChild(_gameOverOverlay);

    var backdrop = new ColorRect {
      Color = new Color(0.03f, 0.05f, 0.09f, 0.84f),
      MouseFilter = Control.MouseFilterEnum.Stop,
    };
    backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
    _gameOverOverlay.AddChild(backdrop);

    var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
    _gameOverOverlay.AddChild(center);

    var card = new PanelContainer {
      CustomMinimumSize = new Vector2(520, 0),
      MouseFilter = Control.MouseFilterEnum.Stop,
    };
    var style = MakeBox(new Color(0.07f, 0.10f, 0.17f, 0.97f), new Color(0.32f, 0.44f, 0.64f, 0.90f), 16, 2, 28, 24);
    style.ShadowColor = new Color(0f, 0f, 0f, 0.60f);
    style.ShadowSize = 24;
    card.AddThemeStyleboxOverride("panel", style);
    center.AddChild(card);

    var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    box.AddThemeConstantOverride("separation", 14);
    card.AddChild(box);

    _gameOverTitle = new Label {
      Text = "VICTORY!",
      HorizontalAlignment = HorizontalAlignment.Center,
    };
    _gameOverTitle.AddThemeFontSizeOverride("font_size", 36);
    box.AddChild(_gameOverTitle);

    _gameOverSubtitle = new Label {
      Text = "",
      HorizontalAlignment = HorizontalAlignment.Center,
      AutowrapMode = TextServer.AutowrapMode.WordSmart,
    };
    _gameOverSubtitle.AddThemeFontSizeOverride("font_size", 15);
    _gameOverSubtitle.AddThemeColorOverride("font_color", new Color(0.82f, 0.88f, 0.96f));
    box.AddChild(_gameOverSubtitle);

    box.AddChild(new ColorRect {
      Color = new Color(0.24f, 0.34f, 0.48f, 0.65f),
      CustomMinimumSize = new Vector2(0, 1),
      MouseFilter = Control.MouseFilterEnum.Ignore,
    });

    var boardHeader = MakeHudLabel("Final Standings", 12, new Color(0.60f, 0.70f, 0.84f));
    box.AddChild(boardHeader);

    _gameOverLeaderboard = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    _gameOverLeaderboard.AddThemeConstantOverride("separation", 6);
    box.AddChild(_gameOverLeaderboard);

    var backBtn = new Button {
      Text = "Back to Lobby",
      CustomMinimumSize = new Vector2(200, 44),
      SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
      MouseDefaultCursorShape = Control.CursorShape.PointingHand,
      FocusMode = Control.FocusModeEnum.None,
    };
    backBtn.AddThemeFontSizeOverride("font_size", 15);
    backBtn.AddThemeColorOverride("font_color", Colors.White);
    ApplyButtonStyles(backBtn,
      new Color(0.16f, 0.40f, 0.72f, 0.98f),
      new Color(0.22f, 0.48f, 0.84f, 1.0f),
      new Color(0.12f, 0.32f, 0.60f, 1.0f),
      new Color(0.18f, 0.22f, 0.28f, 0.80f),
      new Color(0.42f, 0.72f, 0.98f, 0.92f),
      new Color(0.26f, 0.30f, 0.38f, 0.60f), 10, 1, 18, 8);
    backBtn.Pressed += () => OnBackToLobbyPressed?.Invoke();
    box.AddChild(backBtn);
  }

  private void BuildDialogs() {
    _resignDialog = new ConfirmationDialog {
      Title = "Resign Match",
      DialogText = "Are you sure you want to resign? You will be eliminated from this game immediately.",
      OkButtonText = "Resign",
    };
    _resignDialog.Confirmed += () => OnResignConfirmed?.Invoke();
    AddChild(_resignDialog);

    _kickDialog = new ConfirmationDialog {
      Title = "Kick Overdue Player",
      DialogText = "Kick the current overdue player from this game?",
      OkButtonText = "Kick",
    };
    _kickDialog.Confirmed += () => OnKickOverdueConfirmed?.Invoke();
    AddChild(_kickDialog);
  }

  private void RefreshTopBar(ClientGameState state) {
    var me = state.MyPlayer;
    if (me != null) {
      _myColorDot.Color = TechCatalog.PlayerColor(me.PlayerId);
      var tribeName = TribeDisplayName(me.Tribe);
      _myNameLabel.Text = $"{PlayerDisplayName(me)} • {tribeName}";
      var income = state.Income(me.PlayerId);
      _starsLabel.Text = income >= 0 ? $"★ {me.Stars} (+{income})" : $"★ {me.Stars} ({income})";
      _scoreLabel.Text = $"Score: {me.Score}";
      _citiesLabel.Text = $"Cities: {state.OwnedCities(me.PlayerId)}";
    } else {
      _myColorDot.Color = TechCatalog.PlayerColor(0);
      _myNameLabel.Text = "Spectator";
      _starsLabel.Text = "★ —";
      _scoreLabel.Text = "Score: —";
      _citiesLabel.Text = "Cities: —";
    }

    var turnPart = state.MaxTurns > 0 ? $"Turn {state.Turn}/{state.MaxTurns}" : $"Turn {state.Turn}";
    if (state.Over) {
      _turnLabel.Text = $"{turnPart} • GAME OVER";
      _turnLabel.AddThemeColorOverride("font_color", new Color(0.88f, 0.90f, 0.96f));
      _turnBadge.AddThemeStyleboxOverride("panel", MakeBox(
        new Color(0.16f, 0.18f, 0.24f, 0.95f),
        new Color(0.42f, 0.46f, 0.56f, 0.80f),
        14, 1, 12, 4));
    } else if (state.IsMyTurn) {
      _turnLabel.Text = $"{turnPart} • YOUR TURN";
      _turnLabel.AddThemeColorOverride("font_color", new Color(0.42f, 0.96f, 0.62f));
      _turnBadge.AddThemeStyleboxOverride("panel", MakeBox(
        new Color(0.08f, 0.24f, 0.16f, 0.95f),
        new Color(0.28f, 0.78f, 0.48f, 0.90f),
        14, 1, 12, 4));
    } else {
      var currentName = PlayerDisplayName(state.CurrentPlayer);
      _turnLabel.Text = $"{turnPart} • {currentName}'s Turn";
      _turnLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.76f, 0.34f));
      _turnBadge.AddThemeStyleboxOverride("panel", MakeBox(
        new Color(0.24f, 0.18f, 0.08f, 0.95f),
        new Color(0.82f, 0.58f, 0.20f, 0.85f),
        14, 1, 12, 4));
    }
  }

  private void RefreshScoreboard(ClientGameState state) {
    ClearChildren(_scoreboardList);
    var ranked = SortedPlayers(state);
    foreach (var p in ranked) {
      var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
      row.AddThemeConstantOverride("separation", 7);

      var active = !state.Over && p.Alive && p.PlayerId == state.CurrentPlayerId;
      var marker = MakeHudLabel(active ? "▶" : "", 11, new Color(0.98f, 0.78f, 0.32f));
      marker.CustomMinimumSize = new Vector2(12, 0);
      row.AddChild(marker);

      var dot = new ColorRect {
        CustomMinimumSize = new Vector2(10, 10),
        Color = p.Alive ? TechCatalog.PlayerColor(p.PlayerId) : TechCatalog.PlayerColor(p.PlayerId).Darkened(0.45f),
        SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      row.AddChild(dot);

      var nameText = p.PlayerId == state.MyPlayerId ? $"{PlayerDisplayName(p)} (You)" : PlayerDisplayName(p);
      var nameColor = p.Alive ? new Color(0.94f, 0.96f, 1.0f) : new Color(0.54f, 0.58f, 0.66f);
      var nameLbl = MakeHudLabel(nameText, 12, nameColor);
      nameLbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
      nameLbl.ClipText = true;
      row.AddChild(nameLbl);

      var tribeLbl = MakeHudLabel(TribeDisplayName(p.Tribe), 11, new Color(0.64f, 0.72f, 0.84f));
      row.AddChild(tribeLbl);

      var scoreLbl = MakeHudLabel(p.Alive ? $"{p.Score}" : "OUT", 12,
        p.Alive ? new Color(0.98f, 0.84f, 0.36f) : new Color(0.86f, 0.42f, 0.42f));
      scoreLbl.CustomMinimumSize = new Vector2(44, 0);
      scoreLbl.HorizontalAlignment = HorizontalAlignment.Right;
      row.AddChild(scoreLbl);

      _scoreboardList.AddChild(row);
    }

    // Cap scroll height so large player counts never overlap the bottom HUD bar on 1280x720.
    var contentHeight = Math.Max(22, ranked.Count * 22 + Math.Max(0, ranked.Count - 1) * 4);
    _scoreboardScroll.CustomMinimumSize = new Vector2(0, Math.Min(contentHeight, 340));
    _scoreboardPanel.ResetSize();
  }

  private void RefreshBottomBar(
    ClientGameState state,
    Vector2I? selectedTile,
    Vector2I? hoveredTile,
    AttackTargetInfo? hoveredAttack,
    HashSet<Vector2I>? reachableTiles) {
    // Contextual preview banner (Convert > Attack > Embark/Disembark > Ancient Ruin)
    if (TryGetConvertPreview(state, selectedTile, hoveredTile)) {
      _combatPreviewLabel.Text = "✨ Click to CONVERT enemy unit!";
      _combatPreviewLabel.AddThemeColorOverride("font_color", Color.FromHtml("#E879F9"));
      _combatPreviewLabel.Visible = true;
    } else if (hoveredAttack is { } atk) {
      var killTag = atk.KillsTarget ? " (KILL!)" : "";
      var fatalTag = atk.KillsAttacker ? " (FATAL!)" : "";
      _combatPreviewLabel.Text =
        $"⚔ Attack preview: deal {atk.ExpectedDamage} dmg{killTag}  •  take {atk.RetaliationDamage} retaliation{fatalTag}";
      _combatPreviewLabel.AddThemeColorOverride("font_color", Color.FromHtml("#FF8F6B"));
      _combatPreviewLabel.Visible = true;
    } else if (TryGetNavalTransitionHint(state, selectedTile, hoveredTile, reachableTiles) is { } navalHint) {
      _combatPreviewLabel.Text = navalHint;
      _combatPreviewLabel.AddThemeColorOverride("font_color", Color.FromHtml("#38BDF8"));
      _combatPreviewLabel.Visible = true;
    } else if (HasRuinHint(state, selectedTile, hoveredTile)) {
      _combatPreviewLabel.Text = "Ancient Ruin — move a unit here to explore!";
      _combatPreviewLabel.AddThemeColorOverride("font_color", Color.FromHtml("#FBBF24"));
      _combatPreviewLabel.Visible = true;
    } else {
      _combatPreviewLabel.Visible = false;
    }

    // Tile badges & summary
    if (selectedTile is { } sel && state.IsInside(sel)) {
      RefreshTileBadges(state, sel);
      _tileInfoLabel.Text = DescribeTile(state, sel);
      _tileInfoLabel.AddThemeColorOverride("font_color", new Color(0.92f, 0.95f, 1.0f));
      RebuildActionButtonsIfChanged(state, sel);
    } else if (hoveredTile is { } hov && state.IsInside(hov)) {
      RefreshTileBadges(state, hov);
      _tileInfoLabel.Text = DescribeTile(state, hov);
      _tileInfoLabel.AddThemeColorOverride("font_color", new Color(0.76f, 0.82f, 0.92f));
      ClearActionButtons();
    } else {
      RefreshTileBadges(state, null);
      _tileInfoLabel.Text = "Click a tile, city, or unit to act  •  Drag or WASD to pan  •  Scroll to zoom";
      _tileInfoLabel.AddThemeColorOverride("font_color", new Color(0.72f, 0.78f, 0.88f));
      ClearActionButtons();
    }

    // Next Unit & End Turn buttons
    var unactedCount = CountUnactedUnits(state);
    var hasUnacted = unactedCount > 0;
    var nextUnitEnabled = state.IsMyTurn && hasUnacted;
    _nextUnitButton.Disabled = !nextUnitEnabled;
    _nextUnitButton.Text = unactedCount > 0 ? $"Next Unit ({unactedCount})\n[Tab]" : "Next Unit\n[Tab]";
    ApplyNextUnitStyle(nextUnitEnabled);

    _endTurnButton.Disabled = !state.IsMyTurn;
    _endTurnButton.Text = state.Over ? "Game Over" : state.IsMyTurn ? "End Turn" : "Waiting...";
    _endTurnButton.TooltipText = state.Over
      ? "The match has ended"
      : !state.IsMyTurn
        ? $"Waiting for {PlayerDisplayName(state.CurrentPlayer)}'s turn"
        : hasUnacted
          ? $"You still have {unactedCount} unit{(unactedCount == 1 ? "" : "s")} that can act"
          : "All units have acted — end your turn!";
    ApplyEndTurnStyle(state.IsMyTurn, hasUnacted);
  }

  private void RefreshTileBadges(ClientGameState state, Vector2I? pos) {
    var badges = new List<(string Text, Color Bg, Color Border, Color Font)>();
    if (pos is { } p && state.IsInside(p)) {
      var tile = state.Grid[p];
      if (state.GetCityAt(p) is { Owner: > 0 } city) {
        if (city.Capital)
          badges.Add(("★ Capital", new Color(0.36f, 0.27f, 0.06f, 0.95f), new Color(0.98f, 0.78f, 0.28f, 0.92f), new Color(1.0f, 0.92f, 0.62f)));
        else if (city.Connected)
          badges.Add(("Connected to Capital", new Color(0.08f, 0.28f, 0.18f, 0.95f), new Color(0.28f, 0.82f, 0.52f, 0.90f), new Color(0.68f, 0.96f, 0.78f)));
        if (city.Wall)
          badges.Add(("Walled", new Color(0.10f, 0.20f, 0.34f, 0.95f), new Color(0.42f, 0.66f, 0.94f, 0.90f), new Color(0.76f, 0.88f, 1.0f)));
      }
      if (tile.Ruin)
        badges.Add(("Ancient Ruin", new Color(0.36f, 0.22f, 0.06f, 0.95f), new Color(0.96f, 0.68f, 0.22f, 0.92f), new Color(1.0f, 0.88f, 0.56f)));
      var troop = state.Troops[p];
      if (troop.IsValid() && troop.Veteran)
        badges.Add(("★ Veteran", new Color(0.36f, 0.27f, 0.06f, 0.95f), new Color(0.98f, 0.78f, 0.28f, 0.92f), new Color(1.0f, 0.92f, 0.62f)));
    }

    var fingerprint = string.Join('|', badges.Select(b => b.Text));
    if (fingerprint == _lastBadgesFingerprint) return;
    _lastBadgesFingerprint = fingerprint;

    ClearChildren(_tileBadgesRow);
    foreach (var (text, bg, border, font) in badges) {
      var pill = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
      pill.AddThemeStyleboxOverride("panel", MakeBox(bg, border, 8, 1, 8, 2));
      pill.AddChild(MakeHudLabel(text, 11, font));
      _tileBadgesRow.AddChild(pill);
    }
    _tileBadgesRow.Visible = badges.Count > 0;
  }

  private static int CountUnactedUnits(ClientGameState state) {
    if (!state.IsMyTurn) return 0;
    var count = 0;
    foreach (var (index, troop) in state.Troops.Troops()) {
      if (troop.Player != state.MyPlayerId) continue;
      var pos = state.Grid.IndexToGridPosition(index);
      if (state.CanCaptureAt(pos) ||
          (!troop.Moved && state.GetReachableTiles(pos).Count > 0) ||
          (!troop.Attacked && state.GetAttackableTargets(pos).Count > 0)) {
        count++;
      }
    }
    return count;
  }

  private static bool CanConvertFrom(ClientGameState state, TroopData troop, Troop stats) =>
    state.IsMyTurn &&
    troop.IsValid() &&
    troop.Player == state.MyPlayerId &&
    !troop.Attacked &&
    stats.Skills.HasSkill(Skill.Convert) &&
    (!troop.Moved || stats.Skills.HasSkill(Skill.Dash));

  private static bool TryGetConvertPreview(ClientGameState state, Vector2I? selectedTile, Vector2I? hoveredTile) {
    if (selectedTile is not { } sel || hoveredTile is not { } hov) return false;
    if (!state.IsInside(sel) || !state.IsInside(hov) || sel == hov) return false;
    var selTroop = state.Troops[sel];
    if (!selTroop.IsValid()) return false;
    var stats = state.Troops[selTroop.Type];
    if (!CanConvertFrom(state, selTroop, stats)) return false;
    var defender = state.Troops[hov];
    if (!defender.IsValid() || defender.Player == selTroop.Player) return false;
    var distance = Math.Max(Math.Abs(sel.X - hov.X), Math.Abs(sel.Y - hov.Y));
    return distance <= (int)stats.Range;
  }

  private static string? TryGetNavalTransitionHint(
    ClientGameState state,
    Vector2I? selectedTile,
    Vector2I? hoveredTile,
    HashSet<Vector2I>? reachableTiles) {
    if (reachableTiles == null || selectedTile is not { } sel || hoveredTile is not { } hov) return null;
    if (!state.IsInside(sel) || !state.IsInside(hov) || !reachableTiles.Contains(hov)) return null;
    var selTroop = state.Troops[sel];
    if (!selTroop.IsValid() || selTroop.Player != state.MyPlayerId) return null;
    var stats = state.Troops[selTroop.Type];
    var hoveredData = state.Grid[hov];

    if (!stats.Skills.HasSkill(Skill.Water) && !stats.Skills.HasSkill(Skill.Fly) &&
        TroopMovement.IsFriendlyPort(hoveredData, state.MyPlayerId))
      return "⚓ Click to embark onto ship!";

    if (stats.Skills.HasSkill(Skill.Water) && stats.Skills.HasSkill(Skill.Carry) &&
        TroopMovement.IsGround(hoveredData))
      return "⚓ Click to disembark!";

    return null;
  }

  private static bool HasRuinHint(ClientGameState state, Vector2I? selectedTile, Vector2I? hoveredTile) {
    var pos = hoveredTile is { } hov && state.IsInside(hov)
      ? hov
      : selectedTile is { } sel && state.IsInside(sel)
        ? sel
        : (Vector2I?)null;
    return pos is { } p && state.Grid[p].Ruin;
  }

  private void ClearActionButtons() {
    if (_lastActionsFingerprint.Length == 0 && _actionsRow.GetChildCount() == 0) return;
    _lastActionsFingerprint = "";
    ClearChildren(_actionsRow);
    _actionsScroll.Visible = false;
  }

  private void RebuildActionButtonsIfChanged(ClientGameState state, Vector2I pos) {
    var canCapture = state.CanCaptureAt(pos);
    var buildOptions = state.GetBuildOptions(pos);
    var trainOptions = state.GetTrainOptions(pos);
    var myStars = state.MyPlayer?.Stars ?? 0;
    var techKey = state.MyPlayer != null ? string.Join(',', state.MyPlayer.ResearchedTechs) : "";

    var city = state.GetCityAt(pos);
    var cityKey = city is { } c ? $"{c.Owner}:{c.Level}:{c.Troops}:{c.Wall}:{c.Population}" : "";
    var fingerprint = $"{pos.X},{pos.Y}|{state.IsMyTurn}|{myStars}|{canCapture}|{cityKey}|{techKey}|{buildOptions.Count}|{trainOptions.Count}|" +
      string.Join('|', buildOptions.Select(b => $"{b.Type}:{(b.Available ? 1 : 0)}:{b.PopulationGain}:{b.DisabledReason}")) + "|" +
      string.Join('|', trainOptions.Select(t => $"{t.Type}:{(t.Available ? 1 : 0)}:{t.DisabledReason}"));

    if (fingerprint == _lastActionsFingerprint) return;
    _lastActionsFingerprint = fingerprint;
    ClearChildren(_actionsRow);

    var hasAnyGroup = false;

    if (canCapture) {
      var label = city is { Owner: 0 } ? "Capture Village" : "Capture City";
      var captureBtn = new Button {
        Text = $"★ {label}",
        CustomMinimumSize = new Vector2(138, 46),
        MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        FocusMode = Control.FocusModeEnum.None,
        TooltipText = "Claim this city for your empire",
      };
      captureBtn.AddThemeFontSizeOverride("font_size", 13);
      captureBtn.AddThemeColorOverride("font_color", new Color(1.0f, 0.96f, 0.80f));
      ApplyButtonStyles(captureBtn,
        new Color(0.56f, 0.38f, 0.08f, 0.98f),
        new Color(0.68f, 0.48f, 0.12f, 1.0f),
        new Color(0.46f, 0.30f, 0.06f, 1.0f),
        new Color(0.18f, 0.20f, 0.24f, 0.80f),
        new Color(0.98f, 0.78f, 0.28f, 0.95f),
        new Color(0.32f, 0.34f, 0.40f, 0.60f), 8, 2, 12, 4);
      captureBtn.Pressed += () => OnCapturePressed?.Invoke(pos);
      _actionsRow.AddChild(captureBtn);
      hasAnyGroup = true;
    }

    if (buildOptions.Count > 0) {
      if (hasAnyGroup) _actionsRow.AddChild(MakeVerticalSep(30));
      hasAnyGroup = true;
    }

    foreach (var opt in buildOptions) {
      var popLine = opt.PopulationGain > 0 ? $" +{opt.PopulationGain} Pop" : "";
      var incomeBonus = opt.Type is BuildingType.Market or BuildingType.Sanctuary;
      var incomeLine = incomeBonus ? " +1★/t" : "";
      var tooltipExtras = new List<string>(3) { $"★{opt.Cost}" };
      if (opt.PopulationGain > 0) tooltipExtras.Add($"+{opt.PopulationGain} Pop");
      if (incomeBonus) tooltipExtras.Add("+1★/turn");
      var btn = new Button {
        Text = $"{opt.Name}\n★{opt.Cost}{popLine}{incomeLine}",
        CustomMinimumSize = new Vector2(108, 46),
        Disabled = !opt.Available,
        FocusMode = Control.FocusModeEnum.None,
        MouseDefaultCursorShape = opt.Available ? Control.CursorShape.PointingHand : Control.CursorShape.Arrow,
        TooltipText = opt.Available
          ? $"Build {opt.Name} ({string.Join(", ", tooltipExtras)})"
          : opt.DisabledReason ?? "Unavailable",
      };
      btn.AddThemeFontSizeOverride("font_size", 12);
      btn.AddThemeColorOverride("font_color", new Color(0.92f, 0.96f, 1.0f));
      btn.AddThemeColorOverride("font_disabled_color", new Color(0.52f, 0.58f, 0.66f));
      ApplyButtonStyles(btn,
        new Color(0.12f, 0.28f, 0.22f, 0.96f),
        new Color(0.16f, 0.38f, 0.30f, 1.0f),
        new Color(0.10f, 0.22f, 0.18f, 1.0f),
        new Color(0.10f, 0.13f, 0.18f, 0.85f),
        new Color(0.32f, 0.82f, 0.56f, 0.92f),
        new Color(0.24f, 0.28f, 0.36f, 0.55f), 8, 2, 10, 4);
      var buildType = opt.Type;
      btn.Pressed += () => OnBuildPressed?.Invoke(pos, buildType);
      _actionsRow.AddChild(btn);
    }

    if (trainOptions.Count > 0) {
      if (hasAnyGroup) _actionsRow.AddChild(MakeVerticalSep(30));
    }

    foreach (var opt in trainOptions) {
      var stats = opt.Stats;
      var skillsText = stats.Skills.Length > 0 ? $"\nSkills: {string.Join(", ", stats.Skills)}" : "";
      var btn = new Button {
        Text = $"{opt.Name}\n★{stats.Cost} ({stats.Attack}/{stats.Defense})",
        CustomMinimumSize = new Vector2(108, 46),
        Disabled = !opt.Available,
        FocusMode = Control.FocusModeEnum.None,
        MouseDefaultCursorShape = opt.Available ? Control.CursorShape.PointingHand : Control.CursorShape.Arrow,
        TooltipText = $"{opt.Name} — ★{stats.Cost}\nHP {stats.MaxHp} • ATK {stats.Attack} • DEF {stats.Defense} • MOV {stats.Movement} • RNG {stats.Range}{skillsText}" +
          (opt.Available ? "" : $"\n({opt.DisabledReason ?? "Unavailable"})"),
      };
      btn.AddThemeFontSizeOverride("font_size", 12);
      btn.AddThemeColorOverride("font_color", new Color(0.92f, 0.96f, 1.0f));
      btn.AddThemeColorOverride("font_disabled_color", new Color(0.52f, 0.58f, 0.66f));
      ApplyButtonStyles(btn,
        new Color(0.14f, 0.24f, 0.42f, 0.96f),
        new Color(0.20f, 0.34f, 0.56f, 1.0f),
        new Color(0.11f, 0.19f, 0.34f, 1.0f),
        new Color(0.10f, 0.13f, 0.18f, 0.85f),
        new Color(0.36f, 0.70f, 0.98f, 0.92f),
        new Color(0.24f, 0.28f, 0.36f, 0.55f), 8, 2, 10, 4);
      var troopType = opt.Type;
      btn.Pressed += () => OnTrainPressed?.Invoke(pos, troopType);
      _actionsRow.AddChild(btn);
    }

    _actionsScroll.Visible = _actionsRow.GetChildCount() > 0;
  }

  private void ApplyNextUnitStyle(bool active) {
    if (!active) {
      _nextUnitButton.MouseDefaultCursorShape = Control.CursorShape.Arrow;
      _nextUnitButton.AddThemeColorOverride("font_color", new Color(0.56f, 0.62f, 0.72f));
      _nextUnitButton.AddThemeColorOverride("font_disabled_color", new Color(0.52f, 0.58f, 0.68f));
      ApplyButtonStyles(_nextUnitButton,
        new Color(0.13f, 0.15f, 0.21f, 0.86f),
        new Color(0.13f, 0.15f, 0.21f, 0.86f),
        new Color(0.13f, 0.15f, 0.21f, 0.86f),
        new Color(0.11f, 0.13f, 0.19f, 0.84f),
        new Color(0.26f, 0.30f, 0.40f, 0.60f),
        new Color(0.22f, 0.26f, 0.35f, 0.52f), 12, 2, 10, 6);
      return;
    }

    _nextUnitButton.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
    _nextUnitButton.AddThemeColorOverride("font_color", new Color(0.94f, 0.96f, 1.0f));
    ApplyButtonStyles(_nextUnitButton,
      new Color(0.16f, 0.22f, 0.42f, 0.96f),
      new Color(0.22f, 0.30f, 0.56f, 1.0f),
      new Color(0.12f, 0.17f, 0.34f, 1.0f),
      new Color(0.13f, 0.15f, 0.21f, 0.84f),
      new Color(0.44f, 0.58f, 0.96f, 0.90f),
      new Color(0.26f, 0.30f, 0.40f, 0.60f), 12, 2, 10, 6);
  }

  private void ApplyEndTurnStyle(bool isMyTurn, bool hasUnacted) {
    if (!isMyTurn) {
      _endTurnButton.MouseDefaultCursorShape = Control.CursorShape.Arrow;
      _endTurnButton.AddThemeColorOverride("font_color", new Color(0.62f, 0.66f, 0.74f));
      _endTurnButton.AddThemeColorOverride("font_disabled_color", new Color(0.58f, 0.62f, 0.70f));
      ApplyButtonStyles(_endTurnButton,
        new Color(0.14f, 0.16f, 0.22f, 0.88f),
        new Color(0.14f, 0.16f, 0.22f, 0.88f),
        new Color(0.14f, 0.16f, 0.22f, 0.88f),
        new Color(0.12f, 0.14f, 0.20f, 0.86f),
        new Color(0.28f, 0.32f, 0.42f, 0.65f),
        new Color(0.24f, 0.28f, 0.38f, 0.55f), 12, 2, 16, 8);
      return;
    }

    _endTurnButton.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
    _endTurnButton.AddThemeColorOverride("font_color", Colors.White);

    if (!hasUnacted) {
      // Bright emerald green: all units acted!
      ApplyButtonStyles(_endTurnButton,
        new Color(0.12f, 0.58f, 0.34f, 0.98f),
        new Color(0.16f, 0.68f, 0.40f, 1.0f),
        new Color(0.09f, 0.46f, 0.26f, 1.0f),
        new Color(0.12f, 0.58f, 0.34f, 0.60f),
        new Color(0.46f, 0.96f, 0.66f, 0.95f),
        new Color(0.32f, 0.68f, 0.46f, 0.55f), 12, 2, 16, 8);
    } else {
      // Warm blue/teal: still have ready units
      ApplyButtonStyles(_endTurnButton,
        new Color(0.12f, 0.42f, 0.60f, 0.98f),
        new Color(0.16f, 0.52f, 0.72f, 1.0f),
        new Color(0.09f, 0.34f, 0.50f, 1.0f),
        new Color(0.12f, 0.42f, 0.60f, 0.60f),
        new Color(0.38f, 0.78f, 0.96f, 0.92f),
        new Color(0.26f, 0.54f, 0.70f, 0.55f), 12, 2, 16, 8);
    }
  }

  private static string DescribeTile(ClientGameState state, Vector2I pos) {
    var tile = state.Grid[pos];
    var parts = new List<string>(6);

    var terrain = tile.Kind.ToString();
    var resource = ResourceName(tile);
    if (resource != null) terrain = $"{terrain} ({resource})";
    parts.Add(terrain);

    var building = BuildingName(tile);
    if (building != null) parts.Add(building);
    if (tile.Roads) parts.Add("Road");
    if (tile.Ruin) parts.Add("Ruin");

    if (tile.Owner != 0)
      parts.Add(PlayerDisplayName(state.GetPlayer((uint)tile.Owner)));

    if (state.GetCityAt(pos) is { } city) {
      if (city.Owner == 0) {
        parts.Add("Village (Neutral)");
      } else {
        parts.Add($"City Lv.{city.Level} • Pop {city.Population}/{city.MaxPopulation} • Units {city.Troops}/{city.Level + 1} • ★{city.Stars}/turn");
      }
    }

    var troop = state.Troops[pos];
    if (troop.IsValid()) {
      var stats = state.Troops[troop.Type];
      var maxHp = state.MaxHpOf(troop);
      var vet = troop.Veteran ? " ★" : "";
      var skills = stats.Skills.Length > 0 ? $" • [{string.Join(", ", stats.Skills)}]" : "";
      string status;
      if (troop.Player == state.MyPlayerId && state.IsMyTurn) {
        var canAttack = !troop.Attacked && (!troop.Moved || stats.Skills.HasSkill(Skill.Dash));
        if (!troop.Moved && !troop.Attacked) status = "Ready";
        else if (canAttack) status = "Dash Attack Ready";
        else if (!troop.Moved) status = "Move Ready";
        else status = "Acted";
      } else {
        status = troop.Player == state.MyPlayerId
          ? (troop.Moved && troop.Attacked ? "Acted" : "Waiting")
          : PlayerDisplayName(state.GetPlayer(troop.Player));
      }
      parts.Add($"{TechCatalog.TroopDisplayName(troop.Type)}{vet} • HP {troop.Hp}/{maxHp} • ATK {stats.Attack} DEF {stats.Defense} MOV {stats.Movement} RNG {stats.Range}{skills} • {status}");
    }

    return string.Join("  •  ", parts);
  }

  private static string? ResourceName(Tile tile) => tile.Kind switch {
    TileKind.Field => tile.GetTileModifier<FieldTileModifier>() switch {
      FieldTileModifier.Crop => "Crop",
      FieldTileModifier.Fruit => "Fruit",
      _ => null,
    },
    TileKind.Mountain => tile.GetTileModifier<MountainTileModifier>() == MountainTileModifier.Ore ? "Ore" : null,
    TileKind.Forest => tile.GetTileModifier<ForestTileModifier>() == ForestTileModifier.Animal ? "Animal" : null,
    TileKind.Water => tile.GetTileModifier<WaterTileModifier>() switch {
      WaterTileModifier.Fish => "Fish",
      WaterTileModifier.Star => "Starfish",
      _ => null,
    },
    TileKind.Ocean => tile.GetTileModifier<OceanTileModifier>() switch {
      OceanTileModifier.Fish => "Fish",
      OceanTileModifier.Star => "Starfish",
      _ => null,
    },
    _ => null,
  };

  private static string? BuildingName(Tile tile) {
    if (tile.Building == 0) return null;
    return tile.Kind switch {
      TileKind.Field => tile.GetTileBuilding<FieldTileBuilding>() switch {
        FieldTileBuilding.Sawmill => "Sawmill",
        FieldTileBuilding.Windmill => "Windmill",
        FieldTileBuilding.Market => "Market",
        FieldTileBuilding.Temple => "Temple",
        FieldTileBuilding.Forge => "Forge",
        FieldTileBuilding.Altar => "Altar",
        FieldTileBuilding.Farm => "Farm",
        _ => null,
      },
      TileKind.Forest => tile.Building == 3
        ? "Sanctuary"
        : tile.GetTileBuilding<ForestTileBuilding>() switch {
          ForestTileBuilding.LumberHut => "Lumber Hut",
          ForestTileBuilding.Temple => "Forest Temple",
          _ => null,
        },
      TileKind.Mountain => tile.GetTileBuilding<MountainTileBuilding>() switch {
        MountainTileBuilding.Mine => "Mine",
        MountainTileBuilding.Temple => "Mountain Temple",
        _ => null,
      },
      TileKind.Water => tile.GetTileBuilding<WaterTileBuilding>() switch {
        WaterTileBuilding.Port => "Port",
        WaterTileBuilding.Temple => "Water Temple",
        _ => null,
      },
      TileKind.Ocean => tile.GetTileBuilding<OceanTileBuilding>() == OceanTileBuilding.Temple
        ? "Water Temple"
        : null,
      _ => null,
    };
  }

  private static PanelContainer BuildLeaderboardRow(int rank, GamePlayerData player, bool isWinner, bool isMe) {
    var rowPanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    rowPanel.AddThemeStyleboxOverride("panel", MakeBox(
      isWinner
        ? new Color(0.24f, 0.20f, 0.08f, 0.92f)
        : isMe
          ? new Color(0.11f, 0.17f, 0.28f, 0.90f)
          : new Color(0.09f, 0.12f, 0.19f, 0.80f),
      isWinner
        ? new Color(0.92f, 0.72f, 0.24f, 0.85f)
        : new Color(0.22f, 0.30f, 0.44f, 0.55f),
      8, 1, 12, 7));

    var hbox = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    hbox.AddThemeConstantOverride("separation", 10);
    rowPanel.AddChild(hbox);

    var rankLbl = MakeHudLabel($"#{rank}", 13, isWinner ? new Color(0.99f, 0.84f, 0.32f) : new Color(0.72f, 0.78f, 0.88f));
    rankLbl.CustomMinimumSize = new Vector2(28, 0);
    hbox.AddChild(rankLbl);

    var dot = new ColorRect {
      CustomMinimumSize = new Vector2(12, 12),
      Color = TechCatalog.PlayerColor(player.PlayerId),
      SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    hbox.AddChild(dot);

    var nameLbl = MakeHudLabel(isMe ? $"{PlayerDisplayName(player)} (You)" : PlayerDisplayName(player), 14,
      player.Alive ? new Color(0.96f, 0.98f, 1.0f) : new Color(0.62f, 0.66f, 0.74f));
    nameLbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
    hbox.AddChild(nameLbl);

    var tribeLbl = MakeHudLabel(TribeDisplayName(player.Tribe), 12, new Color(0.68f, 0.76f, 0.88f));
    hbox.AddChild(tribeLbl);

    var scoreLbl = MakeHudLabel($"{player.Score} pts", 13, new Color(0.99f, 0.84f, 0.36f));
    scoreLbl.CustomMinimumSize = new Vector2(72, 0);
    scoreLbl.HorizontalAlignment = HorizontalAlignment.Right;
    hbox.AddChild(scoreLbl);

    var statusText = isWinner ? "WINNER" : player.Alive ? "Alive" : "Eliminated";
    var statusColor = isWinner
      ? new Color(0.99f, 0.84f, 0.32f)
      : player.Alive
        ? new Color(0.45f, 0.88f, 0.58f)
        : new Color(0.86f, 0.42f, 0.42f);
    var statusLbl = MakeHudLabel(statusText, 11, statusColor);
    statusLbl.CustomMinimumSize = new Vector2(68, 0);
    statusLbl.HorizontalAlignment = HorizontalAlignment.Right;
    hbox.AddChild(statusLbl);

    return rowPanel;
  }

  private static List<GamePlayerData> SortedPlayers(ClientGameState state) =>
    state.Players
      .OrderByDescending(p => p.PlayerId == state.Winner && state.Winner != 0)
      .ThenByDescending(p => p.Alive)
      .ThenByDescending(p => p.Score)
      .ThenBy(p => p.PlayerId)
      .ToList();

  private static string PlayerDisplayName(GamePlayerData? player) =>
    player == null ? "Unknown" : string.IsNullOrWhiteSpace(player.Name) ? $"Player {player.PlayerId}" : player.Name;

  private static string TribeDisplayName(uint tribe) =>
    Enum.IsDefined((TribeType)tribe) ? ((TribeType)tribe).ToString() : $"Tribe {tribe}";

  private static Button MakeTopButton(string text, Color bg, Color border) {
    var btn = new Button {
      Text = text,
      CustomMinimumSize = new Vector2(0, 30),
      FocusMode = Control.FocusModeEnum.None,
      MouseDefaultCursorShape = Control.CursorShape.PointingHand,
    };
    btn.AddThemeFontSizeOverride("font_size", 12);
    btn.AddThemeColorOverride("font_color", new Color(0.92f, 0.96f, 1.0f));
    ApplyButtonStyles(btn, bg, bg.Lightened(0.14f), bg.Darkened(0.12f), bg.Darkened(0.30f), border, border.Darkened(0.30f),
      7, 1, 8, 4);
    return btn;
  }

  private static Label MakeHudLabel(string text, int fontSize, Color color) {
    var label = new Label {
      Text = text,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    label.AddThemeFontSizeOverride("font_size", fontSize);
    label.AddThemeColorOverride("font_color", color);
    return label;
  }

  private static ColorRect MakeVerticalSep(float height = 18) => new() {
    Color = new Color(0.32f, 0.42f, 0.56f, 0.55f),
    CustomMinimumSize = new Vector2(1, height),
    SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
    MouseFilter = Control.MouseFilterEnum.Ignore,
  };

  private static void ClearChildren(Node parent) {
    foreach (var child in parent.GetChildren()) {
      parent.RemoveChild(child);
      child.QueueFree();
    }
  }

  private static void ApplyButtonStyles(
    Button btn,
    Color normal,
    Color hover,
    Color pressed,
    Color disabled,
    Color border,
    Color disabledBorder,
    int cornerRadius,
    int borderWidth,
    float padX,
    float padY) {
    btn.AddThemeStyleboxOverride("normal", MakeBox(normal, border, cornerRadius, borderWidth, padX, padY));
    btn.AddThemeStyleboxOverride("hover", MakeBox(hover, border.Lightened(0.18f), cornerRadius, borderWidth, padX, padY));
    btn.AddThemeStyleboxOverride("pressed", MakeBox(pressed, border, cornerRadius, borderWidth, padX, padY));
    btn.AddThemeStyleboxOverride("disabled", MakeBox(disabled, disabledBorder, cornerRadius, borderWidth, padX, padY));
    btn.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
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
}
