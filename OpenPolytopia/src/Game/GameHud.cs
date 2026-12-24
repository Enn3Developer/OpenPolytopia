namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// In-game interface. Only what is needed every turn stays on screen: the stars, whose turn it is and the button
/// that ends it. Everything else shows up when a tile is selected or when it is asked for, one thing at a time.
/// </summary>
public partial class GameHud : CanvasLayer {
  private const float TOAST_HOLD_SECONDS = 2.6f;
  private const float TOAST_HOLD_QUEUED_SECONDS = 1.5f;
  private const float TOAST_FADE_IN_SECONDS = 0.16f;
  private const float TOAST_FADE_OUT_SECONDS = 0.40f;
  private const float TURN_BANNER_FADE_IN_SECONDS = 0.24f;
  private const float TURN_BANNER_HOLD_SECONDS = 1.1f;
  private const float TURN_BANNER_FADE_OUT_SECONDS = 0.35f;
  private const ulong END_TURN_CONFIRM_MS = 3000;
  private const ulong HURRY_DELAY_MS = 1500;
  private const ulong HOVER_DELAY_MS = 350;
  private const long CLOCK_MATTERS_MS = 3_600_000;
  private const int MAX_QUEUED_TOASTS = 5;
  private const int MAX_ACTIVITY_ITEMS = 8;
  private const int MAX_CHAT_MESSAGES = 30;

  private readonly Queue<(string Message, Color Accent)> _toastQueue = new();
  private readonly List<(string Message, Color Accent)> _activityLog = [];
  private readonly HashSet<uint> _notifiedPeaceOffers = [];

  private bool _built;
  private bool _toastActive;
  private bool _scoreboardDirty = true;
  private bool _confirmingEndTurn;
  private ulong _confirmEndTurnUntilMs;
  /// <summary>From when the bots can be told to hurry; never while it's the player's turn.</summary>
  private ulong _hurryFromMs = ulong.MaxValue;
  private bool _hasHurried;
  private Vector2I? _lastSelectedTile;
  private ClientGameState? _lastState;
  private int _unreadChatCount;
  private Vector2I _pendingRewardPos;
  private Tween? _toastTween;
  private Tween? _turnBannerTween;

  /// <summary>Whether it's the match of the day.</summary>
  public bool IsToday { get; set; }

  /// <summary>Whether several people are playing at this computer.</summary>
  public bool IsShared { get; set; }

  /// <summary>Shows that what happens on the board is not happening now. Meanwhile there is nothing to press.</summary>
  public void SetCatchingUp(bool on) {
    EnsureBuilt();
    _awayPlaque.Visible = on;
    RefreshTurnButtons();
  }

  public bool IsModalOpen =>
    _built && (_techTree.Visible || _gameOverOverlay.Visible || _cityRewardOverlay.Visible || _settings.Shown || _question.Asking);

  /// <summary>The city whose gifts are on the table, if any.</summary>
  public Vector2I? OfferingCity => _built && _cityRewardOverlay.Visible ? _pendingRewardPos : null;

  public event Action? OnEndTurnPressed;
  /// <summary>The player doesn't want to see everything that they have missed.</summary>
  public event Action? OnSkipNewsPressed;
  /// <summary>The bots can play faster, as far as the player is concerned.</summary>
  public event Action? OnHurryPressed;
  public event Action? OnNextUnitPressed;
  public event Action? OnBackToLobbyPressed;
  public event Action? OnRematchPressed;
  public event Action? OnResignConfirmed;
  public event Action? OnSkipOverduePressed;
  public event Action? OnKickOverdueConfirmed;
  public event Action<Vector2I>? OnCapturePressed;
  /// <summary>Asks for the other thing on the selected tile: the unit, or the ground below it.</summary>
  public event Action? OnLayerToggled;
  public event Action<Vector2I, BuildingType>? OnBuildPressed;
  public event Action<Vector2I, TroopType>? OnTrainPressed;
  public event Action<Vector2I, TileActionKind>? OnTileActionPressed;
  public event Action<Vector2I, uint>? OnCityRewardChosen;
  public event Action<string>? OnChatSubmitted;
  public event Action<Reaction>? OnReactionThrown;
  public event Action? OnAdviceAsked;
  public event Action<string>? OnResearchPressed;
  public event Action? OnFocusCapitalPressed;
  public event Action? OnPicturePressed;
  public event Action<Vector2I>? OnMinimapJump;
  public event Action<uint, DiplomacyAction>? OnDiplomacyActionPressed;
  public event Action? OnLeaveSpectatePressed;
  public event Action? OnWatchReplayPressed;
  /// <summary>What happened so far can be read, or can't any more.</summary>
  public event Action<bool>? OnActivityShown;

