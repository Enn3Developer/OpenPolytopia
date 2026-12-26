namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>Main playable 3D match scene connecting NetworkNode, ClientGameState, BoardRenderer, IsometricCamera, and GameHud.</summary>
public partial class PolyGame : Node3D {
  private const uint TIMER_DAILY = 1;
  private const ulong MANUAL_PAN_GRACE_MS = 2500;
  private const double REWARD_DELAY = 0.7;
  /// <summary>After this long without an answer the order is considered lost.</summary>
  private const ulong ORDER_TIMEOUT_MS = 3000;

  private readonly List<Action> _cleanups = [];
  private readonly ClientGameState _state = new();
  private readonly WarDrums _drums = new();

  private NetworkNode _network = null!;
  private BoardRenderer _board = null!;
  private IsometricCamera _camera = null!;
  private GameHud _hud = null!;
  private MatchStory _story = null!;
  private ReplayOverlay _replayOverlay = null!;

  private Vector2I? _selectedTile;
  /// <summary>Whether the selection is about the ground, and not about the unit that stands on it.</summary>
  private bool _looksAtGround;
  private Vector2I? _hoveredTile;
  private HashSet<Vector2I> _reachableTiles = [];
  private List<AttackTargetInfo> _attackTargets = [];
  /// <summary>The ice that the selected unit could break, as long as the player is choosing.</summary>
  private List<Vector2I> _iceTargets = [];

  /// <summary>When the last order was sent, 0 once the server has answered.</summary>
  private ulong _orderedAt;
  private bool _hasInitialFocus;

  /// <summary>The tribe of whoever is playing, if there is a match and they aren't only watching.</summary>
  public TribeType? MyTribe => _state.MyPlayer is { } me ? (TribeType)me.Tribe : null;
  private ulong _lastManualPanMs;
  private bool _hasClock;
  /// <summary>Whether the match of the day has just ended here.</summary>
  private bool _today;
  private uint _clockMode;
  private uint _clockPlayerId;
  private long _clockRemainingMs;
  private ulong _clockReceivedAt;
  private long _lastClockSecond = long.MinValue;
  private bool _lastClockOverdue;
  /// <summary>Runs while the end of the match can be seen on the board: the results come when it's done.</summary>
  private Timer? _curtain;

  public override void _Ready() {
    _network = NetworkNode.Instance!;

    _board = new BoardRenderer { Name = "BoardRenderer" };
    AddChild(_board);

    _camera = new IsometricCamera { Name = "IsometricCamera" };
    AddChild(_camera);

    _hud = new GameHud { Name = "GameHud" };
    AddChild(_hud);

    var replayLayer = new CanvasLayer { Name = "ReplayLayer", Layer = 20 };
    AddChild(replayLayer);
    _replayOverlay = new ReplayOverlay { Name = "ReplayOverlay" };
    replayLayer.AddChild(_replayOverlay);
    _replayOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    _replayOverlay.OnToggled += open => {
      _board.Visible = _hud.Visible = !open;
      _board.ShowLabels(!open);
      _camera.ProcessMode = open ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
    };

    _story = new MatchStory(_state, _board);
    _story.OnShake += _camera.Shake;
    _story.Listen();
    _story.OnGifts += OfferReward;
    _story.OnNews += (news, accent, loud) => {
      if (loud) _hud.ShowToast(news, accent);
      _hud.AddActivity(news, accent);
    };

    WireEvents();
    SoundManager.Instance?.Listen(_network);
    MusicPlayer.Instance?.Welcome((_network.ActiveGameState?.Players ?? []).OrderByDescending(player => player.AccountId == _network.PlayerId).Select(player => (TribeType)player.Tribe));
    MusicPlayer.Instance?.Play(Mood.Match);

    BuildLid();
    BuildCamera();
    if (_network.ActiveGameState is { Result: GameActionResult.Ok } active) {
      ShowMatch(active);
      if (_network.ActiveGameClock is { } clock && clock.GameId == active.GameId) ApplyClock(clock);
    }
    else {
      GetTree().ChangeSceneToFile("res://src/Lobby.tscn");
    }
  }

  public override void _ExitTree() {
    base._ExitTree();
    foreach (var cleanup in _cleanups) cleanup();
    _cleanups.Clear();
    SoundManager.Instance?.StopListening();
  }

  /// <summary>Shows the match, starting from where the player left it if something has happened since.</summary>
  private void ShowMatch(GameStatePacket now) {
    if (_network.TakeMissed(now) is { } missed && !now.Over) CatchUp(missed, now);
    else ApplyFullState(now);
    UncoverTheTable(now);
  }

  public override void _Process(double delta) {
    TellNews(delta);
    UncoverSelection();
    if (!_hasClock || _state.Over) return;
    var elapsed = (long)(Time.GetTicksMsec() - _clockReceivedAt);
    var left = _clockRemainingMs - elapsed;
    var second = left <= 0 ? 0L : (left + 999) / 1000;
    var overdue = CanResolveOverdue(left);
    if (second == _lastClockSecond && overdue == _lastClockOverdue) return;
    _lastClockSecond = second;
    _lastClockOverdue = overdue;
    _hud.UpdateClock(_clockMode, _clockPlayerId, left, true, overdue);
  }

  public override void _Input(InputEvent @event) {
    // Whoever has seen enough goes on to the results, but not by mistake: the last order was a click too.
    if (_curtain != null) {
      if (@event is not (InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } or InputEventKey { Pressed: true, Echo: false })) return;
      if (_curtain.TimeLeft < _curtain.WaitTime - 0.8) ShowResults();
      GetViewport().SetInputAsHandled();
      return;
    }
    if (_hud.IsModalOpen || _replayOverlay.Visible) return;

