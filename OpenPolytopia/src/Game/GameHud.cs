namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Polished in-game HUD overlay with top status bar, scoreboard, contextual tile actions, toasts, tech tree, and game-over modal.</summary>
public partial class GameHud : CanvasLayer {
  private const float TOAST_HOLD_SECONDS = 2.4f;
  private const float TOAST_HOLD_QUEUED_SECONDS = 1.4f;
  private const float TOAST_FADE_IN_SECONDS = 0.16f;
  private const float TOAST_FADE_OUT_SECONDS = 0.44f;
  private const float TURN_BANNER_FADE_IN_SECONDS = 0.18f;
  private const float TURN_BANNER_HOLD_SECONDS = 0.85f;
  private const float TURN_BANNER_FADE_OUT_SECONDS = 0.37f;
  private const ulong END_TURN_CONFIRM_MS = 3000;
  private const int MAX_QUEUED_TOASTS = 5;
  private const int MAX_ACTIVITY_ITEMS = 5;
  private const int MAX_CHAT_MESSAGES = 30;
  private const string DEFAULT_TILE_HINT =
    "Click a tile, city, or unit to act  •  Drag or WASD to pan  •  Scroll to zoom";

  private static readonly StyleBoxEmpty EMPTY_FOCUS = new();
  private static readonly Color COLOR_TILE_INFO_SELECTED = new(0.92f, 0.95f, 1.0f);
  private static readonly Color COLOR_TILE_INFO_HOVER = new(0.76f, 0.82f, 0.92f);
  private static readonly Color COLOR_TILE_INFO_IDLE = new(0.72f, 0.78f, 0.88f);
  private static readonly Color COLOR_BADGE_GOLD_FONT = new(1.0f, 0.92f, 0.62f);
  private static readonly Color COLOR_BADGE_EMERALD_FONT = new(0.68f, 0.96f, 0.78f);
  private static readonly Color COLOR_BADGE_STEEL_FONT = new(0.76f, 0.88f, 1.0f);
  private static readonly Color COLOR_BADGE_AMBER_FONT = new(1.0f, 0.88f, 0.56f);
  private static readonly Color COLOR_BADGE_VIOLET_FONT = new(0.92f, 0.72f, 1.0f);
  private static readonly Color COLOR_BADGE_CYAN_FONT = new(0.62f, 0.92f, 1.0f);
  private static readonly Color COLOR_BADGE_CRIMSON_FONT = new(1.0f, 0.72f, 0.68f);
  private static readonly Color COLOR_BADGE_ICE_FONT = new(0.76f, 0.94f, 1.0f);
  private static readonly Color COLOR_BADGE_POISON_FONT = new(0.74f, 1.0f, 0.56f);
  private static readonly Color COLOR_BADGE_BOT_FONT = new(0.74f, 0.88f, 0.96f);
  private static readonly Color COLOR_CLOCK_OVERDUE = new(0.98f, 0.38f, 0.38f);
  private static readonly Color COLOR_CLOCK_URGENT = new(0.98f, 0.44f, 0.36f);
  private static readonly Color COLOR_CLOCK_MINE = new(0.76f, 0.96f, 0.84f);
  private static readonly Color COLOR_CLOCK_OTHER = new(0.84f, 0.88f, 0.95f);
  private static readonly Color COLOR_PREVIEW_CONVERT = Color.FromHtml("#E879F9");
  private static readonly Color COLOR_PREVIEW_ATTACK = Color.FromHtml("#FF8F6B");
  private static readonly Color COLOR_PREVIEW_NAVAL = Color.FromHtml("#38BDF8");
  private static readonly Color COLOR_PREVIEW_RUIN = Color.FromHtml("#FBBF24");
  private static readonly Color[] COLOR_TEAM_FONTS = [
    new(0.68f, 0.88f, 1.0f),
    new(1.0f, 0.72f, 0.70f),
    new(0.68f, 0.96f, 0.78f),
    new(1.0f, 0.90f, 0.62f),
  ];
  private static readonly Color COLOR_DIPLOMACY_NEUTRAL_FONT = new(0.76f, 0.82f, 0.92f);
  private static readonly Color COLOR_DIPLOMACY_PEACE_FONT = new(0.64f, 0.96f, 0.76f);
  private static readonly Color COLOR_DIPLOMACY_PENDING_FONT = new(1.0f, 0.88f, 0.54f);
  private static readonly Color COLOR_DIPLOMACY_LOCKED_FONT = new(1.0f, 0.70f, 0.72f);
  private static readonly Color COLOR_DIPLOMACY_EMBASSY_FONT = new(0.64f, 0.88f, 1.0f);

  private readonly record struct ButtonStyleSet(
    StyleBoxFlat Normal,
    StyleBoxFlat Hover,
    StyleBoxFlat Pressed,
    StyleBoxFlat Disabled);

  private readonly Queue<(string Message, Color Accent)> _toastQueue = new();
  private readonly List<(string Message, Color Accent)> _activityLog = [];
  private readonly HashSet<uint> _notifiedPeaceOffers = [];
  private readonly StringBuilder _tileDescBuilder = new(192);

  private bool _built;
  private bool _toastActive;
  private bool _scoreboardDirty = true;
  private bool _mapDefaultApplied;
  private bool _confirmingEndTurn;
  private ulong _confirmEndTurnUntilMs;
  private uint _pendingBreakPeaceTargetId;
  private int _lastScoreboardCount;
  private int _lastScoreboardDiplomacyCount;
  private Vector2I? _lastSelectedTile;
  private int _lastTurnBadgeState = -1;
  private bool? _lastNextUnitActive;
  private int _lastEndTurnState = -1;
  private int _lastClockColorState = -1;
  private int _lastPreviewColorState = -1;
  private int _lastTileInfoColorState = -1;
  private SoundManager? _boundSoundManager;
  private ClientGameState? _lastState;
  private bool _hasActionsFingerprint;
  private int _lastActionsHash;
  private Vector2I _lastActionsPos;
  private int _lastActionsBuildCount;
  private int _lastActionsTrainCount;
  private int _lastActionsTileActionCount;
  private int _unreadChatCount;
  private Vector2I _pendingRewardPos;
  private ulong _lastBadgesMask = ulong.MaxValue;
  private Tween? _toastTween;
  private Tween? _turnBannerTween;

  // Cached StyleBoxes
  private StyleBoxFlat _turnOverStyle = null!;
  private StyleBoxFlat _turnMineStyle = null!;
  private StyleBoxFlat _turnOtherStyle = null!;
  private StyleBoxFlat _turnBannerStyle = null!;
  private ButtonStyleSet _nextUnitActiveStyles;
  private ButtonStyleSet _nextUnitDisabledStyles;
  private ButtonStyleSet _endTurnDisabledStyles;
  private ButtonStyleSet _endTurnReadyStyles;
  private ButtonStyleSet _endTurnUnactedStyles;
  private ButtonStyleSet _endTurnConfirmStyles;
  private ButtonStyleSet _followOnStyles;
  private ButtonStyleSet _followOffStyles;
  private ButtonStyleSet _muteOnStyles;
  private ButtonStyleSet _muteOffStyles;
  private ButtonStyleSet _captureBtnStyles;
  private ButtonStyleSet _buildBtnStyles;
  private ButtonStyleSet _trainBtnStyles;
  private ButtonStyleSet _tileActionBtnStyles;
  private ButtonStyleSet _chatNormalStyles;
  private ButtonStyleSet _chatUnreadStyles;
  private ButtonStyleSet _chatSendStyles;
  private StyleBoxFlat _chatPanelStyle = null!;
  private StyleBoxFlat _chatInputStyle = null!;
  private StyleBoxFlat _rewardModalStyle = null!;
  private ButtonStyleSet _rewardCardStyles;
  private ButtonStyleSet _rewardLaterStyles;
  private StyleBoxFlat _badgeGoldStyle = null!;
  private StyleBoxFlat _badgeEmeraldStyle = null!;
  private StyleBoxFlat _badgeSteelStyle = null!;
  private StyleBoxFlat _badgeAmberStyle = null!;
  private StyleBoxFlat _badgeVioletStyle = null!;
  private StyleBoxFlat _badgeCyanStyle = null!;
  private StyleBoxFlat _badgeCrimsonStyle = null!;
  private StyleBoxFlat _badgeIceStyle = null!;
  private StyleBoxFlat _badgePoisonStyle = null!;
  private StyleBoxFlat _badgeBotStyle = null!;
  private StyleBoxFlat _leaderWinnerStyle = null!;
  private StyleBoxFlat _leaderMeStyle = null!;
  private StyleBoxFlat _leaderOtherStyle = null!;
  private StyleBoxFlat[] _teamPillStyles = null!;
  private StyleBoxFlat _diplomacyNeutralStyle = null!;
  private StyleBoxFlat _diplomacyPeaceStyle = null!;
  private StyleBoxFlat _diplomacyPendingStyle = null!;
  private StyleBoxFlat _diplomacyLockedStyle = null!;
  private StyleBoxFlat _diplomacyEmbassyPillStyle = null!;
  private ButtonStyleSet _diplomacyEmbassyStyles;
  private ButtonStyleSet _diplomacyPeaceStyles;
  private ButtonStyleSet _diplomacyDeclineStyles;
  private ButtonStyleSet _diplomacyBreakStyles;
  private ButtonStyleSet _leaveSpectateStyles;
  private ButtonStyleSet _timelapseBtnStyles;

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
  private Button _mapToggle = null!;
  private Button _playersToggle = null!;
  private Button _logToggle = null!;
  private Button _chatToggle = null!;
  private Button _followToggle = null!;
  private Button _muteToggle = null!;
  private Button _lobbyButton = null!;
  private Button _resignButton = null!;
  private Button _leaveSpectateButton = null!;

  // Scoreboard
  private PanelContainer _scoreboardPanel = null!;
  private ScrollContainer _scoreboardScroll = null!;
  private VBoxContainer _scoreboardList = null!;

  // Minimap
  private MinimapOverlay _minimap = null!;

  // Activity log
  private PanelContainer _activityPanel = null!;
  private VBoxContainer _activityList = null!;

  // Chat panel
  private PanelContainer _chatPanel = null!;
  private ScrollContainer _chatScroll = null!;
  private VBoxContainer _chatList = null!;
  private LineEdit _chatInput = null!;

  // Toast
  private PanelContainer _toastPanel = null!;
  private ColorRect _toastAccent = null!;
  private Label _toastLabel = null!;

  // Turn banner
  private Control _turnBannerAnchor = null!;
  private PanelContainer _turnBannerPanel = null!;
  private ColorRect _turnBannerAccent = null!;
  private Label _turnBannerTitle = null!;
  private Label _turnBannerSubtitle = null!;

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
  private Control _cityRewardOverlay = null!;
  private Label _cityRewardTitle = null!;
  private Label _cityRewardSubtitle = null!;
  private Label _rewardCard0Title = null!;
  private Label _rewardCard0Desc = null!;
  private Label _rewardCard1Title = null!;
  private Label _rewardCard1Desc = null!;
  private Control _gameOverOverlay = null!;
  private Label _gameOverTitle = null!;
  private Label _gameOverSubtitle = null!;
  private VBoxContainer _gameOverLeaderboard = null!;
  private ConfirmationDialog _resignDialog = null!;
  private ConfirmationDialog _kickDialog = null!;
  private ConfirmationDialog _breakPeaceDialog = null!;

  public bool IsModalOpen =>
    _built && (_techTree.Visible || _gameOverOverlay.Visible || _cityRewardOverlay.Visible);

  public event Action? OnEndTurnPressed;
  public event Action? OnNextUnitPressed;
  public event Action? OnBackToLobbyPressed;
  public event Action? OnRematchPressed;
  public event Action<bool>? OnFollowToggled;
  public event Action? OnResignConfirmed;
  public event Action? OnSkipOverduePressed;
  public event Action? OnKickOverdueConfirmed;
  public event Action<Vector2I>? OnCapturePressed;
  public event Action<Vector2I, BuildingType>? OnBuildPressed;
  public event Action<Vector2I, TroopType>? OnTrainPressed;
  public event Action<Vector2I, TileActionKind>? OnTileActionPressed;
  public event Action<Vector2I, uint>? OnCityRewardChosen;
  public event Action<string>? OnChatSubmitted;
  public event Action<string>? OnResearchPressed;
  public event Action? OnFocusCapitalPressed;
  public event Action<Vector2I>? OnMinimapJump;
  public event Action<uint, DiplomacyAction>? OnDiplomacyActionPressed;
  public event Action? OnLeaveSpectatePressed;
  public event Action? OnWatchTimelapsePressed;

  public override void _Ready() {
    EnsureBuilt();
  }

  public override void _Process(double delta) {
    if (!_confirmingEndTurn) return;
    if (Time.GetTicksMsec() < _confirmEndTurnUntilMs) return;

    _confirmingEndTurn = false;
    RestoreEndTurnButton();
  }

  public override void _ExitTree() {
    if (_boundSoundManager != null) {
      _boundSoundManager.OnMuteChanged -= HandleMuteChanged;
      _boundSoundManager = null;
    }
    base._ExitTree();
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
    _lastSelectedTile = selectedTile;

    if (!_mapDefaultApplied && state.WorldSize > 0) {
      _mapDefaultApplied = true;
      SetMinimapVisible(state.WorldSize >= 14);
    } else if (_minimap.Visible) {
      _minimap.Refresh(state, selectedTile);
    }

    RefreshTopBar(state);
    if (!state.IsSpectator && state.MyPlayer is { } me) {
      _notifiedPeaceOffers.RemoveWhere(id => !me.PendingPeaceFrom.Contains(id));
      foreach (var offererId in me.PendingPeaceFrom) {
        if (!_notifiedPeaceOffers.Add(offererId)) continue;
        var message = $"{PlayerDisplayName(state.GetPlayer(offererId))} offered you Peace! Open Players to respond.";
        var accent = new Color(0.32f, 0.88f, 0.62f);
        ShowToast(message, accent);
        AddActivity(message, accent);
      }
    } else {
      _notifiedPeaceOffers.Clear();
    }

    _scoreboardDirty = true;
    if (_scoreboardPanel.Visible)
      RefreshScoreboard(state);
    RefreshBottomBar(state, selectedTile, hoveredTile, hoveredAttack, reachableTiles);

    if (_techTree.Visible)
      _techTree.Refresh(state);
  }