  public override void _Ready() {
    EnsureBuilt();
    Rulebook.Instance?.Welcome(this);
  }

  public override void _Process(double delta) {
    FollowPointer();
    if (!_confirmingEndTurn || Time.GetTicksMsec() < _confirmEndTurnUntilMs) return;

    _confirmingEndTurn = false;
    RefreshTurnButtons();
  }

  // State ------------------------------------------------------------------------------------------------------

  public void RefreshState(
    ClientGameState state,
    Vector2I? selectedTile,
    Vector2I? hoveredTile = null,
    AttackTargetInfo? hoveredAttack = null,
    HashSet<Vector2I>? reachableTiles = null,
    bool ground = false) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureBuilt();
    // The first time the cards of the technologies are filled in too, so that their pictures are ready when needed.
    if (_techTree.Visible || _lastState == null) _techTree.Refresh(state);
    _lastState = state;
    _lastSelectedTile = selectedTile;

    AnnouncePeaceOffers(state);
    RefreshTopRow(state);
    ShowSelection(state, selectedTile, ground);
    ShowHover(state, selectedTile, hoveredTile, hoveredAttack, reachableTiles);
    if (state.IsSpectator || !state.IsMyTurn || state.UnactedUnitCount == 0) _confirmingEndTurn = false;
    RefreshTurnButtons();