    if (@event is InputEventMouseMotion { ButtonMask: not 0 } or InputEventPanGesture) {
      _lastManualPanMs = Time.GetTicksMsec();
      return;
    }

    if (@event is InputEventKey { Pressed: true } key &&
        key.Keycode is Key.W or Key.A or Key.S or Key.D or Key.Up or Key.Down or Key.Left or Key.Right &&
        GetViewport().GuiGetFocusOwner() is not (LineEdit or TextEdit)) {
      _lastManualPanMs = Time.GetTicksMsec();
    }
  }

  public override void _UnhandledKeyInput(InputEvent @event) {
    if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
    if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit) return;
    if (IsCatchingUp && (key.Keycode is Key.Space or Key.Enter or Key.KpEnter or Key.Escape || Shortcuts.Meant(key) is Shortcut.NextUnit or Shortcut.EndTurn)) {
      SkipNews();
      GetViewport().SetInputAsHandled();
      return;
    }
    if (_replayOverlay.Visible) {
      if (key.Keycode == Key.Escape) {
        _replayOverlay.Close();
        GetViewport().SetInputAsHandled();
      }
      return;
    }
    if (_hud.IsModalOpen) {
      if (key.Keycode == Key.Escape) {
        _hud.CloseCityRewardModal();
        GetViewport().SetInputAsHandled();
      }
      return;
    }

    var meant = Shortcuts.Meant(key);
    if (Act(meant)) {
      GetViewport().SetInputAsHandled();
      return;
    }
    switch (key.Keycode) {
      // Many are used to these from other games. Whoever has given them something else to do means that.
      case Key.Tab or Key.N when meant == null:
        FocusNextUnactedUnit();
        GetViewport().SetInputAsHandled();
        break;
      case Key.Escape:
        if (_hud.CloseSidePanel()) {
          GetViewport().SetInputAsHandled();
        }
        else if (_iceTargets.Count > 0) {
          StopAiming();
          GetViewport().SetInputAsHandled();
        }
        else if (_selectedTile != null) {
          SelectTile(null);
          GetViewport().SetInputAsHandled();
        }
        else {
          _hud.ToggleMenu();
          GetViewport().SetInputAsHandled();
        }
        break;
    }
  }

  /// <summary>Does what a key is for. Returns whether it's something for the match.</summary>
  private bool Act(Shortcut? shortcut) {
    switch (shortcut) {
      case Shortcut.Technologies: _hud.ToggleTechTree(_state); break;
      case Shortcut.Capital: FocusCapital(); break;
      case Shortcut.Map: _hud.ToggleMinimap(); break;
      case Shortcut.Picture: TakePicture(); break;
      case Shortcut.Advice: if (_hud.CanAskAdvice) AskAdvice(); break;
      case Shortcut.Token: _hud.ToggleReactions(); break;
      case Shortcut.NextUnit: FocusNextUnactedUnit(); break;
      case Shortcut.EndTurn: _hud.PressEndTurn(); break;
      default: return false;
    }
    return true;
  }

  private void Sub(Action subscribe, Action unsubscribe) {
    subscribe();
    _cleanups.Add(unsubscribe);
  }

  private void WireEvents() {
    Hear<GameStatePacket>(heard => _network.OnGameState += heard, heard => _network.OnGameState -= heard, OnGameState);
    Sub(() => _network.OnGameClock += OnGameClock, () => _network.OnGameClock -= OnGameClock);
    Hear<TroopMovedPacket>(heard => _network.OnTroopMoved += heard, heard => _network.OnTroopMoved -= heard, OnTroopMoved);
    Hear<CombatPacket>(heard => _network.OnCombat += heard, heard => _network.OnCombat -= heard, OnCombat);
    Hear<TroopTrainedPacket>(heard => _network.OnTroopTrained += heard, heard => _network.OnTroopTrained -= heard, OnTroopTrained);
    Hear<LandChangedPacket>(heard => _network.OnLandChanged += heard, heard => _network.OnLandChanged -= heard, OnLandChanged);
    Hear<TechResearchedPacket>(heard => _network.OnTechResearched += heard, heard => _network.OnTechResearched -= heard, OnTechResearched);
    Hear<BuildingBuiltPacket>(heard => _network.OnBuildingBuilt += heard, heard => _network.OnBuildingBuilt -= heard, OnBuildingBuilt);
    Hear<CityCapturedPacket>(heard => _network.OnCityCaptured += heard, heard => _network.OnCityCaptured -= heard, OnCityCaptured);
    Hear<CityRewardChosenPacket>(heard => _network.OnCityRewardChosen += heard, heard => _network.OnCityRewardChosen -= heard, OnCityRewardChosen);
    Hear<TileActionAppliedPacket>(heard => _network.OnTileActionApplied += heard, heard => _network.OnTileActionApplied -= heard, OnTileActionApplied);
    Hear<DiplomacyActionSuccessPacket>(heard => _network.DiplomacyActionSucceeded += heard, heard => _network.DiplomacyActionSucceeded -= heard, OnDiplomacyActionSucceeded);
    Sub(() => _network.DiplomacyActionFailed += OnDiplomacyActionFailed, () => _network.DiplomacyActionFailed -= OnDiplomacyActionFailed);
    Hear<ChatMessagePacket>(heard => _network.OnChatMessage += heard, heard => _network.OnChatMessage -= heard, OnChatMessage);
    Sub(() => _network.OnMapPing += OnMapPing, () => _network.OnMapPing -= OnMapPing);
    Hear<ReactionPacket>(heard => _network.OnReaction += heard, heard => _network.OnReaction -= heard, OnReaction);
    Sub(() => _network.OnCityRenamed += OnCityRenamed, () => _network.OnCityRenamed -= OnCityRenamed);
    Sub(() => MySet.Changed += OnPainted, () => MySet.Changed -= OnPainted);
    Sub(() => _network.OnAdvice += OnAdvice, () => _network.OnAdvice -= OnAdvice);
    Sub(() => _network.OnCalledBack += OnCalledBack, () => _network.OnCalledBack -= OnCalledBack);
    Sub(() => _network.OnGameStarted += OnAnotherGameStarted, () => _network.OnGameStarted -= OnAnotherGameStarted);
    Hear<TurnStartedPacket>(heard => _network.OnTurnStarted += heard, heard => _network.OnTurnStarted -= heard, OnTurnStarted);
    Hear<PlayerEliminatedPacket>(heard => _network.OnPlayerEliminated += heard, heard => _network.OnPlayerEliminated -= heard, OnPlayerEliminated);
    Hear<GameOverPacket>(heard => _network.OnGameOver += heard, heard => _network.OnGameOver -= heard, OnGameOver);
    Sub(() => _network.OnDaily += OnDaily, () => _network.OnDaily -= OnDaily);
    Sub(() => _network.OnEnding += _hud.ShowEnding, () => _network.OnEnding -= _hud.ShowEnding);
    Sub(() => _network.MatchReplayReceived += OnMatchReplayReceived, () => _network.MatchReplayReceived -= OnMatchReplayReceived);
    Sub(() => _network.OnActionResult += OnActionResult, () => _network.OnActionResult -= OnActionResult);
    Sub(() => _network.OnMembershipResult += OnMembershipResult, () => _network.OnMembershipResult -= OnMembershipResult);
    Sub(() => _network.OnDisconnected += OnDisconnected, () => _network.OnDisconnected -= OnDisconnected);
    Sub(() => _network.OnAuthenticated += OnAuthenticated, () => _network.OnAuthenticated -= OnAuthenticated);

    _camera.OnTileClicked += HandleTileClicked;
    _camera.OnTileHovered += HandleTileHovered;
    _camera.OnLetGo += StopWaiting;

    _hud.OnEndTurnPressed += () => {
      Order(() => _network.EndTurn(_state.GameId, _state.Turn));
    };
    _hud.OnSkipNewsPressed += SkipNews;
    _hud.OnHurryPressed += () => _network.Hurry(_state.GameId);
    _hud.OnBackToLobbyPressed += ReturnToLobby;
    _hud.OnLeaveSpectatePressed += ReturnToLobby;
    _hud.OnRematchPressed += () => {
      NetworkNode.RememberTable(_state);
      NetworkNode.PendingRematch = true;
      ReturnToLobby();
    };
    _hud.OnShareResultPressed += ShareResult;
    _hud.OnWatchReplayPressed += () => {
      if (_state.GameId != 0) _network.RequestMatchReplay(_state.GameId);
    };
    _hud.OnResignConfirmed += () => {
      if (_state.GameId != 0) _network.ResignGame(_state.GameId);
    };
    _hud.OnSkipOverduePressed += () => {
      if (_state.GameId != 0) _network.ResolveOverdueTurn(_state.GameId, _state.Turn, _state.CurrentPlayerId, false);
    };
    _hud.OnKickOverdueConfirmed += () => {
      if (_state.GameId != 0) _network.ResolveOverdueTurn(_state.GameId, _state.Turn, _state.CurrentPlayerId, true);
    };
    _hud.OnLayerToggled += () => {
      _looksAtGround = !_looksAtGround;
      RecomputeSelectionAndRefresh();
    };
    _hud.OnTilePicked += (pos, ground) => {
      SelectTile(pos, ground);
      _camera.FocusOnTile(pos, instant: false);
    };
    _hud.OnCapturePressed += pos => {
      Order(() => _network.Capture(_state.GameId, _state.Turn, pos));
    };
    _hud.OnBuildPressed += (pos, building) => {
      Order(() => _network.Build(_state.GameId, _state.Turn, pos, building));
    };
    _hud.OnTrainPressed += (city, troop) => {
      Order(() => _network.TrainTroop(_state.GameId, _state.Turn, city, troop));
    };
    _hud.OnCityRewardChosen += (pos, choice) => {
      Order(() => _network.ChooseCityReward(_state.GameId, _state.Turn, pos, choice));
    };
    _hud.OnTileActionPressed += (pos, action) => {
      Order(() => _network.PerformTileAction(_state.GameId, _state.Turn, pos, action));
    };
    _hud.OnBreakIcePressed += AimAtIce;
    _hud.OnCityNamed += (city, name) => _network.RenameCity(_state.GameId, city, name);
    _hud.OnReactionThrown += reaction => {
      if (_state.GameId != 0) _network.Throw(_state.GameId, reaction);
    };
    _hud.OnAdviceAsked += AskAdvice;
    _hud.OnChatSubmitted += text => {
      if (_state.GameId != 0) _network.SendChatMessage(_state.GameId, text);
    };
    _hud.OnResearchPressed += techId => {
      Order(() => _network.ResearchTech(_state.GameId, _state.Turn, techId));
    };
    _hud.OnDiplomacyActionPressed += (targetId, action) => {
      if (_state.IsMyTurn) _network.SendDiplomacyAction(_state.GameId, _state.Turn, targetId, (byte)action);
    };
    _hud.OnFocusCapitalPressed += FocusCapital;
    _hud.OnPicturePressed += TakePicture;
    _hud.OnNextUnitPressed += FocusNextUnactedUnit;
    _hud.OnMinimapJump += tile => _camera.FocusOnTile(tile, instant: false);

    // The notebook and the old map on the table are the ones of the interface.
    _board.Things.NotebookTouched += _hud.ToggleActivity;
    _board.Things.MapTouched += _hud.ToggleMinimap;
    _board.Things.MusicTouched += _hud.OpenRecords;
    _hud.OnActivityShown += _board.Things.ShowNotebook;
  }

  private void ApplyFullState(GameStatePacket packet) {
    var isIncrementalRefresh = _hasInitialFocus &&
      _state.GameId == packet.GameId &&
      _state.WorldSize == packet.WorldSize &&
      _state.WorldSize > 0;

    if (isIncrementalRefresh) {
      var cells = (int)(_state.WorldSize * _state.WorldSize);
      var oldTiles = new ulong[cells];
      var oldTroops = new uint[cells];
      var oldOverlays = new byte[cells];
      var oldStatuses = new byte[cells];
      var oldExplored = new bool[cells];
      for (var i = 0; i < cells; i++) {
        var idx = (uint)i;
        oldTiles[i] = _state.Grid[idx].Raw;
        oldTroops[i] = _state.Troops[idx].Raw;
        oldOverlays[i] = idx < _state.TileOverlays.Length ? _state.TileOverlays[idx] : (byte)0;
        oldStatuses[i] = idx < _state.TroopStatuses.Length ? _state.TroopStatuses[idx] : (byte)0;
        oldExplored[i] = _state.IsTileExplored(_state.Grid.IndexToGridPosition(idx));
      }
      var oldNames = _state.NewNames.ToDictionary();

      _state.LoadState(packet, _network.PlayerId);

      var changed = new List<uint>();
      for (var i = 0; i < cells; i++) {
        var idx = (uint)i;
        var pos = _state.Grid.IndexToGridPosition(idx);
        var newOverlay = idx < _state.TileOverlays.Length ? _state.TileOverlays[idx] : (byte)0;
        var newStatus = idx < _state.TroopStatuses.Length ? _state.TroopStatuses[idx] : (byte)0;
        if (_state.Grid[idx].Raw != oldTiles[i] ||
            _state.Troops[idx].Raw != oldTroops[i] ||
            newOverlay != oldOverlays[i] ||
            newStatus != oldStatuses[i] ||
            _state.NewNames.GetValueOrDefault(idx) != oldNames.GetValueOrDefault(idx) ||
            _state.IsTileExplored(pos) != oldExplored[i]) {
          changed.Add(idx);
        }
      }
      if (changed.Count > 0)
        _board.RefreshTiles(_state, changed);
    } else {
      _state.LoadState(packet, _network.PlayerId);
      _camera.ConfigureBounds(_state.WorldSize, BoardRenderer.TILE_SIZE);
      _board.RenderFull(_state);

      if (!_hasInitialFocus) {
        _hasInitialFocus = true;
        var start = _state.FindMyCapital() ?? new Vector2I((int)(_state.WorldSize / 2), (int)(_state.WorldSize / 2));
        // A match begins with a look at the whole table.
        if (_state.Turn <= 1 && !_state.Over) {
          _camera.LeanIn(start);
          if (_state.House != HouseRules.None) _hud.ShowToast($"House rules: {string.Join(", ", Lobby.NamesOf(_state.House))}", UiTheme.Brass);
        }
        else _camera.FocusOnTile(start, instant: true);
      }
    }

    if (_selectedTile is { } sel && !_state.IsInside(sel)) _selectedTile = null;
    _hud.IsShared = IsShared;
    _hud.IsToday = _network.Daily is { } daily && daily.GameId == _state.GameId;
    RecomputeSelectionAndRefresh();

    if (_state.Over) {
      _hasClock = false;
      _lastClockSecond = long.MinValue;
      _lastClockOverdue = false;
      _hud.UpdateClock(0, 0, 0, false, false);
      _network.RequestEnding(_state.GameId);
      if (_curtain == null) ShowResults();
    }
  }

  private void ApplyClock(GameClockPacket packet) {
    _clockMode = packet.TimerMode;
    _clockPlayerId = packet.PlayerId;
    _clockRemainingMs = packet.DeadlineUnixMilliseconds - packet.ServerUnixMilliseconds;
    _clockReceivedAt = Time.GetTicksMsec();
    _hasClock = true;
    var sec = _clockRemainingMs <= 0 ? 0L : (_clockRemainingMs + 999) / 1000;
    var overdue = CanResolveOverdue(_clockRemainingMs);
    _lastClockSecond = sec;
    _lastClockOverdue = overdue;
    _hud.UpdateClock(_clockMode, _clockPlayerId, _clockRemainingMs, true, overdue);
  }

  private bool CanResolveOverdue(long remainingMs) =>
    _hasClock && _clockMode == TIMER_DAILY && !_state.Over &&
    _state.CurrentPlayerId != _state.MyPlayerId &&
    (_state.MyPlayer?.Alive ?? false) &&
    remainingMs <= 0;

  /// <summary>
  /// Sends an order, one at a time: the second click of somebody in a hurry would ask for something that has just been
  /// done, and get a refusal.
  /// </summary>
  private void Order(Action send) {
    if (!_state.IsMyTurn || IsWaitingForAnswer || IsCatchingUp) return;
    _orderedAt = Math.Max(1, Time.GetTicksMsec());
    send();
  }

  private bool IsWaitingForAnswer => _orderedAt != 0 && Time.GetTicksMsec() - _orderedAt < ORDER_TIMEOUT_MS;

  /// <summary>Whether one of the player's cities has grown and waits to know what to give.</summary>
  private bool HasGifts(Vector2I pos) => _state.GetCityAt(pos) is { PendingRewardLevel: >= 2 } city && city.Owner == (int)_state.MyPlayerId;

  private void HandleTileClicked(Vector2I tile) {
    if (_hud.IsModalOpen || _replayOverlay.Visible || _state.GameId == 0 || !_state.IsInside(tile)) return;

    if (!_state.IsSpectator && Input.IsKeyPressed(Key.Alt)) {
      if (_state.IsTileExplored(tile)) _network.SendMapPing(_state.GameId, tile);
      return;
    }

    if (_iceTargets.Count > 0) {
      var isIce = _iceTargets.Contains(tile);
      if (isIce && !CanAim) return;
      if (isIce && _selectedTile is { } breaker) BreakIce(breaker, tile);
      else StopAiming();
      return;
    }

    if (_selectedTile is { } from && _state.IsMyTurn) {
      var isStep = _reachableTiles.Contains(tile);
      if (isStep || _attackTargets.Any(t => t.Position == tile)) {
        if (!CanAim) return;
        Order(() => {
          if (isStep) _network.MoveTroop(_state.GameId, _state.Turn, from, tile);
          else _network.Attack(_state.GameId, _state.Turn, from, tile);
        });
        return;
      }
    }

    // The first click is for the unit, the second for what is below it, the third puts everything back.
    if (_selectedTile != tile) SelectTile(tile);
    else if (!_looksAtGround && _state.IsTileExplored(tile) && _state.Troops[tile].IsValid()) SelectTile(tile, ground: true);
    else SelectTile(null);
    if (_selectedTile is { } picked) WaitForAnotherClick(picked);
  }

  private void HandleTileHovered(Vector2I? tile) {
    if (_hud.IsModalOpen || _replayOverlay.Visible || _state.GameId == 0) {
      if (_hoveredTile != null) {
        _hoveredTile = null;
        _board.SetHoveredTile(null);
      }
      _board.SetAttackPreview(_state, null);
      return;
    }

    var validTile = tile is { } t && _state.IsInside(t) ? t : (Vector2I?)null;
    if (validTile == _hoveredTile) return;
    _hoveredTile = validTile;
    _board.SetHoveredTile(_hoveredTile);
    RefreshHover();
  }

  private void SelectTile(Vector2I? tile, bool ground = false) {
    if (tile != null && (tile != _selectedTile || ground != _looksAtGround)) SoundManager.Instance?.PlaySelect();
    if (tile != _selectedTile) _camera.LetGo();
    _iceTargets = [];
    (_selectedTile, _looksAtGround) = (tile, ground);
    RecomputeSelectionAndRefresh();
  }

  private void RecomputeSelectionAndRefresh() {
    if (_selectedTile is { } at && !_state.Troops[at].IsValid()) _looksAtGround = false;
    if (_selectedTile is { } sel && !_looksAtGround && _state.IsMyTurn) {
      _reachableTiles = _state.GetReachableTiles(sel);
      _attackTargets = _state.GetAttackableTargets(sel);
    }
    else {
      _reachableTiles = [];
      _attackTargets = [];
    }

    // While somebody chooses which ice to break, a click doesn't mean anything else.
    if (_iceTargets.Count > 0) {
      _iceTargets = _selectedTile is { } breaker && !_looksAtGround ? _state.IceAround(breaker) : [];
      if (_iceTargets.Count > 0) (_reachableTiles, _attackTargets) = ([], []);
    }

    if (_hud.OfferingCity is { } generous && !HasGifts(generous)) _hud.CloseCityRewardModal();
    var threat = _selectedTile is { } enemy && !_looksAtGround ? _state.ImagineThreat(enemy) : null;
    _board.UpdateHighlights(_state, _selectedTile, _reachableTiles, _attackTargets, SelectedCity(), threat, _iceTargets);
    RefreshHud();
  }

  /// <summary>Breaks the only ice around a unit, or asks which one if there is more.</summary>
  private void AimAtIce(Vector2I unit) {
    var ice = _state.IceAround(unit);
    if (ice.Count == 1) BreakIce(unit, ice[0]);
    else {
      _iceTargets = ice;
      RecomputeSelectionAndRefresh();
    }
  }

  private void BreakIce(Vector2I unit, Vector2I ice) {
    _iceTargets = [];
    Order(() => _network.PerformTileAction(_state.GameId, _state.Turn, ice, TileActionKind.BreakIce, unit));
  }

  private void StopAiming() {
    _iceTargets = [];
    RecomputeSelectionAndRefresh();
  }

  /// <summary>The city whose land is in question: the one selected, or the one that the selected ground belongs to.</summary>
  private uint SelectedCity() {
    if (_selectedTile is not { } sel || !_state.IsTileExplored(sel)) return 0;
    if (_state.Troops[sel].IsValid() && !_looksAtGround) return 0;
    var tile = _state.Grid[sel];
    return tile.Owner > 0 ? (uint)tile.City : 0;
  }

  /// <summary>The attack below the pointer, or what would come out of it if the selected unit could.</summary>
  private AttackTargetInfo? FindHoveredAttack() {
    if (_hoveredTile is not { } hov) return null;
    foreach (var target in _attackTargets) {
      if (target.Position == hov) return target;
    }
    return _selectedTile is { } sel && !_looksAtGround && !_reachableTiles.Contains(hov) ? _state.ImagineDuel(sel, hov) : null;
  }

  private void RefreshHud() {
    var hoveredAttack = FindHoveredAttack();
    _board.SetAttackPreview(_state, hoveredAttack);
    _hud.RefreshState(_state, _selectedTile, _hoveredTile, hoveredAttack, _reachableTiles, _looksAtGround);
  }

  private void RefreshHover() {
    var hoveredAttack = FindHoveredAttack();
    _board.SetAttackPreview(_state, hoveredAttack);
    _hud.RefreshHover(_state, _selectedTile, _hoveredTile, hoveredAttack, _reachableTiles);
  }

  private void MaybeFollowOpponentAction(uint actingPlayerId, Vector2I tile) {
    if (Settings.Instance is { Follow: false } || _state.IsMyTurn || actingPlayerId == _state.MyPlayerId ||
        !_state.IsInside(tile) || !_state.IsTileExplored(tile))
      return;
    if (_lastManualPanMs != 0 && Time.GetTicksMsec() - _lastManualPanMs < MANUAL_PAN_GRACE_MS)
      return;
    _camera.FocusOnTile(tile, instant: false);
  }

  private void FocusCapital() {
    if (_state.FindMyCapital() is { } cap) _camera.FocusOnTile(cap, instant: false);
  }

  private void FocusNextUnactedUnit() {
    if (!_state.IsMyTurn) return;
    if (_state.FindNextUnactedUnit(_selectedTile) is { } next) {
      SelectTile(next);
      HoldOrders(AFTER_KEY_MS);
      _camera.FocusOnTile(next, instant: false);
    }
    else {
      _hud.ShowToast("All units have acted this turn!", UiTheme.Success);
    }
  }

  private void ReturnToLobby() {
    if (_state.GameId != 0) {
      if (_state.IsSpectator) _network.StopSpectate(_state.GameId);
      else _network.CloseGame(_state.GameId);
    }
    _network.ClearActiveGame();
    _network.SitBack();
    GetTree().ChangeSceneToFile("res://src/Lobby.tscn");
  }

  // --- Network event handlers ---

  private void OnGameState(GameStatePacket packet) {
    if (packet.Result != GameActionResult.Ok) {
      _hud.ShowToast(TechCatalog.ActionResultMessage(packet.Result), UiTheme.Danger);
      return;
    }
    if (_state.GameId != 0 && packet.GameId != _state.GameId) return;
    if (_passing) ChangeSeats();
    else if (_state.GameId != 0 && _network.TakeMissed(packet) is { } missed && !packet.Over) CatchUp(missed, packet);
    else ApplyFullState(packet);
  }

  private void OnGameClock(GameClockPacket packet) {
    if (_state.GameId != 0 && packet.GameId != _state.GameId) return;
    ApplyClock(packet);
  }

  private void OnTroopMoved(TroopMovedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    _story.Tell(packet);
    MaybeFollowOpponentAction(packet.PlayerId, packet.To);
    if (_selectedTile == packet.From) (_selectedTile, _looksAtGround) = (packet.To, false);
    RecomputeSelectionAndRefresh();
  }

  /// <summary>Fights that the player is in decide when the music changes.</summary>
  private void HearFight(int weight) {
    _drums.Fight(weight);
    if (_drums.War) MusicPlayer.Instance?.Play(Mood.War);
  }

  private void OnCombat(CombatPacket packet) {
    if (packet.GameId != _state.GameId) return;
    var defender = _state.IsInside(packet.Target) ? _state.Troops[packet.Target] : default;
    if (packet.PlayerId == _state.MyPlayerId || defender.Player == _state.MyPlayerId) HearFight(1);
    _story.Tell(packet);
    MaybeFollowOpponentAction(packet.PlayerId, packet.Target);
    if (_selectedTile == packet.From) (_selectedTile, _looksAtGround) = (packet.AttackerKilled ? null : packet.AttackerPosition, false);
    RecomputeSelectionAndRefresh();
  }

  private void OnTroopTrained(TroopTrainedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    _story.Tell(packet);
    MaybeFollowOpponentAction(packet.PlayerId, packet.Position);
    RecomputeSelectionAndRefresh();
  }

  private void OnLandChanged(LandChangedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    _story.Tell(packet);
    RecomputeSelectionAndRefresh();
  }

  private void OnTechResearched(TechResearchedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    _story.Tell(packet);
    RecomputeSelectionAndRefresh();
  }

  private void OnBuildingBuilt(BuildingBuiltPacket packet) {
    if (packet.GameId != _state.GameId) return;
    _story.Tell(packet);
    MaybeFollowOpponentAction(packet.PlayerId, packet.Position);
    RecomputeSelectionAndRefresh();
  }

  private void OnCityCaptured(CityCapturedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    var loser = _state.IsInside(packet.Position) ? _state.GetCityAt(packet.Position)?.Owner ?? 0 : 0;
    if (loser != 0 && (loser == (int)_state.MyPlayerId || packet.PlayerId == _state.MyPlayerId)) HearFight(3);
    _story.Tell(packet);
    MaybeFollowOpponentAction(packet.PlayerId, packet.Position);
    RecomputeSelectionAndRefresh();
  }

  private void OnCityRewardChosen(CityRewardChosenPacket packet) {
    if (packet.GameId != _state.GameId) return;
    _story.Tell(packet);
    RecomputeSelectionAndRefresh();
    if (packet.PlayerId == _state.MyPlayerId) OfferReward(packet.Position);
  }

  /// <summary>
  /// Lets the player choose between the gifts of a city that has grown, once what made it grow has been seen. When that
  /// one has nothing left to give, it is the turn of another.
  /// </summary>
  private void OfferReward(Vector2I first) {
    GetTree().CreateTimer(REWARD_DELAY).Timeout += () => {
      if (!IsInstanceValid(this) || !IsInsideTree() || !_state.IsMyTurn || _hud.IsModalOpen) return;
      if (IsWaitingForAnswer) {
        // The order that is on its way may be the choice of this very gift.
        OfferReward(first);
        return;
      }
      IMatch match = _state;
      var city = HasGifts(first) ? first : match.CityIdsOf((int)_state.MyPlayerId).Select(match.FindCityPosition).FirstOrDefault(pos => pos is { } at && HasGifts(at));
      if (city is not { } place) return;
      _hud.ShowCityRewardModal(place, _state.CityNameAt(place), _state.GetCityAt(place)!.Value.PendingRewardLevel);
    };
  }

  /// <summary>
  /// The player has been at the workbench: the others see it with the next thing that happens, but nobody likes to wait for their own crest. The
  /// paint of a match stays the one it began with.
  /// </summary>
  private void OnPainted() {
    if (_state.MyPlayer is not { } me || me.AccountId != _network.PlayerId || me.Kit == MySet.Kit) return;
    me.Kit = MySet.Kit;
    _board.RenderFull(_state);
    RecomputeSelectionAndRefresh();
  }

  /// <summary>Somebody has painted the sign of a city again.</summary>
  private void OnCityRenamed(CityRenamedPacket packet) {
    if (packet.GameId != _state.GameId || !_state.IsInside(packet.Position)) return;
    if (packet.Result != GameActionResult.Ok) {
      _hud.ShowToast(TechCatalog.ActionResultMessage(packet.Result), UiTheme.Danger);
      return;
    }
    var before = _state.CityNameAt(packet.Position);
    _state.NameCity(packet.Position, packet.Name);
    _board.RefreshTiles(_state, [_state.Grid.GridPositionToIndex(packet.Position)]);
    var who = packet.PlayerId == _state.MyPlayerId ? "You call" : $"{_story.PlayerName(packet.PlayerId)} calls";
    _hud.AddActivity($"{who} {before} {_state.CityNameAt(packet.Position)} now", _state.ColorOf(packet.PlayerId));
    RefreshHud();
  }

  private void OnTileActionApplied(TileActionAppliedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    _story.Tell(packet);
    MaybeFollowOpponentAction(packet.PlayerId, packet.Position);
    RecomputeSelectionAndRefresh();
  }

  private void OnDiplomacyActionSucceeded(DiplomacyActionSuccessPacket packet) {
    if (packet.GameId != _state.GameId) return;
    _story.Tell(packet);
    RecomputeSelectionAndRefresh();
  }

  private void OnDiplomacyActionFailed(DiplomacyActionFailurePacket packet) {
    if (packet.GameId != _state.GameId) return;
    SoundManager.Instance?.PlayError();
    _hud.ShowToast(TechCatalog.ActionResultMessage(packet.Result), UiTheme.Danger);
  }

  private void OnChatMessage(ChatMessagePacket packet) {
    if (packet.GameId != _state.GameId) return;
    var player = _state.Players.FirstOrDefault(p => p.AccountId == packet.SenderId) ??
      _state.Players.FirstOrDefault(p => p.PlayerId == packet.SenderId);
    var name = player != null
      ? (!string.IsNullOrWhiteSpace(player.Name) ? player.Name : $"Player {player.PlayerId}")
      : (!string.IsNullOrWhiteSpace(packet.SenderName) ? packet.SenderName : "Player");
    var color = player != null ? _state.ColorOf(player.PlayerId) : UiTheme.Sea;
    if (player is { IsBot: true } && Settings.Instance is { BotsTalk: false }) return;
    _hud.AddChatMessage(name, packet.Text, color, player);
  }

  private void OnReaction(ReactionPacket packet) {
    if (packet.GameId != _state.GameId || _state.GetPlayer(packet.PlayerId) is not { } player) return;
    if (player.IsBot && Settings.Instance is { BotsTalk: false }) return;
    _hud.ShowReaction(player, packet.Reaction);
  }

  private void AskAdvice() {
    if (_state.IsMyTurn && !IsCatchingUp) _network.AskAdvice(_state.GameId);
  }

  /// <summary>Somebody at the table has an idea: the piece it's about comes up, and the place where it should go is marked.</summary>
  private void OnAdvice(AdvicePacket packet) {
    if (packet.GameId != _state.GameId || !_state.IsMyTurn || _state.GetPlayer(packet.Adviser) is not { } adviser) return;
    _hud.ShowAdvice(adviser, WordsOfAdvice.For(_state, packet));
    if (packet.Advice is Advice.EndTurn or Advice.Research or Advice.Diplomacy || !_state.IsInside(packet.From) || !_state.IsInside(packet.To)) return;
    var isAboutUnit = _state.Troops[packet.From].IsValid() && packet.Advice is not (Advice.Train or Advice.Build or Advice.Reward);
    if (_selectedTile != packet.From || _looksAtGround == isAboutUnit) SelectTile(packet.From, ground: !isAboutUnit);
    HoldOrders(AFTER_ADVICE_MS);
    _camera.FocusOnTile(packet.To, instant: false);
    _board.SpawnMapPing(packet.To, _state.ColorOf(adviser.PlayerId), 0);
  }

  private void OnMapPing(MapPingPacket packet) {
    if (packet.GameId != _state.GameId || !_state.IsInside(packet.Tile)) return;
    var player = _state.Players.FirstOrDefault(p => p.PlayerId == packet.SenderId) ??
      _state.Players.FirstOrDefault(p => p.AccountId == packet.SenderId);
    var senderName = player != null
      ? (!string.IsNullOrWhiteSpace(player.Name) ? player.Name : $"Player {player.PlayerId}")
      : _story.PlayerName(packet.SenderId);
    var color = player != null ? _state.ColorOf(player.PlayerId) : _state.ColorOf(packet.SenderId);
    _board.SpawnMapPing(packet.Tile, color, packet.PingKind);
    SoundManager.Instance?.PlaySelect();
    _hud.AddActivity($"{senderName} pinged ({packet.Tile.X}, {packet.Tile.Y})", color);
  }

  /// <summary>There are other matches in the world.</summary>
  private void OnCalledBack(YourTurnPacket call) {
    SoundManager.Instance?.PlayYourTurn();
    if (!DisplayServer.WindowIsFocused()) DisplayServer.WindowRequestAttention();
    Rulebook.Tell(_network.CallFor(call));
    _hud.ShowToast(_network.CallFor(call), UiTheme.Success);
    _hud.AddActivity(_network.CallFor(call), UiTheme.Success);
  }

  /// <summary>Somebody else has begun a match that the player was waiting for. This one goes on.</summary>
  private void OnAnotherGameStarted(GameStartedPacket started) {
    if (started.LobbyId == _state.GameId || _network.Lobbies.FirstOrDefault(table => table.Id == started.LobbyId) is not { } table) return;
    SoundManager.Instance?.PlaySelect();
    _hud.ShowToast($"{table.Name} has started", UiTheme.Sea);
    _hud.AddActivity($"{table.Name} has started", UiTheme.Sea);
  }

  private void OnTurnStarted(TurnStartedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    _story.Tell(packet);
    (_selectedTile, _looksAtGround) = (null, false);
    _hud.CloseCityRewardModal();
    RecomputeSelectionAndRefresh();
    Rulebook.Tell(packet.PlayerId == _state.MyPlayerId ? "It's your turn" : "");

    var turnSubtitle = _state.MaxTurns > 0 ? $"Turn {packet.Turn} of {_state.MaxTurns}" : $"Turn {packet.Turn}";
    if (packet.PlayerId == _state.MyPlayerId) {
      _drums.NewTurn();
      if (!_drums.War) MusicPlayer.Instance?.Play(Mood.Match);
      _hud.ShowTurnBanner("Your turn", turnSubtitle, UiTheme.Success);
      DisplayServer.WindowRequestAttention();
      _hud.AddActivity($"Turn {packet.Turn}: your turn", UiTheme.Success);
      // Gifts put off until later, or won while the others were playing.
      OfferReward(_state.FindMyCapital() ?? Vector2I.Zero);
    }
    else {
      _hud.AddActivity($"Turn {packet.Turn}: {_story.PlayerName(packet.PlayerId)}'s turn", _state.ColorOf(packet.PlayerId));
      MaybePassTheComputer();
    }
  }

  private void OnPlayerEliminated(PlayerEliminatedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    _story.Tell(packet);
    RecomputeSelectionAndRefresh();
  }

  private void OnGameOver(GameOverPacket packet) {
    if (packet.GameId != _state.GameId) return;
    _state.ApplyGameOver(packet);
    Rulebook.Tell("The match is over");
    // The answer is there before the results are.
    _network.RequestEnding(packet.GameId);
    var won = packet.Winner != 0 && (packet.Winner == _state.MyPlayerId || _state.AreTeammates(_state.MyPlayerId, packet.Winner));
    MusicPlayer.Instance?.Play(won ? Mood.Victory : Mood.Defeat);
    // Who plays without music still hears how it ended.
    if (Settings.Instance is { Music: <= 0f }) {
      if (won) SoundManager.Instance?.PlayVictory();
      else SoundManager.Instance?.PlayDefeat();
    }
    _hasClock = false;
    _lastClockSecond = long.MinValue;
    _lastClockOverdue = false;
    _hud.UpdateClock(0, 0, 0, false, false);
    SelectTile(null);
    PlayTheEnd(packet.Winner);
  }

  /// <summary>Whoever has lost falls, whoever has won hops: everybody can look at the board before the results cover it.</summary>
  private void PlayTheEnd(uint winner) {
    var seconds = _board.Celebrate(_state, winner);
    if (seconds <= 0f) {
      ShowResults();
      return;
    }
    _hud.ClearTheView();
    _camera.StepBack(0.12f, 0.05f, BoardRenderer.HomeOf(_state, winner) ?? _state.FindMyCapital() ?? Vector2I.Zero);
    _curtain?.QueueFree();
    AddChild(_curtain = new Timer { OneShot = true, Autostart = true, WaitTime = seconds });
    _curtain.Timeout += ShowResults;
  }

  private void ShowResults() {
    _curtain?.QueueFree();
    _curtain = null;
    _hud.ShowGameOver(_state);
    if (_today || _network.Daily is not { } today || today.GameId != _state.GameId) return;
    _today = true;
    _hud.ShowDailyResult(today, _network.AtHome);
    _network.RequestDaily();
  }

  private void OnDaily(DailyPacket today) {
    if (_today) _hud.ShowDailyResult(today, _network.AtHome);
  }

  private void OnMatchReplayReceived(MatchReplayPacket packet) {
    if (packet.GameId != _state.GameId) return;
    if (packet.Result == GameActionResult.Ok)
      _replayOverlay.Open(packet);
    else
      _hud.ShowToast($"Replay unavailable: {TechCatalog.ActionResultMessage(packet.Result)}", UiTheme.Danger);
  }

  private void OnActionResult(string action, GameActionResult result) {
    _orderedAt = 0;
    if (result == GameActionResult.Ok) return;
    _hud.ShowToast($"{action}: {TechCatalog.ActionResultMessage(result)}", UiTheme.Danger);
  }

  private void OnMembershipResult(MembershipResultPacket packet) {
    if (packet.GameId != _state.GameId) return;
    if (packet.Result != GameActionResult.Ok) {
      _hud.ShowToast(TechCatalog.ActionResultMessage(packet.Result), UiTheme.Danger);
    }
  }

  private void OnDisconnected() {
    if (_network.IsElsewhere) {
      GetTree().ChangeSceneToFile("res://src/Game.tscn");
      return;
    }
    _orderedAt = 0;
    _hasClock = false;
    _lastClockSecond = long.MinValue;
    _lastClockOverdue = false;
    _hud.UpdateClock(0, 0, 0, false, false);
    _hud.ShowToast("The connection is gone. Trying again...", UiTheme.Danger);
  }

  private void OnAuthenticated(bool ok) {
    if (!ok || _state.GameId == 0) return;
    _hud.ShowToast("Back at the table", UiTheme.Sea);
    // The server has seen the owner of the computer come in, but it may be a friend who was sitting there.
    if (IsShared && !_state.Over && _state.MyPlayerId != 0) _network.SitDown(_state.GameId, _state.MyPlayerId);
    else _network.OpenGame(_state.GameId);
  }
}