  public void RefreshHover(
    ClientGameState state,
    Vector2I? selectedTile,
    Vector2I? hoveredTile,
    AttackTargetInfo? hoveredAttack,
    HashSet<Vector2I>? reachableTiles = null) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureBuilt();
    _lastState = state;

    RefreshPreviewBanner(state, selectedTile, hoveredTile, hoveredAttack, reachableTiles);

    if (selectedTile != null) return;

    if (hoveredTile is { } hov && state.IsInside(hov)) {
      RefreshTileBadges(state, hov);
      _tileInfoLabel.Text = DescribeTile(state, hov);
      SetTileInfoColor(1);
    } else {
      RefreshTileBadges(state, null);
      _tileInfoLabel.Text = DEFAULT_TILE_HINT;
      SetTileInfoColor(2);
    }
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
      SetClockColor(0);
      return;
    }

    var span = TimeSpan.FromMilliseconds(remainingMs);
    _clockLabel.Text = span.TotalHours >= 1.0
      ? $"{(int)span.TotalHours:D2}:{span.Minutes:D2}:{span.Seconds:D2}"
      : $"{span.Minutes:D2}:{span.Seconds:D2}";

    var isUrgent = timerMode == 0 && remainingMs < 30_000;
    var colorState = isUrgent
      ? 1
      : clockPlayerId != 0 && _lastState?.MyPlayerId == clockPlayerId
        ? 2
        : 3;
    SetClockColor(colorState);
  }

  private void SetClockColor(int colorState) {
    if (colorState == _lastClockColorState) return;
    _lastClockColorState = colorState;
    _clockLabel.AddThemeColorOverride("font_color", colorState switch {
      0 => COLOR_CLOCK_OVERDUE,
      1 => COLOR_CLOCK_URGENT,
      2 => COLOR_CLOCK_MINE,
      _ => COLOR_CLOCK_OTHER,
    });
  }

  private void SetPreviewColor(int colorState) {
    if (colorState == _lastPreviewColorState) return;
    _lastPreviewColorState = colorState;
    _combatPreviewLabel.AddThemeColorOverride("font_color", colorState switch {
      0 => COLOR_PREVIEW_CONVERT,
      1 => COLOR_PREVIEW_ATTACK,
      2 => COLOR_PREVIEW_NAVAL,
      _ => COLOR_PREVIEW_RUIN,
    });
  }

  private void SetTileInfoColor(int colorState) {
    if (colorState == _lastTileInfoColorState) return;
    _lastTileInfoColorState = colorState;
    _tileInfoLabel.AddThemeColorOverride("font_color", colorState switch {
      0 => COLOR_TILE_INFO_SELECTED,
      1 => COLOR_TILE_INFO_HOVER,
      _ => COLOR_TILE_INFO_IDLE,
    });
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

  public void ShowTurnBanner(string title, string subtitle, Color accent) {
    EnsureBuilt();
    _turnBannerTween?.Kill();
    _turnBannerTitle.Text = title;
    _turnBannerSubtitle.Text = subtitle;
    _turnBannerAccent.Color = accent;
    _turnBannerTitle.AddThemeColorOverride("font_color", accent.Lightened(0.25f));
    _turnBannerAnchor.OffsetTop = 104;
    _turnBannerAnchor.OffsetBottom = 194;
    _turnBannerPanel.Visible = true;
    _turnBannerPanel.Modulate = new Color(1f, 1f, 1f, 0f);

    _turnBannerTween = CreateTween();
    _turnBannerTween.SetParallel(true);
    _turnBannerTween.TweenProperty(_turnBannerPanel, "modulate:a", 1f, TURN_BANNER_FADE_IN_SECONDS)
      .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    _turnBannerTween.TweenProperty(_turnBannerAnchor, "offset_top", 122f, TURN_BANNER_FADE_IN_SECONDS)
      .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    _turnBannerTween.TweenProperty(_turnBannerAnchor, "offset_bottom", 212f, TURN_BANNER_FADE_IN_SECONDS)
      .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    _turnBannerTween.Chain();
    _turnBannerTween.TweenInterval(TURN_BANNER_HOLD_SECONDS);
    _turnBannerTween.TweenProperty(_turnBannerPanel, "modulate:a", 0f, TURN_BANNER_FADE_OUT_SECONDS)
      .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    _turnBannerTween.TweenCallback(Callable.From(() => _turnBannerPanel.Visible = false));
  }

  public void AddActivity(string message, Color? accent = null) {
    EnsureBuilt();
    _activityLog.Add((message, accent ?? new Color(0.38f, 0.74f, 0.98f)));
    while (_activityLog.Count > MAX_ACTIVITY_ITEMS)
      _activityLog.RemoveAt(0);
    RefreshActivityLog();
  }

  public void AddChatMessage(string sender, string text, Color color) {
    EnsureBuilt();

    var row = new HBoxContainer {
      SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    row.AddThemeConstantOverride("separation", 6);

    var dot = new ColorRect {
      CustomMinimumSize = new Vector2(6, 6),
      Color = color,
      SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    row.AddChild(dot);

    var senderLbl = MakeHudLabel($"{sender}:", 12, color.Lightened(0.22f));
    senderLbl.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
    row.AddChild(senderLbl);

    var msgLbl = MakeHudLabel(text, 12, new Color(0.92f, 0.95f, 1.0f));
    msgLbl.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
    msgLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    row.AddChild(msgLbl);

    _chatList.AddChild(row);
    while (_chatList.GetChildCount() > MAX_CHAT_MESSAGES) {
      var oldest = _chatList.GetChild(0);
      _chatList.RemoveChild(oldest);
      oldest.QueueFree();
    }

    if (!_chatPanel.Visible) {
      _unreadChatCount++;
      _chatToggle.Text = $"Chat ({_unreadChatCount})";
      ApplyButtonStyleSet(_chatToggle, _chatUnreadStyles);
    } else {
      Callable.From(ScrollChatToBottom).CallDeferred();
    }
  }

  public void ShowCityRewardModal(Vector2I cityPos, string cityName, int level) {
    EnsureBuilt();
    if (_gameOverOverlay.Visible) return;

    _pendingRewardPos = cityPos;
    _cityRewardTitle.Text = $"City Reached Level {level}!";
    _cityRewardSubtitle.Text = $"{cityName} — Choose a city upgrade";

    var (t0, d0, t1, d1) = level switch {
      2 => ("Workshop", "+1★/turn forever", "Explorer", "15-step fog scout"),
      3 => ("City Wall", "4× Fortify Defense", "Resources", "+5 Stars now"),
      4 => ("Border Growth", "Expand to 5×5", "Population", "+3 Population now"),
      _ => ("Super Unit", "Spawn Giant", "Park", "+1★/turn & +200 pts"),
    };

    _rewardCard0Title.Text = t0;
    _rewardCard0Desc.Text = d0;
    _rewardCard1Title.Text = t1;
    _rewardCard1Desc.Text = d1;
    _cityRewardOverlay.Visible = true;
  }

  public void CloseCityRewardModal() {
    EnsureBuilt();
    _cityRewardOverlay.Visible = false;
  }

  public void ShowGameOver(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureBuilt();
    _lastState = state;
    _techTree.Close();
    _cityRewardOverlay.Visible = false;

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

  public void ToggleMinimap() {
    EnsureBuilt();
    SoundManager.Instance?.PlayClick();
    SetMinimapVisible(!_minimap.Visible);
  }

  private void SetMinimapVisible(bool visible) {
    _minimap.Visible = visible;
    _mapToggle.SetPressedNoSignal(visible);
    UpdateScoreboardPlacement();
    if (visible && _lastState != null)
      _minimap.Refresh(_lastState, _lastSelectedTile);
  }

  private void EnsureBuilt() {
    if (_built) return;
    _built = true;
    Layer = 10;

    InitStyleCache();
    BuildTopBar();
    BuildScoreboard();
    BuildMinimap();
    BuildActivityLog();
    BuildChatPanel();
    BuildToast();
    BuildTurnBanner();
    BuildBottomBar();
    BuildTechTree();
    BuildCityRewardModal();
    BuildGameOverOverlay();
    BuildDialogs();

    _boundSoundManager = SoundManager.Instance;
    if (_boundSoundManager != null)
      _boundSoundManager.OnMuteChanged += HandleMuteChanged;
    HandleMuteChanged(_boundSoundManager?.Muted ?? false);
    HandleFollowToggled(true);
  }

  private void InitStyleCache() {
    _turnOverStyle = MakeBox(
      new Color(0.16f, 0.18f, 0.24f, 0.95f),
      new Color(0.42f, 0.46f, 0.56f, 0.80f),
      14, 1, 12, 4);
    _turnMineStyle = MakeBox(
      new Color(0.08f, 0.24f, 0.16f, 0.95f),
      new Color(0.28f, 0.78f, 0.48f, 0.90f),
      14, 1, 12, 4);
    _turnOtherStyle = MakeBox(
      new Color(0.24f, 0.18f, 0.08f, 0.95f),
      new Color(0.82f, 0.58f, 0.20f, 0.85f),
      14, 1, 12, 4);
    _turnBannerStyle = MakeBox(
      Color.FromHtml("#0C1424") with { A = 0.94f },
      new Color(0.28f, 0.40f, 0.58f, 0.85f),
      14, 1, 0, 0);
    _turnBannerStyle.ShadowColor = new Color(0f, 0f, 0f, 0.50f);
    _turnBannerStyle.ShadowSize = 16;

    _nextUnitDisabledStyles = MakeButtonStyles(
      new Color(0.13f, 0.15f, 0.21f, 0.86f),
      new Color(0.13f, 0.15f, 0.21f, 0.86f),
      new Color(0.13f, 0.15f, 0.21f, 0.86f),
      new Color(0.11f, 0.13f, 0.19f, 0.84f),
      new Color(0.26f, 0.30f, 0.40f, 0.60f),
      new Color(0.22f, 0.26f, 0.35f, 0.52f), 12, 2, 10, 6);
    _nextUnitActiveStyles = MakeButtonStyles(
      new Color(0.16f, 0.22f, 0.42f, 0.96f),
      new Color(0.22f, 0.30f, 0.56f, 1.0f),
      new Color(0.12f, 0.17f, 0.34f, 1.0f),
      new Color(0.13f, 0.15f, 0.21f, 0.84f),
      new Color(0.44f, 0.58f, 0.96f, 0.90f),
      new Color(0.26f, 0.30f, 0.40f, 0.60f), 12, 2, 10, 6);

    _endTurnDisabledStyles = MakeButtonStyles(
      new Color(0.14f, 0.16f, 0.22f, 0.88f),
      new Color(0.14f, 0.16f, 0.22f, 0.88f),
      new Color(0.14f, 0.16f, 0.22f, 0.88f),
      new Color(0.12f, 0.14f, 0.20f, 0.86f),
      new Color(0.28f, 0.32f, 0.42f, 0.65f),
      new Color(0.24f, 0.28f, 0.38f, 0.55f), 12, 2, 16, 8);
    _endTurnReadyStyles = MakeButtonStyles(
      new Color(0.12f, 0.58f, 0.34f, 0.98f),
      new Color(0.16f, 0.68f, 0.40f, 1.0f),
      new Color(0.09f, 0.46f, 0.26f, 1.0f),
      new Color(0.12f, 0.58f, 0.34f, 0.60f),
      new Color(0.46f, 0.96f, 0.66f, 0.95f),
      new Color(0.32f, 0.68f, 0.46f, 0.55f), 12, 2, 16, 8);
    _endTurnUnactedStyles = MakeButtonStyles(
      new Color(0.12f, 0.42f, 0.60f, 0.98f),
      new Color(0.16f, 0.52f, 0.72f, 1.0f),
      new Color(0.09f, 0.34f, 0.50f, 1.0f),
      new Color(0.12f, 0.42f, 0.60f, 0.60f),
      new Color(0.38f, 0.78f, 0.96f, 0.92f),
      new Color(0.26f, 0.54f, 0.70f, 0.55f), 12, 2, 16, 8);
    _endTurnConfirmStyles = MakeButtonStyles(
      new Color(0.56f, 0.36f, 0.08f, 0.98f),
      new Color(0.68f, 0.46f, 0.12f, 1.0f),
      new Color(0.46f, 0.28f, 0.06f, 1.0f),
      new Color(0.36f, 0.26f, 0.10f, 0.60f),
      new Color(0.99f, 0.80f, 0.28f, 0.96f),
      new Color(0.62f, 0.50f, 0.22f, 0.55f), 12, 2, 10, 8);

    var followOnBg = new Color(0.11f, 0.22f, 0.30f, 0.92f);
    var followOnBorder = new Color(0.30f, 0.62f, 0.80f, 0.78f);
    _followOnStyles = MakeButtonStyles(
      followOnBg, followOnBg.Lightened(0.14f), followOnBg.Darkened(0.12f), followOnBg.Darkened(0.30f),
      followOnBorder, followOnBorder.Darkened(0.30f), 7, 1, 6, 4);

    var followOffBg = new Color(0.12f, 0.14f, 0.20f, 0.90f);
    var followOffBorder = new Color(0.30f, 0.36f, 0.48f, 0.65f);
    _followOffStyles = MakeButtonStyles(
      followOffBg, followOffBg.Lightened(0.14f), followOffBg.Darkened(0.12f), followOffBg.Darkened(0.30f),
      followOffBorder, followOffBorder.Darkened(0.30f), 7, 1, 6, 4);

    var muteOnBg = new Color(0.11f, 0.16f, 0.26f, 0.92f);
    var muteOnBorder = new Color(0.30f, 0.42f, 0.60f, 0.72f);
    _muteOnStyles = MakeButtonStyles(
      muteOnBg, muteOnBg.Lightened(0.14f), muteOnBg.Darkened(0.12f), muteOnBg.Darkened(0.30f),
      muteOnBorder, muteOnBorder.Darkened(0.30f), 7, 1, 6, 4);

    var muteOffBg = new Color(0.28f, 0.12f, 0.15f, 0.92f);
    var muteOffBorder = new Color(0.74f, 0.30f, 0.34f, 0.78f);
    _muteOffStyles = MakeButtonStyles(
      muteOffBg, muteOffBg.Lightened(0.14f), muteOffBg, muteOffBg.Darkened(0.30f),
      muteOffBorder, muteOffBorder.Darkened(0.30f), 7, 1, 6, 4);

    _captureBtnStyles = MakeButtonStyles(
      new Color(0.56f, 0.38f, 0.08f, 0.98f),
      new Color(0.68f, 0.48f, 0.12f, 1.0f),
      new Color(0.46f, 0.30f, 0.06f, 1.0f),
      new Color(0.18f, 0.20f, 0.24f, 0.80f),
      new Color(0.98f, 0.78f, 0.28f, 0.95f),
      new Color(0.32f, 0.34f, 0.40f, 0.60f), 8, 2, 12, 4);
    _buildBtnStyles = MakeButtonStyles(
      new Color(0.12f, 0.28f, 0.22f, 0.96f),
      new Color(0.16f, 0.38f, 0.30f, 1.0f),
      new Color(0.10f, 0.22f, 0.18f, 1.0f),
      new Color(0.10f, 0.13f, 0.18f, 0.85f),
      new Color(0.32f, 0.82f, 0.56f, 0.92f),
      new Color(0.24f, 0.28f, 0.36f, 0.55f), 8, 2, 10, 4);
    _trainBtnStyles = MakeButtonStyles(
      new Color(0.14f, 0.24f, 0.42f, 0.96f),
      new Color(0.20f, 0.34f, 0.56f, 1.0f),
      new Color(0.11f, 0.19f, 0.34f, 1.0f),
      new Color(0.10f, 0.13f, 0.18f, 0.85f),
      new Color(0.36f, 0.70f, 0.98f, 0.92f),
      new Color(0.24f, 0.28f, 0.36f, 0.55f), 8, 2, 10, 4);
    _tileActionBtnStyles = MakeButtonStyles(
      new Color(0.22f, 0.15f, 0.30f, 0.96f),
      new Color(0.32f, 0.22f, 0.42f, 1.0f),
      new Color(0.17f, 0.11f, 0.24f, 1.0f),
      new Color(0.12f, 0.12f, 0.18f, 0.85f),
      new Color(0.84f, 0.58f, 0.94f, 0.92f),
      new Color(0.30f, 0.28f, 0.38f, 0.55f), 8, 2, 10, 4);

    var chatNormalBg = new Color(0.11f, 0.16f, 0.26f, 0.92f);
    var chatNormalBorder = new Color(0.30f, 0.42f, 0.60f, 0.72f);
    _chatNormalStyles = MakeButtonStyles(
      chatNormalBg, chatNormalBg.Lightened(0.14f), chatNormalBg.Darkened(0.12f), chatNormalBg.Darkened(0.30f),
      chatNormalBorder, chatNormalBorder.Darkened(0.30f), 7, 1, 6, 4);

    var chatUnreadBg = new Color(0.46f, 0.30f, 0.08f, 0.96f);
    var chatUnreadBorder = new Color(0.98f, 0.76f, 0.26f, 0.95f);
    _chatUnreadStyles = MakeButtonStyles(
      chatUnreadBg, chatUnreadBg.Lightened(0.14f), chatUnreadBg.Darkened(0.12f), chatUnreadBg.Darkened(0.30f),
      chatUnreadBorder, chatUnreadBorder.Darkened(0.30f), 7, 1, 6, 4);

    _chatSendStyles = MakeButtonStyles(
      new Color(0.14f, 0.34f, 0.58f, 0.96f),
      new Color(0.18f, 0.42f, 0.70f, 1.0f),
      new Color(0.10f, 0.26f, 0.46f, 1.0f),
      new Color(0.12f, 0.14f, 0.20f, 0.85f),
      new Color(0.38f, 0.68f, 0.96f, 0.90f),
      new Color(0.24f, 0.28f, 0.38f, 0.55f), 7, 1, 10, 4);

    _chatPanelStyle = MakeBox(
      new Color(0.06f, 0.09f, 0.15f, 0.94f),
      new Color(0.26f, 0.36f, 0.52f, 0.82f), 10, 1, 12, 10);
    _chatPanelStyle.ShadowColor = new Color(0f, 0f, 0f, 0.42f);
    _chatPanelStyle.ShadowSize = 10;

    _chatInputStyle = MakeBox(
      new Color(0.09f, 0.13f, 0.21f, 0.96f),
      new Color(0.30f, 0.42f, 0.62f, 0.85f), 6, 1, 8, 4);

    _rewardModalStyle = MakeBox(
      new Color(0.07f, 0.10f, 0.17f, 0.97f),
      new Color(0.84f, 0.68f, 0.28f, 0.88f), 16, 2, 28, 24);
    _rewardModalStyle.ShadowColor = new Color(0f, 0f, 0f, 0.62f);
    _rewardModalStyle.ShadowSize = 24;

    _rewardCardStyles = MakeButtonStyles(
      new Color(0.12f, 0.18f, 0.30f, 0.96f),
      new Color(0.18f, 0.26f, 0.42f, 1.0f),
      new Color(0.09f, 0.14f, 0.24f, 1.0f),
      new Color(0.10f, 0.12f, 0.18f, 0.80f),
      new Color(0.46f, 0.58f, 0.78f, 0.85f),
      new Color(0.26f, 0.30f, 0.40f, 0.55f), 12, 2, 14, 12);
    _rewardCardStyles.Hover.BorderColor = new Color(0.99f, 0.80f, 0.28f, 0.98f);
    _rewardCardStyles.Pressed.BorderColor = new Color(0.99f, 0.80f, 0.28f, 0.98f);

    _rewardLaterStyles = MakeButtonStyles(
      new Color(0.14f, 0.18f, 0.26f, 0.94f),
      new Color(0.20f, 0.26f, 0.38f, 1.0f),
      new Color(0.11f, 0.14f, 0.22f, 1.0f),
      new Color(0.10f, 0.12f, 0.18f, 0.80f),
      new Color(0.36f, 0.44f, 0.60f, 0.80f),
      new Color(0.24f, 0.28f, 0.38f, 0.55f), 8, 1, 14, 6);

    _badgeGoldStyle = MakeBox(
      new Color(0.36f, 0.27f, 0.06f, 0.95f),
      new Color(0.98f, 0.78f, 0.28f, 0.92f),
      8, 1, 8, 2);
    _badgeEmeraldStyle = MakeBox(
      new Color(0.08f, 0.28f, 0.18f, 0.95f),
      new Color(0.28f, 0.82f, 0.52f, 0.90f),
      8, 1, 8, 2);
    _badgeSteelStyle = MakeBox(
      new Color(0.10f, 0.20f, 0.34f, 0.95f),
      new Color(0.42f, 0.66f, 0.94f, 0.90f),
      8, 1, 8, 2);
    _badgeAmberStyle = MakeBox(
      new Color(0.36f, 0.22f, 0.06f, 0.95f),
      new Color(0.96f, 0.68f, 0.22f, 0.92f),
      8, 1, 8, 2);
    _badgeVioletStyle = MakeBox(
      new Color(0.24f, 0.12f, 0.36f, 0.95f),
      new Color(0.78f, 0.46f, 0.98f, 0.92f),
      8, 1, 8, 2);
    _badgeCyanStyle = MakeBox(
      new Color(0.08f, 0.24f, 0.32f, 0.95f),
      new Color(0.28f, 0.78f, 0.96f, 0.92f),
      8, 1, 8, 2);
    _badgeCrimsonStyle = MakeBox(
      new Color(0.36f, 0.12f, 0.14f, 0.95f),
      new Color(0.96f, 0.42f, 0.38f, 0.92f),
      8, 1, 8, 2);
    _badgeIceStyle = MakeBox(
      new Color(0.10f, 0.24f, 0.36f, 0.95f),
      new Color(0.56f, 0.86f, 1.0f, 0.92f),
      8, 1, 8, 2);
    _badgePoisonStyle = MakeBox(
      new Color(0.14f, 0.28f, 0.08f, 0.95f),
      new Color(0.56f, 0.92f, 0.24f, 0.92f),
      8, 1, 8, 2);
    _badgeBotStyle = MakeBox(
      new Color(0.12f, 0.19f, 0.26f, 0.94f),
      new Color(0.42f, 0.62f, 0.74f, 0.85f),
      6, 1, 5, 1);

    _leaderWinnerStyle = MakeBox(
      new Color(0.24f, 0.20f, 0.08f, 0.92f),
      new Color(0.92f, 0.72f, 0.24f, 0.85f),
      8, 1, 12, 7);
    _leaderMeStyle = MakeBox(
      new Color(0.11f, 0.17f, 0.28f, 0.90f),
      new Color(0.22f, 0.30f, 0.44f, 0.55f),
      8, 1, 12, 7);
    _leaderOtherStyle = MakeBox(
      new Color(0.09f, 0.12f, 0.19f, 0.80f),
      new Color(0.22f, 0.30f, 0.44f, 0.55f),
      8, 1, 12, 7);

    _teamPillStyles = [
      MakeBox(new Color(0.10f, 0.24f, 0.40f, 0.95f), new Color(0.36f, 0.68f, 0.98f, 0.90f), 6, 1, 5, 1),
      MakeBox(new Color(0.38f, 0.12f, 0.14f, 0.95f), new Color(0.96f, 0.42f, 0.40f, 0.90f), 6, 1, 5, 1),
      MakeBox(new Color(0.08f, 0.30f, 0.18f, 0.95f), new Color(0.30f, 0.86f, 0.54f, 0.90f), 6, 1, 5, 1),
      MakeBox(new Color(0.36f, 0.26f, 0.06f, 0.95f), new Color(0.98f, 0.78f, 0.28f, 0.90f), 6, 1, 5, 1),
    ];

    _diplomacyNeutralStyle = MakeBox(
      new Color(0.14f, 0.17f, 0.24f, 0.92f),
      new Color(0.38f, 0.44f, 0.56f, 0.75f), 6, 1, 6, 1);
    _diplomacyPeaceStyle = MakeBox(
      new Color(0.08f, 0.28f, 0.18f, 0.95f),
      new Color(0.30f, 0.84f, 0.54f, 0.90f), 6, 1, 6, 1);
    _diplomacyPendingStyle = MakeBox(
      new Color(0.36f, 0.24f, 0.06f, 0.95f),
      new Color(0.96f, 0.72f, 0.24f, 0.90f), 6, 1, 6, 1);
    _diplomacyLockedStyle = MakeBox(
      new Color(0.36f, 0.12f, 0.16f, 0.95f),
      new Color(0.94f, 0.40f, 0.44f, 0.90f), 6, 1, 6, 1);
    _diplomacyEmbassyPillStyle = MakeBox(
      new Color(0.10f, 0.24f, 0.38f, 0.95f),
      new Color(0.38f, 0.72f, 0.98f, 0.90f), 6, 1, 6, 1);

    _diplomacyEmbassyStyles = MakeButtonStyles(
      new Color(0.12f, 0.28f, 0.44f, 0.95f),
      new Color(0.16f, 0.36f, 0.56f, 1.0f),
      new Color(0.09f, 0.22f, 0.36f, 1.0f),
      new Color(0.12f, 0.15f, 0.22f, 0.80f),
      new Color(0.38f, 0.72f, 0.98f, 0.90f),
      new Color(0.28f, 0.32f, 0.42f, 0.55f), 6, 1, 7, 2);
    _diplomacyPeaceStyles = MakeButtonStyles(
      new Color(0.10f, 0.34f, 0.22f, 0.95f),
      new Color(0.14f, 0.44f, 0.28f, 1.0f),
      new Color(0.08f, 0.26f, 0.17f, 1.0f),
      new Color(0.12f, 0.15f, 0.22f, 0.80f),
      new Color(0.32f, 0.86f, 0.56f, 0.90f),
      new Color(0.28f, 0.32f, 0.42f, 0.55f), 6, 1, 7, 2);
    _diplomacyDeclineStyles = MakeButtonStyles(
      new Color(0.24f, 0.18f, 0.22f, 0.95f),
      new Color(0.34f, 0.24f, 0.28f, 1.0f),
      new Color(0.18f, 0.13f, 0.16f, 1.0f),
      new Color(0.12f, 0.15f, 0.22f, 0.80f),
      new Color(0.68f, 0.48f, 0.54f, 0.85f),
      new Color(0.28f, 0.32f, 0.42f, 0.55f), 6, 1, 7, 2);
    _diplomacyBreakStyles = MakeButtonStyles(
      new Color(0.36f, 0.13f, 0.16f, 0.95f),
      new Color(0.46f, 0.17f, 0.20f, 1.0f),
      new Color(0.28f, 0.10f, 0.12f, 1.0f),
      new Color(0.12f, 0.15f, 0.22f, 0.80f),
      new Color(0.92f, 0.38f, 0.42f, 0.90f),
      new Color(0.28f, 0.32f, 0.42f, 0.55f), 6, 1, 7, 2);

    var leaveBg = new Color(0.28f, 0.14f, 0.18f, 0.94f);
    var leaveBorder = new Color(0.78f, 0.34f, 0.38f, 0.82f);
    _leaveSpectateStyles = MakeButtonStyles(
      leaveBg, leaveBg.Lightened(0.14f), leaveBg.Darkened(0.12f), leaveBg.Darkened(0.30f),
      leaveBorder, leaveBorder.Darkened(0.30f), 7, 1, 8, 4);

    _timelapseBtnStyles = MakeButtonStyles(
      new Color(0.30f, 0.20f, 0.54f, 0.98f),
      new Color(0.40f, 0.28f, 0.68f, 1.0f),
      new Color(0.22f, 0.14f, 0.42f, 1.0f),
      new Color(0.18f, 0.22f, 0.28f, 0.80f),
      new Color(0.68f, 0.52f, 0.98f, 0.94f),
      new Color(0.26f, 0.30f, 0.38f, 0.60f), 10, 1, 18, 8);
  }

  private void HandleMuteChanged(bool muted) {
    _muteToggle.SetPressedNoSignal(muted);
    _muteToggle.Text = muted ? "SFX: Off" : "SFX: On";
    ApplyButtonStyleSet(_muteToggle, muted ? _muteOffStyles : _muteOnStyles);
  }

  private void HandleFollowToggled(bool enabled) {
    _followToggle.SetPressedNoSignal(enabled);
    _followToggle.Text = enabled ? "Follow: On" : "Follow: Off";
    ApplyButtonStyleSet(_followToggle, enabled ? _followOnStyles : _followOffStyles);
  }

  private void BuildTopBar() {
    var topBar = new PanelContainer {
      MouseFilter = Control.MouseFilterEnum.Stop,
    };
    var barStyle = MakeBox(new Color(0.05f, 0.07f, 0.12f, 0.90f), new Color(0.22f, 0.30f, 0.44f, 0.65f), 0, 0, 12, 7);
    barStyle.BorderWidthBottom = 1;
    topBar.AddThemeStyleboxOverride("panel", barStyle);
    AddChild(topBar);
    topBar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
    topBar.OffsetBottom = 50;

    var row = new HBoxContainer {
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    row.AddThemeConstantOverride("separation", 8);
    topBar.AddChild(row);

    // Left: Player info, stars, score, cities
    var left = new HBoxContainer {
      MouseFilter = Control.MouseFilterEnum.Ignore,
      SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
    };
    left.AddThemeConstantOverride("separation", 7);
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
    right.AddThemeConstantOverride("separation", 4);
    row.AddChild(right);

    _skipButton = MakeTopButton("Skip", new Color(0.46f, 0.30f, 0.10f, 0.92f), new Color(0.86f, 0.60f, 0.22f, 0.80f));
    _skipButton.TooltipText = "Skip the overdue player's turn";
    _skipButton.Visible = false;
    _skipButton.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      OnSkipOverduePressed?.Invoke();
    };
    right.AddChild(_skipButton);

    _kickButton = MakeTopButton("Kick", new Color(0.46f, 0.14f, 0.16f, 0.92f), new Color(0.86f, 0.32f, 0.32f, 0.80f));
    _kickButton.TooltipText = "Kick the overdue player from this game";
    _kickButton.Visible = false;
    _kickButton.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      _kickDialog.PopupCentered();
    };
    right.AddChild(_kickButton);

    var capitalBtn = MakeTopButton("Capital", new Color(0.11f, 0.16f, 0.26f, 0.92f), new Color(0.30f, 0.42f, 0.60f, 0.72f));
    capitalBtn.TooltipText = "Center camera on your capital";
    capitalBtn.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      OnFocusCapitalPressed?.Invoke();
    };
    right.AddChild(capitalBtn);

    var techBtn = MakeTopButton("Tech Tree", new Color(0.13f, 0.24f, 0.40f, 0.95f), new Color(0.34f, 0.64f, 0.94f, 0.85f));
    techBtn.TooltipText = "Open Technology Tree";
    techBtn.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      if (_lastState != null) ToggleTechTree(_lastState);
    };
    right.AddChild(techBtn);

    _mapToggle = MakeTopButton("Map", new Color(0.11f, 0.16f, 0.26f, 0.92f), new Color(0.30f, 0.42f, 0.60f, 0.72f));
    _mapToggle.ToggleMode = true;
    _mapToggle.TooltipText = "Toggle strategic map (G)";
    _mapToggle.Toggled += pressed => {
      SoundManager.Instance?.PlayClick();
      SetMinimapVisible(pressed);
    };
    right.AddChild(_mapToggle);

    _playersToggle = MakeTopButton("Players", new Color(0.11f, 0.16f, 0.26f, 0.92f), new Color(0.30f, 0.42f, 0.60f, 0.72f));
    _playersToggle.ToggleMode = true;
    _playersToggle.TooltipText = "Toggle scoreboard";
    _playersToggle.Toggled += pressed => {
      SoundManager.Instance?.PlayClick();
      _scoreboardPanel.Visible = pressed;
      if (pressed && _scoreboardDirty && _lastState != null)
        RefreshScoreboard(_lastState);
    };
    right.AddChild(_playersToggle);

    _logToggle = MakeTopButton("Log", new Color(0.11f, 0.16f, 0.26f, 0.92f), new Color(0.30f, 0.42f, 0.60f, 0.72f));
    _logToggle.ToggleMode = true;
    _logToggle.TooltipText = "Toggle recent match activity log";
    _logToggle.Toggled += pressed => {
      SoundManager.Instance?.PlayClick();
      _activityPanel.Visible = pressed;
    };
    right.AddChild(_logToggle);

    _chatToggle = new Button {
      Text = "Chat",
      CustomMinimumSize = new Vector2(0, 30),
      FocusMode = Control.FocusModeEnum.None,
      MouseDefaultCursorShape = Control.CursorShape.PointingHand,
      ToggleMode = true,
      TooltipText = "Toggle in-game chat",
    };
    _chatToggle.AddThemeFontSizeOverride("font_size", 11);
    _chatToggle.AddThemeColorOverride("font_color", new Color(0.92f, 0.96f, 1.0f));
    ApplyButtonStyleSet(_chatToggle, _chatNormalStyles);
    _chatToggle.Toggled += pressed => {
      SoundManager.Instance?.PlayClick();
      _chatPanel.Visible = pressed;
      if (pressed) {
        _unreadChatCount = 0;
        _chatToggle.Text = "Chat";
        ApplyButtonStyleSet(_chatToggle, _chatNormalStyles);
        Callable.From(ScrollChatToBottom).CallDeferred();
      }
    };
    right.AddChild(_chatToggle);

    _followToggle = new Button {
      Text = "Follow: On",
      CustomMinimumSize = new Vector2(0, 30),
      FocusMode = Control.FocusModeEnum.None,
      MouseDefaultCursorShape = Control.CursorShape.PointingHand,
      ToggleMode = true,
      ButtonPressed = true,
      TooltipText = "Auto-follow opponent actions with camera",
    };
    _followToggle.AddThemeFontSizeOverride("font_size", 11);
    _followToggle.AddThemeColorOverride("font_color", new Color(0.92f, 0.96f, 1.0f));
    _followToggle.Toggled += pressed => {
      SoundManager.Instance?.PlayClick();
      HandleFollowToggled(pressed);
      OnFollowToggled?.Invoke(pressed);
    };
    right.AddChild(_followToggle);

    _muteToggle = new Button {
      Text = "SFX: On",
      CustomMinimumSize = new Vector2(0, 30),
      FocusMode = Control.FocusModeEnum.None,
      MouseDefaultCursorShape = Control.CursorShape.PointingHand,
      ToggleMode = true,
      TooltipText = "Toggle sound effects (M)",
    };
    _muteToggle.AddThemeFontSizeOverride("font_size", 11);
    _muteToggle.AddThemeColorOverride("font_color", new Color(0.92f, 0.96f, 1.0f));
    _muteToggle.Toggled += pressed => {
      if (SoundManager.Instance is { } sound) {
        sound.Muted = pressed;
        if (!pressed) sound.PlayClick();
      } else {
        HandleMuteChanged(pressed);
      }
    };
    right.AddChild(_muteToggle);

    _lobbyButton = MakeTopButton("Lobby", new Color(0.11f, 0.16f, 0.26f, 0.92f), new Color(0.30f, 0.42f, 0.60f, 0.72f));
    _lobbyButton.TooltipText = "Return to lobby without resigning";
    _lobbyButton.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      OnBackToLobbyPressed?.Invoke();
    };
    right.AddChild(_lobbyButton);

    _resignButton = MakeTopButton("Resign", new Color(0.28f, 0.11f, 0.14f, 0.92f), new Color(0.74f, 0.28f, 0.32f, 0.75f));
    _resignButton.TooltipText = "Forfeit this match";
    _resignButton.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      _resignDialog.PopupCentered();
    };
    right.AddChild(_resignButton);

    _leaveSpectateButton = new Button {
      Text = "Leave Spectate",
      CustomMinimumSize = new Vector2(0, 30),
      FocusMode = Control.FocusModeEnum.None,
      MouseDefaultCursorShape = Control.CursorShape.PointingHand,
      TooltipText = "Exit spectator mode and return to lobby",
      Visible = false,
    };
    _leaveSpectateButton.AddThemeFontSizeOverride("font_size", 11);
    _leaveSpectateButton.AddThemeColorOverride("font_color", new Color(0.98f, 0.90f, 0.92f));
    ApplyButtonStyleSet(_leaveSpectateButton, _leaveSpectateStyles);
    _leaveSpectateButton.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      OnLeaveSpectatePressed?.Invoke();
    };
    right.AddChild(_leaveSpectateButton);
  }

  private void BuildScoreboard() {
    _scoreboardPanel = new PanelContainer {
      Visible = false,
      MouseFilter = Control.MouseFilterEnum.Stop,
      CustomMinimumSize = new Vector2(330, 0),
    };
    var style = MakeBox(new Color(0.06f, 0.09f, 0.15f, 0.94f), new Color(0.26f, 0.36f, 0.52f, 0.80f), 10, 1, 12, 10);
    style.ShadowColor = new Color(0f, 0f, 0f, 0.40f);
    style.ShadowSize = 10;
    _scoreboardPanel.AddThemeStyleboxOverride("panel", style);
    AddChild(_scoreboardPanel);
    _scoreboardPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
    _scoreboardPanel.OffsetLeft = -344;
    _scoreboardPanel.OffsetRight = -14;
    _scoreboardPanel.OffsetTop = 58;
    _scoreboardPanel.OffsetBottom = 58;

    var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    box.AddThemeConstantOverride("separation", 6);
    _scoreboardPanel.AddChild(box);

    var header = MakeHudLabel("Players & Diplomacy", 13, new Color(0.86f, 0.92f, 1.0f));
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

  private void BuildMinimap() {
    _minimap = new MinimapOverlay { Visible = false };
    _minimap.OnTileSelected += tile => OnMinimapJump?.Invoke(tile);
    AddChild(_minimap);
    _minimap.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
    _minimap.OffsetLeft = -212;
    _minimap.OffsetRight = -12;
    _minimap.OffsetTop = 58;
    _minimap.OffsetBottom = 258;
  }

  private void UpdateScoreboardPlacement() {
    var estimatedHeight = Math.Max(22,
      _lastScoreboardCount * 24 + _lastScoreboardDiplomacyCount * 30 + Math.Max(0, _lastScoreboardCount - 1) * 6);
    var contentHeight = Math.Max(estimatedHeight, (int)_scoreboardList.GetCombinedMinimumSize().Y);
    if (_minimap.Visible) {
      _scoreboardPanel.OffsetTop = 266;
      _scoreboardPanel.OffsetBottom = 266;
      _scoreboardScroll.CustomMinimumSize = new Vector2(0, Math.Min(contentHeight, 220));
    } else {
      _scoreboardPanel.OffsetTop = 58;
      _scoreboardPanel.OffsetBottom = 58;
      _scoreboardScroll.CustomMinimumSize = new Vector2(0, Math.Min(contentHeight, 340));
    }
    _scoreboardPanel.ResetSize();
  }

  private void BuildActivityLog() {
    _activityPanel = new PanelContainer {
      Visible = false,
      MouseFilter = Control.MouseFilterEnum.Stop,
      CustomMinimumSize = new Vector2(310, 0),
    };
    var style = MakeBox(new Color(0.06f, 0.09f, 0.15f, 0.94f), new Color(0.26f, 0.36f, 0.52f, 0.80f), 10, 1, 12, 10);
    style.ShadowColor = new Color(0f, 0f, 0f, 0.40f);
    style.ShadowSize = 10;
    _activityPanel.AddThemeStyleboxOverride("panel", style);
    AddChild(_activityPanel);
    _activityPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
    _activityPanel.OffsetLeft = 14;
    _activityPanel.OffsetRight = 324;
    _activityPanel.OffsetTop = 58;
    _activityPanel.OffsetBottom = 58;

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

  private void BuildChatPanel() {
    _chatPanel = new PanelContainer {
      Visible = false,
      MouseFilter = Control.MouseFilterEnum.Stop,
    };
    _chatPanel.AddThemeStyleboxOverride("panel", _chatPanelStyle);
    AddChild(_chatPanel);
    _chatPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
    _chatPanel.OffsetLeft = 12;
    _chatPanel.OffsetRight = 352;
    _chatPanel.OffsetTop = -356;
    _chatPanel.OffsetBottom = -176;

    var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    box.AddThemeConstantOverride("separation", 6);
    _chatPanel.AddChild(box);

    var header = MakeHudLabel("Match Chat", 13, new Color(0.86f, 0.92f, 1.0f));
    box.AddChild(header);

    box.AddChild(new ColorRect {
      Color = new Color(0.24f, 0.32f, 0.46f, 0.55f),
      CustomMinimumSize = new Vector2(0, 1),
      MouseFilter = Control.MouseFilterEnum.Ignore,
    });

    _chatScroll = new ScrollContainer {
      HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
      VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
      SizeFlagsVertical = Control.SizeFlags.ExpandFill,
      MouseFilter = Control.MouseFilterEnum.Pass,
    };
    box.AddChild(_chatScroll);

    _chatList = new VBoxContainer {
      SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    _chatList.AddThemeConstantOverride("separation", 4);
    _chatScroll.AddChild(_chatList);

    var inputRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    inputRow.AddThemeConstantOverride("separation", 6);
    box.AddChild(inputRow);

    _chatInput = new LineEdit {
      PlaceholderText = "Chat... (Enter)",
      MaxLength = 200,
      SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
      CustomMinimumSize = new Vector2(0, 30),
    };
    _chatInput.AddThemeFontSizeOverride("font_size", 12);
    _chatInput.AddThemeColorOverride("font_color", new Color(0.94f, 0.96f, 1.0f));
    _chatInput.AddThemeColorOverride("font_placeholder_color", new Color(0.52f, 0.60f, 0.72f));
    _chatInput.AddThemeStyleboxOverride("normal", _chatInputStyle);
    _chatInput.AddThemeStyleboxOverride("focus", _chatInputStyle);
    _chatInput.TextSubmitted += _ => SubmitChat();
    _chatInput.GuiInput += ev => {
      if (ev is InputEventKey { Pressed: true, Keycode: Key.Escape }) {
        _chatInput.ReleaseFocus();
        GetViewport().SetInputAsHandled();
      }
    };
    inputRow.AddChild(_chatInput);

    var sendBtn = new Button {
      Text = "Send",
      CustomMinimumSize = new Vector2(58, 30),
      FocusMode = Control.FocusModeEnum.None,
      MouseDefaultCursorShape = Control.CursorShape.PointingHand,
    };
    sendBtn.AddThemeFontSizeOverride("font_size", 12);
    sendBtn.AddThemeColorOverride("font_color", Colors.White);
    ApplyButtonStyleSet(sendBtn, _chatSendStyles);
    sendBtn.Pressed += SubmitChat;
    inputRow.AddChild(sendBtn);
  }

  private void SubmitChat() {
    var trimmed = _chatInput.Text.Trim();
    if (trimmed.Length == 0) return;
    _chatInput.Text = "";
    SoundManager.Instance?.PlayClick();
    OnChatSubmitted?.Invoke(trimmed);
  }

  private void ScrollChatToBottom() {
    if (_chatScroll.GetVScrollBar() is { } bar)
      _chatScroll.ScrollVertical = (int)bar.MaxValue;
  }

  private void BuildToast() {
    var anchor = new Control {
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    AddChild(anchor);
    anchor.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
    anchor.OffsetTop = 60;
    anchor.OffsetBottom = 110;

    var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    anchor.AddChild(center);
    center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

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

  private void BuildTurnBanner() {
    _turnBannerAnchor = new Control {
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    AddChild(_turnBannerAnchor);
    _turnBannerAnchor.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopWide);
    _turnBannerAnchor.OffsetTop = 122;
    _turnBannerAnchor.OffsetBottom = 212;

    var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    _turnBannerAnchor.AddChild(center);
    center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

    _turnBannerPanel = new PanelContainer {
      Visible = false,
      MouseFilter = Control.MouseFilterEnum.Ignore,
      CustomMinimumSize = new Vector2(320, 0),
    };
    _turnBannerPanel.AddThemeStyleboxOverride("panel", _turnBannerStyle);
    center.AddChild(_turnBannerPanel);

    var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    vbox.AddThemeConstantOverride("separation", 0);
    _turnBannerPanel.AddChild(vbox);

    var accentPad = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    accentPad.AddThemeConstantOverride("margin_left", 12);
    accentPad.AddThemeConstantOverride("margin_right", 12);
    accentPad.AddThemeConstantOverride("margin_top", 1);
    vbox.AddChild(accentPad);

    _turnBannerAccent = new ColorRect {
      CustomMinimumSize = new Vector2(0, 4),
      Color = new Color(0.32f, 0.72f, 0.98f),
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    accentPad.AddChild(_turnBannerAccent);

    var pad = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    pad.AddThemeConstantOverride("margin_left", 24);
    pad.AddThemeConstantOverride("margin_right", 24);
    pad.AddThemeConstantOverride("margin_top", 12);
    pad.AddThemeConstantOverride("margin_bottom", 14);
    vbox.AddChild(pad);

    var textBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    textBox.AddThemeConstantOverride("separation", 3);
    pad.AddChild(textBox);

    _turnBannerTitle = MakeHudLabel("", 24, Colors.White);
    _turnBannerTitle.HorizontalAlignment = HorizontalAlignment.Center;
    textBox.AddChild(_turnBannerTitle);

    _turnBannerSubtitle = MakeHudLabel("", 13, new Color(0.76f, 0.83f, 0.92f));
    _turnBannerSubtitle.HorizontalAlignment = HorizontalAlignment.Center;
    textBox.AddChild(_turnBannerSubtitle);
  }

  private void BuildBottomBar() {
    var bottomMargin = new MarginContainer {
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    bottomMargin.AddThemeConstantOverride("margin_left", 12);
    bottomMargin.AddThemeConstantOverride("margin_right", 12);
    bottomMargin.AddThemeConstantOverride("margin_bottom", 12);
    AddChild(bottomMargin);
    bottomMargin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
    bottomMargin.GrowVertical = Control.GrowDirection.Begin;
    bottomMargin.OffsetTop = -168;
    bottomMargin.OffsetBottom = 0;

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

    _tileInfoLabel = MakeHudLabel(DEFAULT_TILE_HINT, 13, new Color(0.86f, 0.90f, 0.96f));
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
    _nextUnitButton.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      OnNextUnitPressed?.Invoke();
    };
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
    _endTurnButton.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      if (_lastState is { IsMyTurn: true } st && st.UnactedUnitCount > 0) {
        if (!_confirmingEndTurn) {
          _confirmingEndTurn = true;
          _confirmEndTurnUntilMs = Time.GetTicksMsec() + END_TURN_CONFIRM_MS;
          _endTurnButton.Text = $"Confirm End?\n({st.UnactedUnitCount} left)";
          _endTurnButton.AddThemeFontSizeOverride("font_size", 13);
          _endTurnButton.AddThemeColorOverride("font_color", Colors.White);
          _endTurnButton.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
          ApplyButtonStyleSet(_endTurnButton, _endTurnConfirmStyles);
          _lastEndTurnState = 3;
          return;
        }

        _confirmingEndTurn = false;
        RestoreEndTurnButton();
        OnEndTurnPressed?.Invoke();
        return;
      }

      _confirmingEndTurn = false;
      RestoreEndTurnButton();
      OnEndTurnPressed?.Invoke();
    };
    ApplyEndTurnStyle(false, false);
    bar.AddChild(_endTurnButton);
  }

  private void BuildTechTree() {
    _techTree = new TechTreeOverlay();
    _techTree.OnResearchRequested += techId => OnResearchPressed?.Invoke(techId);
    AddChild(_techTree);
    _techTree.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
  }

  private void BuildCityRewardModal() {
    _cityRewardOverlay = new Control {
      Visible = false,
      MouseFilter = Control.MouseFilterEnum.Stop,
    };
    AddChild(_cityRewardOverlay);
    _cityRewardOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

    var backdrop = new ColorRect {
      Color = new Color(0.03f, 0.05f, 0.09f, 0.78f),
      MouseFilter = Control.MouseFilterEnum.Stop,
    };
    _cityRewardOverlay.AddChild(backdrop);
    backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

    var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    _cityRewardOverlay.AddChild(center);
    center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

    var card = new PanelContainer {
      CustomMinimumSize = new Vector2(560, 0),
      MouseFilter = Control.MouseFilterEnum.Stop,
    };
    card.AddThemeStyleboxOverride("panel", _rewardModalStyle);
    center.AddChild(card);

    var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    box.AddThemeConstantOverride("separation", 14);
    card.AddChild(box);

    var headerBox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    headerBox.AddThemeConstantOverride("separation", 4);
    box.AddChild(headerBox);

    _cityRewardTitle = new Label {
      Text = "City Reached Level 2!",
      HorizontalAlignment = HorizontalAlignment.Center,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    _cityRewardTitle.AddThemeFontSizeOverride("font_size", 24);
    _cityRewardTitle.AddThemeColorOverride("font_color", new Color(0.99f, 0.84f, 0.30f));
    headerBox.AddChild(_cityRewardTitle);

    _cityRewardSubtitle = new Label {
      Text = "Choose a city upgrade",
      HorizontalAlignment = HorizontalAlignment.Center,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    _cityRewardSubtitle.AddThemeFontSizeOverride("font_size", 14);
    _cityRewardSubtitle.AddThemeColorOverride("font_color", new Color(0.80f, 0.86f, 0.96f));
    headerBox.AddChild(_cityRewardSubtitle);

    box.AddChild(new ColorRect {
      Color = new Color(0.28f, 0.38f, 0.54f, 0.60f),
      CustomMinimumSize = new Vector2(0, 1),
      MouseFilter = Control.MouseFilterEnum.Ignore,
    });

    var cardsRow = new HBoxContainer {
      Alignment = BoxContainer.AlignmentMode.Center,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    cardsRow.AddThemeConstantOverride("separation", 16);
    box.AddChild(cardsRow);

    cardsRow.AddChild(BuildRewardCard(0, out _rewardCard0Title, out _rewardCard0Desc));
    cardsRow.AddChild(BuildRewardCard(1, out _rewardCard1Title, out _rewardCard1Desc));

    var laterRow = new HBoxContainer {
      Alignment = BoxContainer.AlignmentMode.Center,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    box.AddChild(laterRow);

    var laterBtn = new Button {
      Text = "Decide Later",
      CustomMinimumSize = new Vector2(150, 36),
      MouseDefaultCursorShape = Control.CursorShape.PointingHand,
      FocusMode = Control.FocusModeEnum.None,
    };
    laterBtn.AddThemeFontSizeOverride("font_size", 13);
    laterBtn.AddThemeColorOverride("font_color", new Color(0.88f, 0.92f, 0.98f));
    ApplyButtonStyleSet(laterBtn, _rewardLaterStyles);
    laterBtn.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      CloseCityRewardModal();
    };
    laterRow.AddChild(laterBtn);
  }

  private Button BuildRewardCard(uint choice, out Label titleLabel, out Label descLabel) {
    var btn = new Button {
      CustomMinimumSize = new Vector2(244, 112),
      MouseDefaultCursorShape = Control.CursorShape.PointingHand,
      FocusMode = Control.FocusModeEnum.None,
    };
    ApplyButtonStyleSet(btn, _rewardCardStyles);

    var pad = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    pad.AddThemeConstantOverride("margin_left", 14);
    pad.AddThemeConstantOverride("margin_right", 14);
    pad.AddThemeConstantOverride("margin_top", 12);
    pad.AddThemeConstantOverride("margin_bottom", 12);
    btn.AddChild(pad);
    pad.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

    var textBox = new VBoxContainer {
      Alignment = BoxContainer.AlignmentMode.Center,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    textBox.AddThemeConstantOverride("separation", 8);
    pad.AddChild(textBox);

    titleLabel = new Label {
      Text = "",
      HorizontalAlignment = HorizontalAlignment.Center,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    titleLabel.AddThemeFontSizeOverride("font_size", 17);
    titleLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.95f, 0.78f));
    textBox.AddChild(titleLabel);

    descLabel = new Label {
      Text = "",
      HorizontalAlignment = HorizontalAlignment.Center,
      AutowrapMode = TextServer.AutowrapMode.WordSmart,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    descLabel.AddThemeFontSizeOverride("font_size", 13);
    descLabel.AddThemeColorOverride("font_color", new Color(0.80f, 0.87f, 0.96f));
    textBox.AddChild(descLabel);

    btn.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      CloseCityRewardModal();
      OnCityRewardChosen?.Invoke(_pendingRewardPos, choice);
    };
    return btn;
  }

  private void BuildGameOverOverlay() {
    _gameOverOverlay = new Control {
      Visible = false,
      MouseFilter = Control.MouseFilterEnum.Stop,
    };
    AddChild(_gameOverOverlay);
    _gameOverOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

    var backdrop = new ColorRect {
      Color = new Color(0.03f, 0.05f, 0.09f, 0.84f),
      MouseFilter = Control.MouseFilterEnum.Stop,
    };
    _gameOverOverlay.AddChild(backdrop);
    backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

    var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    _gameOverOverlay.AddChild(center);
    center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

    var card = new PanelContainer {
      CustomMinimumSize = new Vector2(580, 0),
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

    var actionsRow = new HBoxContainer {
      Alignment = BoxContainer.AlignmentMode.Center,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    actionsRow.AddThemeConstantOverride("separation", 14);
    box.AddChild(actionsRow);

    var rematchBtn = new Button {
      Text = "Rematch",
      CustomMinimumSize = new Vector2(180, 44),
      MouseDefaultCursorShape = Control.CursorShape.PointingHand,
      FocusMode = Control.FocusModeEnum.None,
    };
    rematchBtn.AddThemeFontSizeOverride("font_size", 15);
    rematchBtn.AddThemeColorOverride("font_color", Colors.White);
    ApplyButtonStyles(rematchBtn,
      new Color(0.12f, 0.56f, 0.34f, 0.98f),
      new Color(0.16f, 0.68f, 0.42f, 1.0f),
      new Color(0.09f, 0.44f, 0.26f, 1.0f),
      new Color(0.18f, 0.22f, 0.28f, 0.80f),
      new Color(0.42f, 0.94f, 0.64f, 0.94f),
      new Color(0.26f, 0.30f, 0.38f, 0.60f), 10, 1, 18, 8);
    rematchBtn.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      OnRematchPressed?.Invoke();
    };
    actionsRow.AddChild(rematchBtn);

    var timelapseBtn = new Button {
      Text = "Watch Timelapse",
      CustomMinimumSize = new Vector2(170, 44),
      MouseDefaultCursorShape = Control.CursorShape.PointingHand,
      FocusMode = Control.FocusModeEnum.None,
    };
    timelapseBtn.AddThemeFontSizeOverride("font_size", 15);
    timelapseBtn.AddThemeColorOverride("font_color", Colors.White);
    ApplyButtonStyleSet(timelapseBtn, _timelapseBtnStyles);
    timelapseBtn.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      OnWatchTimelapsePressed?.Invoke();
    };
    actionsRow.AddChild(timelapseBtn);

    var backBtn = new Button {
      Text = "Back to Lobby",
      CustomMinimumSize = new Vector2(180, 44),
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
    backBtn.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      OnBackToLobbyPressed?.Invoke();
    };
    actionsRow.AddChild(backBtn);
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

    _breakPeaceDialog = new ConfirmationDialog {
      Title = "Break Peace Treaty",
      DialogText = "Breaking peace evicts your troops from their territory and locks attacks for 1 turn!",
      OkButtonText = "Break Peace",
    };
    _breakPeaceDialog.Confirmed += () => {
      if (_pendingBreakPeaceTargetId != 0)
        OnDiplomacyActionPressed?.Invoke(_pendingBreakPeaceTargetId, DiplomacyAction.BreakPeace);
      _pendingBreakPeaceTargetId = 0;
    };
    AddChild(_breakPeaceDialog);
  }

  private void RefreshTopBar(ClientGameState state) {
    if (state.IsSpectator) {
      _myColorDot.Color = TechCatalog.PlayerColor(0);
      _myNameLabel.Text = state.SpectatorDelayed ? "SPECTATING (2T DELAY)" : "SPECTATING";
      _starsLabel.Text = "★ —";
      _scoreLabel.Text = "Score: —";
      _citiesLabel.Text = "Cities: —";
      _leaveSpectateButton.Visible = true;
      _resignButton.Visible = false;
      _lobbyButton.Visible = false;
    } else {
      _leaveSpectateButton.Visible = false;
      _resignButton.Visible = true;
      _lobbyButton.Visible = true;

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
    }

    var turnPart = state.MaxTurns > 0 ? $"Turn {state.Turn}/{state.MaxTurns}" : $"Turn {state.Turn}";
    int badgeState;
    if (state.IsSpectator) {
      badgeState = state.Over ? 0 : 2;
      _turnLabel.Text = state.Over
        ? $"{turnPart} • GAME OVER"
        : state.SpectatorDelayed
          ? $"{turnPart} • SPECTATING (2T DELAY)"
          : $"{turnPart} • SPECTATING";
    } else if (state.Over) {
      badgeState = 0;
      _turnLabel.Text = $"{turnPart} • GAME OVER";
    } else if (state.IsMyTurn) {
      badgeState = 1;
      _turnLabel.Text = $"{turnPart} • YOUR TURN";
    } else {
      badgeState = 2;
      var currentName = PlayerDisplayName(state.CurrentPlayer);
      _turnLabel.Text = $"{turnPart} • {currentName}'s Turn";
    }

    if (badgeState != _lastTurnBadgeState) {
      _lastTurnBadgeState = badgeState;
      switch (badgeState) {
        case 0:
          _turnLabel.AddThemeColorOverride("font_color", new Color(0.88f, 0.90f, 0.96f));
          _turnBadge.AddThemeStyleboxOverride("panel", _turnOverStyle);
          break;
        case 1:
          _turnLabel.AddThemeColorOverride("font_color", new Color(0.42f, 0.96f, 0.62f));
          _turnBadge.AddThemeStyleboxOverride("panel", _turnMineStyle);
          break;
        default:
          _turnLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.76f, 0.34f));
          _turnBadge.AddThemeStyleboxOverride("panel", _turnOtherStyle);
          break;
      }
    }
  }

  private void RefreshScoreboard(ClientGameState state) {
    _scoreboardDirty = false;
    ClearChildren(_scoreboardList);
    var ranked = SortedPlayers(state);
    var diplomacyRows = 0;
    var showDiplomacy = !state.IsSpectator && state.MyPlayerId != 0 && !state.Over;

    foreach (var p in ranked) {
      var itemBox = new VBoxContainer {
        SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        MouseFilter = Control.MouseFilterEnum.Ignore,
      };
      itemBox.AddThemeConstantOverride("separation", 3);

      var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
      row.AddThemeConstantOverride("separation", 6);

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

      if (MakeTeamPill(p.TeamId) is { } teamPill)
        row.AddChild(teamPill);

      if (MakeBotPill(p.IsBot, p.BotDifficulty) is { } botPill)
        row.AddChild(botPill);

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
      scoreLbl.CustomMinimumSize = new Vector2(40, 0);
      scoreLbl.HorizontalAlignment = HorizontalAlignment.Right;
      row.AddChild(scoreLbl);

      itemBox.AddChild(row);

      if (showDiplomacy && p.Alive && p.PlayerId != state.MyPlayerId &&
          !state.AreTeammates(state.MyPlayerId, p.PlayerId)) {
        diplomacyRows++;
        var diplomacyRow = new HFlowContainer {
          SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
          MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        diplomacyRow.AddThemeConstantOverride("h_separation", 4);
        diplomacyRow.AddThemeConstantOverride("v_separation", 3);

        var spacer = new Control {
          CustomMinimumSize = new Vector2(18, 1),
          MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        diplomacyRow.AddChild(spacer);

        if (state.AreAllies(state.MyPlayerId, p.PlayerId))
          diplomacyRow.AddChild(MakeSmallPill("Peace", _diplomacyPeaceStyle, COLOR_DIPLOMACY_PEACE_FONT));
        else if (state.HasPendingPeaceFrom(state.MyPlayerId, p.PlayerId) ||
                 state.HasPendingPeaceFrom(p.PlayerId, state.MyPlayerId))
          diplomacyRow.AddChild(MakeSmallPill("Peace Offered", _diplomacyPendingStyle, COLOR_DIPLOMACY_PENDING_FONT));
        else if (state.IsAttackLocked(state.MyPlayerId, p.PlayerId))
          diplomacyRow.AddChild(MakeSmallPill("Attack Locked", _diplomacyLockedStyle, COLOR_DIPLOMACY_LOCKED_FONT));
        else
          diplomacyRow.AddChild(MakeSmallPill("Neutral", _diplomacyNeutralStyle, COLOR_DIPLOMACY_NEUTRAL_FONT));

        if (state.HasEmbassy(state.MyPlayerId, p.PlayerId))
          diplomacyRow.AddChild(MakeSmallPill("Embassy", _diplomacyEmbassyPillStyle, COLOR_DIPLOMACY_EMBASSY_FONT));

        var targetId = p.PlayerId;
        if (state.CanEstablishEmbassy(targetId)) {
          diplomacyRow.AddChild(MakeDiplomacyButton("Embassy (5★)", _diplomacyEmbassyStyles, () =>
            OnDiplomacyActionPressed?.Invoke(targetId, DiplomacyAction.EstablishEmbassy)));
        }

        if (state.CanAcceptPeace(targetId)) {
          diplomacyRow.AddChild(MakeDiplomacyButton("Accept Peace", _diplomacyPeaceStyles, () =>
            OnDiplomacyActionPressed?.Invoke(targetId, DiplomacyAction.AcceptPeace)));
          diplomacyRow.AddChild(MakeDiplomacyButton("Decline", _diplomacyDeclineStyles, () =>
            OnDiplomacyActionPressed?.Invoke(targetId, DiplomacyAction.DeclinePeace)));
        } else if (state.CanOfferPeace(targetId)) {
          diplomacyRow.AddChild(MakeDiplomacyButton("Offer Peace", _diplomacyPeaceStyles, () =>
            OnDiplomacyActionPressed?.Invoke(targetId, DiplomacyAction.OfferPeace)));
        }

        if (state.CanBreakPeace(targetId)) {
          diplomacyRow.AddChild(MakeDiplomacyButton("Break Peace", _diplomacyBreakStyles, () => {
            _pendingBreakPeaceTargetId = targetId;
            _breakPeaceDialog.PopupCentered();
          }));
        }

        itemBox.AddChild(diplomacyRow);
      }

      _scoreboardList.AddChild(itemBox);
    }

    // Cap scroll height so large player counts never overlap the minimap or bottom HUD bar on 1280x720.
    _lastScoreboardCount = ranked.Count;
    _lastScoreboardDiplomacyCount = diplomacyRows;
    UpdateScoreboardPlacement();
  }

  private void RefreshPreviewBanner(
    ClientGameState state,
    Vector2I? selectedTile,
    Vector2I? hoveredTile,
    AttackTargetInfo? hoveredAttack,
    HashSet<Vector2I>? reachableTiles) {
    // Contextual preview banner (Infiltrate > Convert > Attack > Embark/Disembark > Ancient Ruin)
    if (selectedTile is { } sel && hoveredTile is { } hov &&
        state.GetInfiltratePreview(sel, hov) is { } infiltrate) {
      _combatPreviewLabel.Text =
        $"Infiltrate — steal {infiltrate.StealStars} stars & spawn {infiltrate.RebelCount} {infiltrate.RebelKind}!";
      SetPreviewColor(0);
      _combatPreviewLabel.Visible = true;
    } else if (TryGetConvertPreview(state, selectedTile, hoveredTile)) {
      _combatPreviewLabel.Text = "✨ Click to CONVERT enemy unit!";
      SetPreviewColor(0);
      _combatPreviewLabel.Visible = true;
    } else if (hoveredAttack is { } atk) {
      var killTag = atk.KillsTarget ? " (KILL!)" : "";
      var fatalTag = atk.KillsAttacker ? " (FATAL!)" : "";
      _combatPreviewLabel.Text =
        $"⚔ Attack preview: deal {atk.ExpectedDamage} dmg{killTag}  •  take {atk.RetaliationDamage} retaliation{fatalTag}";
      SetPreviewColor(1);
      _combatPreviewLabel.Visible = true;
    } else if (TryGetNavalTransitionHint(state, selectedTile, hoveredTile, reachableTiles) is { } navalHint) {
      _combatPreviewLabel.Text = navalHint;
      SetPreviewColor(2);
      _combatPreviewLabel.Visible = true;
    } else if (HasRuinHint(state, selectedTile, hoveredTile)) {
      _combatPreviewLabel.Text = "Ancient Ruin — move a unit here to explore!";
      SetPreviewColor(3);
      _combatPreviewLabel.Visible = true;
    } else {
      _combatPreviewLabel.Visible = false;
    }
  }

  private void RefreshBottomBar(
    ClientGameState state,
    Vector2I? selectedTile,
    Vector2I? hoveredTile,
    AttackTargetInfo? hoveredAttack,
    HashSet<Vector2I>? reachableTiles) {
    RefreshPreviewBanner(state, selectedTile, hoveredTile, hoveredAttack, reachableTiles);

    // Tile badges & summary
    if (selectedTile is { } sel && state.IsInside(sel)) {
      RefreshTileBadges(state, sel);
      _tileInfoLabel.Text = DescribeTile(state, sel);
      SetTileInfoColor(0);
      if (!state.IsSpectator && state.IsTileExplored(sel))
        RebuildActionButtonsIfChanged(state, sel);
      else
        ClearActionButtons();
    } else if (hoveredTile is { } hov && state.IsInside(hov)) {
      RefreshTileBadges(state, hov);
      _tileInfoLabel.Text = DescribeTile(state, hov);
      SetTileInfoColor(1);
      ClearActionButtons();
    } else {
      RefreshTileBadges(state, null);
      _tileInfoLabel.Text = DEFAULT_TILE_HINT;
      SetTileInfoColor(2);
      ClearActionButtons();
    }

    // Next Unit & End Turn buttons
    if (state.IsSpectator) {
      _confirmingEndTurn = false;
      _nextUnitButton.Visible = false;
      _endTurnButton.Visible = false;
      ClearActionButtons();
      return;
    }

    _nextUnitButton.Visible = true;
    _endTurnButton.Visible = true;
    var unactedCount = state.UnactedUnitCount;
    var hasUnacted = unactedCount > 0;
    var nextUnitEnabled = state.IsMyTurn && hasUnacted;
    _nextUnitButton.Disabled = !nextUnitEnabled;
    _nextUnitButton.Text = unactedCount > 0 ? $"Next Unit ({unactedCount})\n[Tab]" : "Next Unit\n[Tab]";
    ApplyNextUnitStyle(nextUnitEnabled);

    if (!state.IsMyTurn || unactedCount == 0)
      _confirmingEndTurn = false;

    _endTurnButton.Disabled = !state.IsMyTurn;
    if (_confirmingEndTurn && unactedCount > 0) {
      _endTurnButton.Text = $"Confirm End?\n({unactedCount} left)";
      if (_lastEndTurnState != 3) {
        _endTurnButton.AddThemeFontSizeOverride("font_size", 13);
        _endTurnButton.AddThemeColorOverride("font_color", Colors.White);
        _endTurnButton.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        ApplyButtonStyleSet(_endTurnButton, _endTurnConfirmStyles);
        _lastEndTurnState = 3;
      }
    } else {
      var expectedState = !state.IsMyTurn ? 0 : !hasUnacted ? 1 : 2;
      if (_lastEndTurnState != expectedState)
        _endTurnButton.AddThemeFontSizeOverride("font_size", 18);
      _endTurnButton.Text = state.Over ? "Game Over" : state.IsMyTurn ? "End Turn" : "Waiting...";
      ApplyEndTurnStyle(state.IsMyTurn, hasUnacted);
    }

    _endTurnButton.TooltipText = state.Over
      ? "The match has ended"
      : !state.IsMyTurn
        ? $"Waiting for {PlayerDisplayName(state.CurrentPlayer)}'s turn"
        : hasUnacted
          ? $"You still have {unactedCount} unit{(unactedCount == 1 ? "" : "s")} that can act"
          : "All units have acted — end your turn!";
  }

  private void RefreshTileBadges(ClientGameState state, Vector2I? pos) {
    var mask = 0UL;
    if (pos is { } p && state.IsInside(p) && state.IsTileExplored(p)) {
      var tile = state.Grid[p];
      if (state.GetCityAt(p) is { Owner: > 0 } city) {
        if (city.Capital) mask |= 1UL << 0;
        else if (city.Connected) mask |= 1UL << 1;
        if (city.Wall) mask |= 1UL << 2;
      }
      if (tile.Ruin) mask |= 1UL << 3;
      mask |= state.GetOverlay(p) switch {
        TileOverlay.Ice => 1UL << 20,
        TileOverlay.Algae => 1UL << 21,
        TileOverlay.Flooded => 1UL << 22,
        TileOverlay.Spores => 1UL << 23,
        _ => 0UL,
      };
      var troop = state.Troops[p];
      if (troop.IsValid()) {
        if (troop.Veteran) mask |= 1UL << 4;
        var statusFlags = state.GetTroopStatus(p);
        if (statusFlags.HasFlag(TroopStatusFlags.Frozen)) mask |= 1UL << 17;
        if (statusFlags.HasFlag(TroopStatusFlags.Poisoned)) mask |= 1UL << 18;
        if (statusFlags.HasFlag(TroopStatusFlags.Boosted)) mask |= 1UL << 19;
        var stats = state.Troops[troop.Type];
        for (var i = 0; i < stats.Skills.Length; i++) {
          mask |= stats.Skills[i] switch {
            Skill.Dash => 1UL << 5,
            Skill.Escape => 1UL << 6,
            Skill.Persist => 1UL << 7,
            Skill.Convert => 1UL << 8,
            Skill.Splash => 1UL << 9,
            Skill.Heal => 1UL << 10,
            Skill.Fortify => 1UL << 11,
            Skill.Scout => 1UL << 12,
            Skill.Surprise => 1UL << 13,
            Skill.AutoFreeze => 1UL << 24,
            Skill.Freeze => 1UL << 25,
            Skill.Skate => 1UL << 26,
            Skill.Boost => 1UL << 27,
            Skill.Poison => 1UL << 28,
            Skill.Explode => 1UL << 29,
            Skill.Eat => 1UL << 30,
            Skill.Creep => 1UL << 31,
            _ => 0UL,
          };
        }
        var defenseCode = ComputeDefenseBadgeCode(state, p, tile, troop, stats);
        mask |= defenseCode << 14;
      }
    }

    if (mask == _lastBadgesMask) return;
    _lastBadgesMask = mask;

    ClearChildren(_tileBadgesRow);
    if ((mask & (1UL << 0)) != 0) AddBadgePill("★ Capital", _badgeGoldStyle, COLOR_BADGE_GOLD_FONT);
    if ((mask & (1UL << 1)) != 0) AddBadgePill("Connected to Capital", _badgeEmeraldStyle, COLOR_BADGE_EMERALD_FONT);
    if ((mask & (1UL << 2)) != 0) AddBadgePill("Walled", _badgeSteelStyle, COLOR_BADGE_STEEL_FONT);
    if ((mask & (1UL << 3)) != 0) AddBadgePill("Ancient Ruin", _badgeAmberStyle, COLOR_BADGE_AMBER_FONT);
    if ((mask & (1UL << 20)) != 0) AddBadgePill("Ice", _badgeIceStyle, COLOR_BADGE_ICE_FONT, "Frozen water — passable on foot, Polar skating");
    if ((mask & (1UL << 21)) != 0) AddBadgePill("Algae", _badgeEmeraldStyle, COLOR_BADGE_EMERALD_FONT, "Passable bridge over water");
    if ((mask & (1UL << 22)) != 0) AddBadgePill("Flooded", _badgeCyanStyle, COLOR_BADGE_CYAN_FONT, "Flooded terrain — Aquarion speed bonus");
    if ((mask & (1UL << 23)) != 0) AddBadgePill("Spores", _badgeVioletStyle, COLOR_BADGE_VIOLET_FONT, "Toxic fungal spores — Cymanti can build Fungi here");
    if ((mask & (1UL << 4)) != 0) AddBadgePill("★ Veteran", _badgeGoldStyle, COLOR_BADGE_GOLD_FONT);
    if ((mask & (1UL << 17)) != 0) AddBadgePill("❄ Frozen", _badgeIceStyle, COLOR_BADGE_ICE_FONT, "Cannot move or attack this turn");
    if ((mask & (1UL << 18)) != 0) AddBadgePill("☣ Poisoned", _badgePoisonStyle, COLOR_BADGE_POISON_FONT, "Reduced defense until healed");
    if ((mask & (1UL << 19)) != 0) AddBadgePill("⚡ Boosted", _badgeGoldStyle, COLOR_BADGE_GOLD_FONT, "+1 movement & +0.5 attack");
    if ((mask & (1UL << 5)) != 0) AddBadgePill("Dash", _badgeCyanStyle, COLOR_BADGE_CYAN_FONT, "Can attack after moving");
    if ((mask & (1UL << 6)) != 0) AddBadgePill("Escape", _badgeCyanStyle, COLOR_BADGE_CYAN_FONT, "Can move after attacking");
    if ((mask & (1UL << 7)) != 0) AddBadgePill("Persist", _badgeCrimsonStyle, COLOR_BADGE_CRIMSON_FONT, "Can attack again after killing an enemy");
    if ((mask & (1UL << 8)) != 0) AddBadgePill("Convert", _badgeVioletStyle, COLOR_BADGE_VIOLET_FONT, "Converts an enemy unit to your side");
    if ((mask & (1UL << 9)) != 0) AddBadgePill("Splash", _badgeCrimsonStyle, COLOR_BADGE_CRIMSON_FONT, "Deals splash damage to adjacent enemies");
    if ((mask & (1UL << 10)) != 0) AddBadgePill("Heal", _badgeEmeraldStyle, COLOR_BADGE_EMERALD_FONT, "Heals adjacent friendly units");
    if ((mask & (1UL << 11)) != 0) AddBadgePill("Fortify", _badgeSteelStyle, COLOR_BADGE_STEEL_FONT, "Gains defense bonus inside friendly cities");
    if ((mask & (1UL << 12)) != 0) AddBadgePill("Scout", _badgeAmberStyle, COLOR_BADGE_AMBER_FONT, "Reveals extra fog around this unit");
    if ((mask & (1UL << 13)) != 0) AddBadgePill("Surprise", _badgeVioletStyle, COLOR_BADGE_VIOLET_FONT, "Enemies cannot retaliate against this unit");
    if ((mask & (1UL << 24)) != 0) AddBadgePill("Auto-Freeze", _badgeIceStyle, COLOR_BADGE_ICE_FONT, "Freezes adjacent water & enemies after moving");
    if ((mask & (1UL << 25)) != 0) AddBadgePill("Freeze", _badgeIceStyle, COLOR_BADGE_ICE_FONT, "Freezes enemy units on attack");
    if ((mask & (1UL << 26)) != 0) AddBadgePill("Skate", _badgeIceStyle, COLOR_BADGE_ICE_FONT, "Moves twice as fast on Ice");
    if ((mask & (1UL << 27)) != 0) AddBadgePill("Boost", _badgeGoldStyle, COLOR_BADGE_GOLD_FONT, "Boosts adjacent friendly units' speed & attack");
    if ((mask & (1UL << 28)) != 0) AddBadgePill("Poison", _badgePoisonStyle, COLOR_BADGE_POISON_FONT, "Poisons enemy units on attack");
    if ((mask & (1UL << 29)) != 0) AddBadgePill("Explode", _badgeCrimsonStyle, COLOR_BADGE_CRIMSON_FONT, "Detonates to damage & poison adjacent enemies");
    if ((mask & (1UL << 30)) != 0) AddBadgePill("Eat", _badgeEmeraldStyle, COLOR_BADGE_EMERALD_FONT, "Grows a new segment after killing an enemy");
    if ((mask & (1UL << 31)) != 0) AddBadgePill("Creep", _badgeVioletStyle, COLOR_BADGE_VIOLET_FONT, "Ignores movement penalties from terrain & enemies");

    switch ((mask >> 14) & 7UL) {
      case 1:
        AddBadgePill("Forest Def ×1.5", _badgeEmeraldStyle, COLOR_BADGE_EMERALD_FONT, "Defense bonus ×1.5 from Forest (Archery)");
        break;
      case 2:
        AddBadgePill("Mountain Def ×1.5", _badgeSteelStyle, COLOR_BADGE_STEEL_FONT, "Defense bonus ×1.5 from Mountain (Climbing)");
        break;
      case 3:
        AddBadgePill("Water Def ×1.5", _badgeCyanStyle, COLOR_BADGE_CYAN_FONT, "Defense bonus ×1.5 from Water (Aquatism)");
        break;
      case 4:
        AddBadgePill("City Def ×1.5", _badgeSteelStyle, COLOR_BADGE_STEEL_FONT, "Defense bonus ×1.5 from Fortify in friendly city");
        break;
      case 5:
        AddBadgePill("Wall Def ×4.0", _badgeGoldStyle, COLOR_BADGE_GOLD_FONT, "Defense bonus ×4.0 from Fortify in walled city");
        break;
    }

    _tileBadgesRow.Visible = mask != 0;
  }

  private static ulong ComputeDefenseBadgeCode(
    ClientGameState state,
    Vector2I pos,
    Tile tile,
    TroopData troop,
    Troop stats) {
    if (stats.Skills.HasSkill(Skill.Fortify)) {
      if (state.GetCityAt(pos) is { } city && city.Owner == (int)troop.Player)
        return city.Wall ? 5UL : 4UL;
    }

    if (tile.Kind == TileKind.Forest && state.HasEffectiveTech(troop.Player, "archery")) return 1UL;
    if (tile.Kind == TileKind.Mountain && state.HasEffectiveTech(troop.Player, TechIds.CLIMBING)) return 2UL;
    if (tile.Kind is TileKind.Water or TileKind.Ocean && state.HasEffectiveTech(troop.Player, "aquatism")) return 3UL;
    return 0UL;
  }

  private void AddBadgePill(string text, StyleBoxFlat style, Color font, string? tooltip = null) {
    var pill = new PanelContainer {
      MouseFilter = tooltip != null ? Control.MouseFilterEnum.Pass : Control.MouseFilterEnum.Ignore,
      TooltipText = tooltip ?? "",
    };
    pill.AddThemeStyleboxOverride("panel", style);
    pill.AddChild(MakeHudLabel(text, 11, font));
    _tileBadgesRow.AddChild(pill);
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
    if (!state.IsTileExplored(sel) || !state.IsTileExplored(hov)) return false;
    var selTroop = state.Troops[sel];
    if (!selTroop.IsValid()) return false;
    var stats = state.Troops[selTroop.Type];
    if (!CanConvertFrom(state, selTroop, stats)) return false;
    var defender = state.Troops[hov];
    if (!defender.IsValid() || defender.Player == selTroop.Player ||
        state.AreAllies(selTroop.Player, defender.Player) ||
        state.IsAttackLocked(selTroop.Player, defender.Player))
      return false;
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
    if (!state.IsTileExplored(sel) || !state.IsTileExplored(hov)) return null;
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
    return pos is { } p && state.IsTileExplored(p) && state.Grid[p].Ruin;
  }

  private void ClearActionButtons() {
    if (!_hasActionsFingerprint && _actionsRow.GetChildCount() == 0) return;
    _hasActionsFingerprint = false;
    ClearChildren(_actionsRow);
    _actionsScroll.Visible = false;
  }

  private void RebuildActionButtonsIfChanged(ClientGameState state, Vector2I pos) {
    var canCapture = state.CanCaptureAt(pos);
    var buildOptions = state.GetBuildOptions(pos);
    var trainOptions = state.GetTrainOptions(pos);
    var tileActions = state.GetTileActionOptions(pos);
    var myPlayer = state.MyPlayer;
    var myStars = myPlayer?.Stars ?? 0;
    var city = state.GetCityAt(pos);
    var hasPendingReward = state.IsMyTurn &&
      city is { } pc &&
      pc.Owner == (int)state.MyPlayerId &&
      pc.PendingRewardLevel >= 2;

    var hc = new HashCode();
    hc.Add(pos.X);
    hc.Add(pos.Y);
    hc.Add(state.IsMyTurn);
    hc.Add(myStars);
    hc.Add(canCapture);
    hc.Add(hasPendingReward);
    hc.Add(buildOptions.Count);
    hc.Add(trainOptions.Count);
    hc.Add(tileActions.Count);
    if (city is { } c) {
      hc.Add(c.Owner);
      hc.Add(c.Level);
      hc.Add(c.Troops);
      hc.Add(c.Wall);
      hc.Add(c.Population);
      hc.Add(c.PendingRewardLevel);
    } else {
      hc.Add(-1);
    }
    if (myPlayer != null) {
      foreach (var tech in myPlayer.ResearchedTechs)
        hc.Add(tech, StringComparer.Ordinal);
    }
    for (var i = 0; i < buildOptions.Count; i++) {
      var b = buildOptions[i];
      hc.Add(b.Type);
      hc.Add(b.Available);
      hc.Add(b.PopulationGain);
      hc.Add(b.DisabledReason);
    }
    for (var i = 0; i < trainOptions.Count; i++) {
      var t = trainOptions[i];
      hc.Add(t.Type);
      hc.Add(t.Available);
      hc.Add(t.DisabledReason);
    }
    for (var i = 0; i < tileActions.Count; i++) {
      var a = tileActions[i];
      hc.Add(a.Action);
      hc.Add(a.Available);
      hc.Add(a.Cost);
      hc.Add(a.DisabledReason);
    }
    var hash = hc.ToHashCode();

    if (_hasActionsFingerprint &&
        hash == _lastActionsHash &&
        pos == _lastActionsPos &&
        buildOptions.Count == _lastActionsBuildCount &&
        trainOptions.Count == _lastActionsTrainCount &&
        tileActions.Count == _lastActionsTileActionCount)
      return;

    _hasActionsFingerprint = true;
    _lastActionsHash = hash;
    _lastActionsPos = pos;
    _lastActionsBuildCount = buildOptions.Count;
    _lastActionsTrainCount = trainOptions.Count;
    _lastActionsTileActionCount = tileActions.Count;
    ClearChildren(_actionsRow);

    var hasAnyGroup = false;

    if (hasPendingReward && city is { } pendingCity) {
      var rewardLevel = pendingCity.PendingRewardLevel;
      var cityName = CityNames.NameFor(state.Grid[pos].Biome, (uint)state.Grid[pos].City, pos);
      var rewardBtn = new Button {
        Text = $"★ Choose Lv.{rewardLevel} Reward",
        CustomMinimumSize = new Vector2(174, 46),
        MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        FocusMode = Control.FocusModeEnum.None,
        TooltipText = $"Choose a Level {rewardLevel} upgrade for {cityName}",
      };
      rewardBtn.AddThemeFontSizeOverride("font_size", 13);
      rewardBtn.AddThemeColorOverride("font_color", new Color(1.0f, 0.96f, 0.80f));
      ApplyButtonStyleSet(rewardBtn, _captureBtnStyles);
      rewardBtn.Pressed += () => {
        SoundManager.Instance?.PlayClick();
        ShowCityRewardModal(pos, cityName, rewardLevel);
      };
      _actionsRow.AddChild(rewardBtn);
      hasAnyGroup = true;
    }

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
      ApplyButtonStyleSet(captureBtn, _captureBtnStyles);
      captureBtn.Pressed += () => {
        SoundManager.Instance?.PlayClick();
        OnCapturePressed?.Invoke(pos);
      };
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
      ApplyButtonStyleSet(btn, _buildBtnStyles);
      var buildType = opt.Type;
      btn.Pressed += () => {
        SoundManager.Instance?.PlayClick();
        OnBuildPressed?.Invoke(pos, buildType);
      };
      _actionsRow.AddChild(btn);
    }

    if (trainOptions.Count > 0) {
      if (hasAnyGroup) _actionsRow.AddChild(MakeVerticalSep(30));
      hasAnyGroup = true;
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
      ApplyButtonStyleSet(btn, _trainBtnStyles);
      var troopType = opt.Type;
      btn.Pressed += () => {
        SoundManager.Instance?.PlayClick();
        OnTrainPressed?.Invoke(pos, troopType);
      };
      _actionsRow.AddChild(btn);
    }

    if (tileActions.Count > 0) {
      if (hasAnyGroup) _actionsRow.AddChild(MakeVerticalSep(30));
    }

    foreach (var opt in tileActions) {
      var btn = new Button {
        Text = opt.Cost > 0 ? $"{opt.Name}\n★{opt.Cost}" : opt.Name,
        CustomMinimumSize = new Vector2(108, 46),
        Disabled = !opt.Available,
        FocusMode = Control.FocusModeEnum.None,
        MouseDefaultCursorShape = opt.Available ? Control.CursorShape.PointingHand : Control.CursorShape.Arrow,
        TooltipText = opt.Available
          ? opt.Description
          : $"{opt.Description}\n({opt.DisabledReason ?? "Unavailable"})",
      };
      btn.AddThemeFontSizeOverride("font_size", 12);
      btn.AddThemeColorOverride("font_color", new Color(0.95f, 0.92f, 1.0f));
      btn.AddThemeColorOverride("font_disabled_color", new Color(0.54f, 0.56f, 0.66f));
      ApplyButtonStyleSet(btn, _tileActionBtnStyles);
      var actionKind = opt.Action;
      btn.Pressed += () => {
        SoundManager.Instance?.PlayClick();
        OnTileActionPressed?.Invoke(pos, actionKind);
      };
      _actionsRow.AddChild(btn);
    }

    _actionsScroll.Visible = _actionsRow.GetChildCount() > 0;
  }

  private void ApplyNextUnitStyle(bool active) {
    if (_lastNextUnitActive == active) return;
    _lastNextUnitActive = active;

    if (!active) {
      _nextUnitButton.MouseDefaultCursorShape = Control.CursorShape.Arrow;
      _nextUnitButton.AddThemeColorOverride("font_color", new Color(0.56f, 0.62f, 0.72f));
      _nextUnitButton.AddThemeColorOverride("font_disabled_color", new Color(0.52f, 0.58f, 0.68f));
      ApplyButtonStyleSet(_nextUnitButton, _nextUnitDisabledStyles);
      return;
    }

    _nextUnitButton.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
    _nextUnitButton.AddThemeColorOverride("font_color", new Color(0.94f, 0.96f, 1.0f));
    ApplyButtonStyleSet(_nextUnitButton, _nextUnitActiveStyles);
  }

  private void RestoreEndTurnButton() {
    var state = _lastState;
    if (state == null) {
      _endTurnButton.Text = "End Turn";
      _endTurnButton.AddThemeFontSizeOverride("font_size", 18);
      ApplyEndTurnStyle(false, false);
      return;
    }

    var hasUnacted = state.UnactedUnitCount > 0;
    _endTurnButton.AddThemeFontSizeOverride("font_size", 18);
    _endTurnButton.Text = state.Over ? "Game Over" : state.IsMyTurn ? "End Turn" : "Waiting...";
    ApplyEndTurnStyle(state.IsMyTurn, hasUnacted);
  }

  private void ApplyEndTurnStyle(bool isMyTurn, bool hasUnacted) {
    var state = !isMyTurn ? 0 : !hasUnacted ? 1 : 2;
    if (_lastEndTurnState == state) return;
    _lastEndTurnState = state;

    if (state == 0) {
      _endTurnButton.MouseDefaultCursorShape = Control.CursorShape.Arrow;
      _endTurnButton.AddThemeColorOverride("font_color", new Color(0.62f, 0.66f, 0.74f));
      _endTurnButton.AddThemeColorOverride("font_disabled_color", new Color(0.58f, 0.62f, 0.70f));
      ApplyButtonStyleSet(_endTurnButton, _endTurnDisabledStyles);
      return;
    }

    _endTurnButton.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
    _endTurnButton.AddThemeColorOverride("font_color", Colors.White);

    // 1: Bright emerald green (all units acted)  •  2: Warm blue/teal (ready units remain)
    ApplyButtonStyleSet(_endTurnButton, state == 1 ? _endTurnReadyStyles : _endTurnUnactedStyles);
  }

  private string DescribeTile(ClientGameState state, Vector2I pos) {
    if (!state.IsTileExplored(pos))
      return "Unexplored Territory — move a unit nearby to part the clouds!";

    var tile = state.Grid[pos];
    var sb = _tileDescBuilder;
    sb.Clear();

    sb.Append(TileKindName(tile.Kind));
    var resource = ResourceName(tile);
    if (resource != null)
      sb.Append(" (").Append(resource).Append(')');

    var building = BuildingName(tile, state);
    if (building != null)
      sb.Append("  •  ").Append(building);
    if (tile.Roads)
      sb.Append("  •  Road");
    if (tile.Ruin)
      sb.Append("  •  Ruin");
    var overlay = state.GetOverlay(pos);
    if (overlay != TileOverlay.None)
      sb.Append("  •  ").Append(OverlayName(overlay));

    if (tile.Owner != 0)
      sb.Append("  •  ").Append(PlayerDisplayName(state.GetPlayer((uint)tile.Owner)));

    if (state.GetCityAt(pos) is { } city) {
      sb.Append("  •  ");
      if (city.Owner == 0) {
        sb.Append("Village (Neutral)");
      } else {
        sb.Append(CityNames.NameFor(tile.Biome, (uint)tile.City, pos))
          .Append(" (Lv.").Append(city.Level)
          .Append(") • Pop ").Append(city.Population).Append('/').Append(city.MaxPopulation)
          .Append(" • Units ").Append(city.Troops).Append('/').Append(city.Level + 1)
          .Append(" • ★").Append(city.Stars).Append("/turn");
      }
    }

    var troop = state.Troops[pos];
    if (troop.IsValid()) {
      var stats = state.Troops[troop.Type];
      var maxHp = state.MaxHpOf(troop);
      sb.Append("  •  ").Append(TechCatalog.TroopDisplayName(troop.Type));
      if (troop.Veteran) sb.Append(" ★");
      sb.Append(" • HP ").Append(troop.Hp).Append('/').Append(maxHp)
        .Append(" • ATK ").Append(stats.Attack)
        .Append(" DEF ").Append(stats.Defense)
        .Append(" MOV ").Append(stats.Movement)
        .Append(" RNG ").Append(stats.Range);

      if (stats.Skills.Length > 0) {
        sb.Append(" • [");
        for (var i = 0; i < stats.Skills.Length; i++) {
          if (i > 0) sb.Append(", ");
          sb.Append(SkillName(stats.Skills[i]));
        }
        sb.Append(']');
      }

      var troopStatus = state.GetTroopStatus(pos);
      var isFrozen = troopStatus.HasFlag(TroopStatusFlags.Frozen);
      string status;
      if (troop.Player == state.MyPlayerId && state.IsMyTurn) {
        if (isFrozen) {
          status = "Frozen";
        } else {
          var canAttack = !troop.Attacked && (!troop.Moved || stats.Skills.HasSkill(Skill.Dash));
          if (!troop.Moved && !troop.Attacked) status = "Ready";
          else if (canAttack) status = "Dash Attack Ready";
          else if (!troop.Moved) status = "Move Ready";
          else status = "Acted";
        }
      } else {
        status = troop.Player == state.MyPlayerId
          ? (isFrozen ? "Frozen" : troop.Moved && troop.Attacked ? "Acted" : "Waiting")
          : PlayerDisplayName(state.GetPlayer(troop.Player));
      }
      sb.Append(" • ").Append(status);
      if (isFrozen && troop.Player != state.MyPlayerId) sb.Append(" • Frozen");
      if (troopStatus.HasFlag(TroopStatusFlags.Poisoned)) sb.Append(" • Poisoned");
      if (troopStatus.HasFlag(TroopStatusFlags.Boosted)) sb.Append(" • Boosted");
    }

    return sb.ToString();
  }

  private static string TileKindName(TileKind kind) => kind switch {
    TileKind.Field => "Field",
    TileKind.Mountain => "Mountain",
    TileKind.Forest => "Forest",
    TileKind.Water => "Water",
    TileKind.Ocean => "Ocean",
    TileKind.Village => "Village",
    _ => "Unknown",
  };

  private static string SkillName(Skill skill) => skill switch {
    Skill.Amphibious => "Amphibious",
    Skill.Carry => "Carry",
    Skill.Convert => "Convert",
    Skill.Dash => "Dash",
    Skill.Escape => "Escape",
    Skill.Floating => "Floating",
    Skill.Fly => "Fly",
    Skill.Fortify => "Fortify",
    Skill.Grow => "Grow",
    Skill.Heal => "Heal",
    Skill.Hide => "Hide",
    Skill.Independent => "Independent",
    Skill.Infiltrate => "Infiltrate",
    Skill.Navigate => "Navigate",
    Skill.Persist => "Persist",
    Skill.Static => "Static",
    Skill.Scout => "Scout",
    Skill.Sneak => "Sneak",
    Skill.Splash => "Splash",
    Skill.Stiff => "Stiff",
    Skill.Stomp => "Stomp",
    Skill.Surprise => "Surprise",
    Skill.Water => "Water",
    Skill.Detect => "Detect",
    Skill.Creep => "Creep",
    Skill.AutoFreeze => "Auto-Freeze",
    Skill.Freeze => "Freeze",
    Skill.Skate => "Skate",
    Skill.Boost => "Boost",
    Skill.Poison => "Poison",
    Skill.Explode => "Explode",
    Skill.Eat => "Eat",
    _ => "Unknown",
  };

  private static string OverlayName(TileOverlay overlay) => overlay switch {
    TileOverlay.Ice => "Ice",
    TileOverlay.Algae => "Algae",
    TileOverlay.Flooded => "Flooded",
    TileOverlay.Spores => "Spores",
    _ => "",
  };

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

  private static string? BuildingName(Tile tile, ClientGameState state) {
    if (tile.Building == 0) return null;
    var ownerTribe = tile.Owner > 0 && state.GetPlayer((uint)tile.Owner) is { } owner
      ? (TribeType)owner.Tribe
      : (TribeType?)null;
    return tile.Kind switch {
      TileKind.Field => tile.GetTileBuilding<FieldTileBuilding>() switch {
        FieldTileBuilding.Sawmill => "Sawmill",
        FieldTileBuilding.Windmill => "Windmill",
        FieldTileBuilding.Market => "Market",
        FieldTileBuilding.Temple => "Temple",
        FieldTileBuilding.Forge => "Forge",
        FieldTileBuilding.Altar => ownerTribe == TribeType.Polaris ? "Ice Bank" : "Altar",
        FieldTileBuilding.Farm => ownerTribe == TribeType.Cymanti ? "Fungi" : "Farm",
        _ => null,
      },
      TileKind.Forest => tile.GetTileBuilding<ForestTileBuilding>() switch {
        ForestTileBuilding.LumberHut => "Lumber Hut",
        ForestTileBuilding.Temple => "Forest Temple",
        ForestTileBuilding.Sanctuary => "Sanctuary",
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
        WaterTileBuilding.Outpost => "Outpost",
        WaterTileBuilding.Algae => "Algae",
        _ => tile.Building == (int)FieldTileBuilding.Altar ? "Ice Bank" : null,
      },
      TileKind.Ocean => tile.GetTileBuilding<OceanTileBuilding>() switch {
        OceanTileBuilding.Temple => "Water Temple",
        OceanTileBuilding.Outpost => "Outpost",
        OceanTileBuilding.Algae => "Algae",
        _ => tile.Building == (int)FieldTileBuilding.Altar ? "Ice Bank" : null,
      },
      _ => null,
    };
  }

  private PanelContainer BuildLeaderboardRow(int rank, GamePlayerData player, bool isWinner, bool isMe) {
    var rowPanel = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
    rowPanel.AddThemeStyleboxOverride("panel",
      isWinner ? _leaderWinnerStyle : isMe ? _leaderMeStyle : _leaderOtherStyle);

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

    if (MakeTeamPill(player.TeamId) is { } teamPill)
      hbox.AddChild(teamPill);

    if (MakeBotPill(player.IsBot, player.BotDifficulty) is { } botPill)
      hbox.AddChild(botPill);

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
    btn.AddThemeFontSizeOverride("font_size", 11);
    btn.AddThemeColorOverride("font_color", new Color(0.92f, 0.96f, 1.0f));
    ApplyButtonStyles(btn, bg, bg.Lightened(0.14f), bg.Darkened(0.12f), bg.Darkened(0.30f), border, border.Darkened(0.30f),
      7, 1, 6, 4);
    return btn;
  }

  private PanelContainer? MakeTeamPill(byte teamId) {
    if (teamId is < 1 or > 4) return null;
    var index = teamId - 1;
    return MakeSmallPill($"[T{teamId}]", _teamPillStyles[index], COLOR_TEAM_FONTS[index]);
  }

  private PanelContainer? MakeBotPill(bool isBot, byte difficulty) {
    if (!isBot) return null;
    var tooltip = difficulty switch {
      1 => "Bot (Easy)",
      2 => "Bot (Normal)",
      3 => "Bot (Hard)",
      4 => "Bot (Crazy)",
      _ => "Bot",
    };
    var pill = new PanelContainer {
      SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
      MouseFilter = Control.MouseFilterEnum.Pass,
      TooltipText = tooltip,
    };
    pill.AddThemeStyleboxOverride("panel", _badgeBotStyle);
    pill.AddChild(MakeHudLabel("[BOT]", 10, COLOR_BADGE_BOT_FONT));
    return pill;
  }

  private static PanelContainer MakeSmallPill(string text, StyleBoxFlat style, Color fontColor) {
    var pill = new PanelContainer {
      SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
      MouseFilter = Control.MouseFilterEnum.Ignore,
    };
    pill.AddThemeStyleboxOverride("panel", style);
    pill.AddChild(MakeHudLabel(text, 10, fontColor));
    return pill;
  }

  private static Button MakeDiplomacyButton(string text, in ButtonStyleSet styles, Action onPressed) {
    var button = new Button {
      Text = text,
      FocusMode = Control.FocusModeEnum.None,
      MouseDefaultCursorShape = Control.CursorShape.PointingHand,
    };
    button.AddThemeFontSizeOverride("font_size", 10);
    button.AddThemeColorOverride("font_color", new Color(0.95f, 0.97f, 1.0f));
    ApplyButtonStyleSet(button, styles);
    button.Pressed += () => {
      SoundManager.Instance?.PlayClick();
      onPressed();
    };
    return button;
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

  private static ButtonStyleSet MakeButtonStyles(
    Color normal,
    Color hover,
    Color pressed,
    Color disabled,
    Color border,
    Color disabledBorder,
    int cornerRadius,
    int borderWidth,
    float padX,
    float padY) => new(
    MakeBox(normal, border, cornerRadius, borderWidth, padX, padY),
    MakeBox(hover, border.Lightened(0.18f), cornerRadius, borderWidth, padX, padY),
    MakeBox(pressed, border, cornerRadius, borderWidth, padX, padY),
    MakeBox(disabled, disabledBorder, cornerRadius, borderWidth, padX, padY));

  private static void ApplyButtonStyleSet(Button btn, in ButtonStyleSet styles) {
    btn.AddThemeStyleboxOverride("normal", styles.Normal);
    btn.AddThemeStyleboxOverride("hover", styles.Hover);
    btn.AddThemeStyleboxOverride("pressed", styles.Pressed);
    btn.AddThemeStyleboxOverride("disabled", styles.Disabled);
    btn.AddThemeStyleboxOverride("focus", EMPTY_FOCUS);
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
    float padY) =>
    ApplyButtonStyleSet(btn, MakeButtonStyles(
      normal, hover, pressed, disabled, border, disabledBorder, cornerRadius, borderWidth, padX, padY));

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