    _scoreboardDirty = true;
    if (_scoreboardPanel.Visible) RefreshScoreboard(state);
    if (_monumentsPanel.Visible) RefreshMonuments(state);
    if (_mapPanel.Visible) _minimap.Refresh(state, selectedTile);
    _notes.Look(state, selectedTile, ground);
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
    ShowHover(state, selectedTile, hoveredTile, hoveredAttack, reachableTiles);
  }

  private void AnnouncePeaceOffers(ClientGameState state) {
    if (state.IsSpectator || state.MyPlayer is not { } me) {
      _notifiedPeaceOffers.Clear();
      return;
    }

    _notifiedPeaceOffers.RemoveWhere(id => !me.PendingPeaceFrom.Contains(id));
    foreach (var offererId in me.PendingPeaceFrom) {
      if (!_notifiedPeaceOffers.Add(offererId)) continue;
      var message = $"{PlayerDisplayName(state.GetPlayer(offererId))} offered you Peace! Open Players to respond.";
      ShowToast(message, UiTheme.Success);
      AddActivity(message, UiTheme.Success);
    }
  }

  public void UpdateClock(uint timerMode, uint clockPlayerId, long remainingMs, bool hasClock, bool canResolveOverdue) {
    EnsureBuilt();
    _overdueRow.Visible = canResolveOverdue;

    // When a turn lasts a whole day, the clock only matters towards the end.
    _clockLabel.Visible = hasClock && (timerMode == 0 || remainingMs < CLOCK_MATTERS_MS);
    if (!_clockLabel.Visible) return;

    var left = TimeSpan.FromMilliseconds(Math.Max(0L, remainingMs));
    _clockLabel.Text = remainingMs <= 0 ? "Overdue" : left.TotalHours >= 1.0 ? $"{(int)left.TotalHours}h {left.Minutes:D2}m" : $"{left.Minutes}:{left.Seconds:D2}";
    _clockLabel.Paint(remainingMs < 30_000 ? UiTheme.BrassLight : UiTheme.Cream);
  }

  // Messages ----------------------------------------------------------------------------------------------------

  public void ShowToast(string message, Color? accent = null) {
    EnsureBuilt();
    if (_toastQueue.Count >= MAX_QUEUED_TOASTS)
      _toastQueue.Dequeue();

    _toastQueue.Enqueue((message, accent ?? UiTheme.Sea));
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
    _toastDot.Modulate = color;
    _toastPanel.Visible = true;
    _toastPanel.Modulate = Colors.Transparent;

    _toastTween = CreateTween();
    _toastTween.TweenProperty(_toastPanel, "modulate", Colors.White, TOAST_FADE_IN_SECONDS)
      .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    _toastTween.TweenInterval(_toastQueue.Count > 0 ? TOAST_HOLD_QUEUED_SECONDS : TOAST_HOLD_SECONDS);
    _toastTween.TweenProperty(_toastPanel, "modulate:a", 0f, TOAST_FADE_OUT_SECONDS)
      .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    _toastTween.TweenCallback(Callable.From(PlayNextToast));
  }

  public void ShowTurnBanner(string title, string subtitle, Color accent) {
    EnsureBuilt();
    _turnBannerTween?.Kill();
    _turnBannerTitle.Text = title;
    _turnBannerSubtitle.Text = subtitle;
    var ground = UiTheme.Ground(accent);
    _turnBannerPanel.SelfModulate = ground;
    var text = UiTheme.TextOn(ground);
    _turnBannerTitle.Paint(text);
    _turnBannerSubtitle.Paint(text);

    _turnBannerPanel.Visible = true;
    _turnBannerPanel.PivotOffset = _turnBannerPanel.GetCombinedMinimumSize() * 0.5f;
    _turnBannerPanel.Modulate = Colors.Transparent;
    _turnBannerPanel.Scale = new Vector2(0.8f, 0.8f);

    _turnBannerTween = CreateTween();
    _turnBannerTween.TweenProperty(_turnBannerPanel, "modulate", Colors.White, TURN_BANNER_FADE_IN_SECONDS * 0.7f);
    _turnBannerTween.Parallel().TweenProperty(_turnBannerPanel, "scale", Vector2.One, TURN_BANNER_FADE_IN_SECONDS)
      .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    _turnBannerTween.TweenInterval(TURN_BANNER_HOLD_SECONDS);
    _turnBannerTween.TweenProperty(_turnBannerPanel, "modulate:a", 0f, TURN_BANNER_FADE_OUT_SECONDS)
      .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
    _turnBannerTween.TweenCallback(Callable.From(() => _turnBannerPanel.Visible = false));
  }

  public void AddActivity(string message, Color? accent = null) {
    EnsureBuilt();
    _activityLog.Add((message, accent ?? UiTheme.Sea));
    while (_activityLog.Count > MAX_ACTIVITY_ITEMS)
      _activityLog.RemoveAt(0);
    RefreshActivityLog();
  }

  private void RefreshActivityLog() {
    Ui.Clear(_activityList);
    if (_activityLog.Count == 0) _activityList.AddChild(Ui.Text("Nothing happened yet.", "Caption"));
    for (var i = _activityLog.Count - 1; i >= 0; i--) {
      var dot = Dot(_activityLog[i].Accent);
      dot.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
      _activityList.AddChild(Ui.Row(10, Ui.Margin(0, 7, 0, 0, dot), Ui.Paragraph(_activityLog[i].Message)));
    }
  }

  /// <param name="sender">The name of who has written it.</param>
  /// <param name="text">What it says.</param>
  /// <param name="color">The color of the name.</param>
  /// <param name="player">Whose head goes next to it, if they are playing.</param>
  public void AddChatMessage(string sender, string text, Color color, GamePlayerData? player = null) {
    EnsureBuilt();
    _chatList.AddChild(Ui.Column(-2, Ui.Text(sender, "Strong", UiTheme.OnPaper(color)), Ui.Paragraph(text)));
    while (_chatList.GetChildCount() > MAX_CHAT_MESSAGES) {
      var oldest = _chatList.GetChild(0);
      _chatList.RemoveChild(oldest);
      oldest.QueueFree();
    }

    if (_chatPanel.Visible) {
      Callable.From(ScrollChatToBottom).CallDeferred();
      return;
    }
    // Nobody has to go back and read what the bots were mumbling.
    if (player is not { IsBot: true }) CountUnread(_unreadChatCount + 1);
    if (player != null) ShowVoice(player, text);
    else ShowToast($"{sender}: {text}", color);
  }

  private void CountUnread(int count) {
    _unreadChatCount = count;
    _chatToggle.Text = count > 0 ? $"Chat ({count})" : "Chat";
    _unreadBadge.Visible = count > 0;
    _unreadLabel.Text = $"{count}";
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

  // Panels on the side ---------------------------------------------------------------------------------------------

  /// <summary>Opens one panel below the menu button and closes the others; null closes them all.</summary>
  private void OpenSide(Control? panel) {
    foreach (var each in _side.GetChildren()) ((Control)each).Visible = each == panel;
    _playersToggle.SetPressedNoSignal(panel == _scoreboardPanel);
    _monumentsToggle.SetPressedNoSignal(panel == _monumentsPanel);
    _chatToggle.SetPressedNoSignal(panel == _chatPanel);
    _mapToggle.SetPressedNoSignal(panel == _mapPanel);
    _logToggle.SetPressedNoSignal(panel == _activityPanel);

    if (panel == _chatPanel) {
      CountUnread(0);
      Callable.From(ScrollChatToBottom).CallDeferred();
    }
    if (_lastState == null) return;
    if (panel == _scoreboardPanel && _scoreboardDirty) RefreshScoreboard(_lastState);
    if (panel == _monumentsPanel) RefreshMonuments(_lastState);
    if (panel == _mapPanel) _minimap.Refresh(_lastState, _lastSelectedTile);
  }

  /// <summary>Closes the open side panel, if there is one.</summary>
  public bool CloseSidePanel() {
    if (!_built) return false;
    foreach (var each in _side.GetChildren()) {
      if (!((Control)each).Visible) continue;
      OpenSide(null);
      return true;
    }
    return false;
  }

  public void ToggleMinimap() {
    EnsureBuilt();
    SoundManager.Instance?.PlayClick();
    OpenSide(_mapPanel.Visible ? null : _mapPanel);
  }

  /// <summary>What happened so far, for whoever opens the notebook on the table.</summary>
  public void ToggleActivity() {
    EnsureBuilt();
    OpenSide(_activityPanel.Visible ? null : _activityPanel);
  }

  public void ToggleMenu() {
    EnsureBuilt();
    SoundManager.Instance?.PlayClick();
    OpenSide(_menuPanel.Visible ? null : _menuPanel);
  }

  // Windows -------------------------------------------------------------------------------------------------------

  public void ToggleTechTree(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    EnsureBuilt();
    _lastState = state;
    if (_techTree.Visible) _techTree.Close();
    else _techTree.Open(state);
  }

  public void ShowCityRewardModal(Vector2I cityPos, string cityName, int level) {
    EnsureBuilt();
    if (_gameOverOverlay.Visible) return;

    _pendingRewardPos = cityPos;
    _cityRewardTitle.Text = $"{cityName} reached level {level}";
    var (t0, d0, t1, d1) = level switch {
      2 => ("Workshop", "+1★ every turn", "Explorer", "Reveals the land around"),
      3 => ("City Wall", "4× defense in the city", "Resources", "+5★ right now"),
      4 => ("Border Growth", "Borders grow to 5×5", "Population", "+3 population right now"),
      _ => ("Super Unit", $"A {TechCatalog.TroopDisplayName(SuperUnit())} joins you", "Park", "+1★ every turn, +250 points"),
    };

    var tribe = (TribeType)(_lastState?.MyPlayer?.Tribe ?? (uint)TribeType.Imperius);
    var color = TechCatalog.PlayerColor(_lastState?.MyPlayerId ?? 0);
    _rewardCards[0].Show(t0, d0, Portraits.Reward(level, 0, tribe, color, SuperUnit()));
    _rewardCards[1].Show(t1, d1, Portraits.Reward(level, 1, tribe, color));
    _cityRewardOverlay.Visible = true;
  }

  private TroopType SuperUnit() => _lastState is { } state
    ? state.Troops.VariantFor(state.TribeOf(state.MyPlayerId), TroopType.Giant)
    : TroopType.Giant;

  public void CloseCityRewardModal() {
    EnsureBuilt();
    _cityRewardOverlay.Visible = false;
  }

  /// <summary>Closes everything that covers the board.</summary>
  public void ClearTheView() {
    EnsureBuilt();
    _techTree.Close();
    OpenSide(null);
    _cityRewardOverlay.Visible = false;
  }

  public void ShowGameOver(ClientGameState state) {
    ArgumentNullException.ThrowIfNull(state);
    ClearTheView();
    _lastState = state;

    var winner = state.GetPlayer(state.Winner);
    var iWon = state.Winner != 0 && state.Winner == state.MyPlayerId;
    // Around a computer everybody is looking: it's not about who happens to be sitting there.
    var together = IsShared && winner != null;
    _gameOverTitle.Text = together ? $"{winner!.Name} wins" : iWon ? "Victory" : state.Winner == 0 ? "Game over" : "Defeat";
    _gameOverSubtitle.Text = together ? $"After {state.Turn} turns." : iWon ? "You conquered the square." : state.Winner == 0 ? "The match has ended." : $"{PlayerDisplayName(winner)} wins the match.";
    ((Control)_gameOverHead.GetParent()).Visible = winner != null;
    if (winner != null) {
      var color = TechCatalog.PlayerColor(winner.PlayerId);
      _gameOverHead.Disc = color;
      _gameOverHead.Portrait = PortraitStudio.Head((TribeType)winner.Tribe, color);
    }

    Ui.Clear(_gameOverLeaderboard);
    var ranked = SortedPlayers(state);
    for (var i = 0; i < ranked.Count; i++) _gameOverLeaderboard.AddChild(BuildStanding(i + 1, ranked[i], ranked[i].PlayerId == state.MyPlayerId));
    _gameOverOverlay.Visible = true;
  }

  /// <summary>How the match of the day went, compared to everybody else. It's played once: there is no rematch.</summary>
  public void ShowDailyResult(DailyPacket today) {
    ArgumentNullException.ThrowIfNull(today);
    if (!_built) return;
    _rematchButton.Visible = false;
    if (today.MyPlace == 0) return;
    var streak = today.Streak > 1 ? $", {today.Streak} days in a row" : "";
    _gameOverSubtitle.Text = today.HowMany == 1 ? $"You're the first one to finish today's match{streak}." : $"{Lobby.Ordinal(today.MyPlace)} of {today.HowMany} in today's match{streak}.";
  }

  // Turn buttons -----------------------------------------------------------------------------------------------------

  /// <summary>The same as pressing the token, question included.</summary>
  public void PressEndTurn() {
    if (_built && !_endTurnButton.Disabled && _endTurnButton.Visible) HandleEndTurnPressed();
  }

  private void HandleEndTurnPressed() {
    SoundManager.Instance?.PlayClick();
    if (_awayPlaque.Visible) {
      OnSkipNewsPressed?.Invoke();
      return;
    }
    if (CanHurry) {
      _hasHurried = true;
      OnHurryPressed?.Invoke();
      RefreshTurnButtons();
      return;
    }
    if (_lastState is { IsMyTurn: true, UnactedUnitCount: > 0 } && !_confirmingEndTurn) {
      _confirmingEndTurn = true;
      _confirmEndTurnUntilMs = Time.GetTicksMsec() + END_TURN_CONFIRM_MS;
      RefreshTurnButtons();
      return;
    }

    _confirmingEndTurn = false;
    RefreshTurnButtons();
    OnEndTurnPressed?.Invoke();
  }

  /// <summary>
  /// Whether the player can tell the bots to get on with it: nobody else is waiting to see what they do. Not right after the end
  /// of a turn, or the second click of somebody in a hurry would do it.
  /// </summary>
  private bool CanHurry =>
    _lastState is { IsMyTurn: false, IsSpectator: false, Over: false, CurrentPlayer.IsBot: true } state && !_hasHurried &&
    Time.GetTicksMsec() >= _hurryFromMs && (IsShared || state.Players.All(p => p.IsBot || !p.Alive || p.PlayerId == state.MyPlayerId));

  /// <summary>Plain while pieces can still act, green when everybody is done, red when it asks to confirm.</summary>
  private void RefreshTurnButtons() {
    var state = _lastState;
    var playing = state is { IsSpectator: false, Over: false };
    var unacted = state is { IsMyTurn: true } ? state.UnactedUnitCount : 0;
    if (state is { IsMyTurn: true }) (_hurryFromMs, _hasHurried) = (ulong.MaxValue, false);
    else if (_hurryFromMs == ulong.MaxValue) {
      _hurryFromMs = Time.GetTicksMsec() + HURRY_DELAY_MS;
      if (IsInsideTree()) GetTree().CreateTimer(HURRY_DELAY_MS / 1000.0).Timeout += () => { if (IsInstanceValid(this)) RefreshTurnButtons(); };
    }
    _nextUnitButton.Visible = playing && unacted > 0 && !_awayPlaque.Visible;
    _nextUnitButton.Text = unacted > 0 ? $"Next Unit ({unacted})" : "Next Unit";
    _nextUnitButton.Disabled = unacted == 0;

    var (skipping, hurrying) = (_awayPlaque.Visible, CanHurry);
    _endTurnButton.Visible = state is not { IsSpectator: true };
    _endTurnButton.Disabled = !skipping && !hurrying && (!playing || !state!.IsMyTurn);
    _endTurnButton.MouseDefaultCursorShape = _endTurnButton.Disabled ? Control.CursorShape.Arrow : Control.CursorShape.PointingHand;
    (_endTurnButton.Text, _endTurnButton.ThemeTypeVariation) = state switch {
      _ when skipping => ("Skip", "TurnButton"),
      _ when hurrying => ("Hurry Up", "TurnButton"),
      { Over: true } => ("Game Over", "TurnButton"),
      { IsMyTurn: false, IsSpectator: false } => ("Waiting...", "TurnButton"),
      _ when _confirmingEndTurn => ("Confirm End?", "TurnConfirmButton"),
      _ => ("End Turn", playing && unacted == 0 ? "TurnReadyButton" : "TurnButton"),
    };
    _endTurnButton.AddThemeFontSizeOverride("font_size", _endTurnButton.Text.Length > 9 ? 22 : 29);
    _endTurnButton.TooltipText = skipping ? "Go to how it is now (Space)" : hurrying ? "The bots can think faster than this" : unacted > 0 ? $"{unacted} unit{(unacted == 1 ? "" : "s")} can still act" : "";
  }
}
