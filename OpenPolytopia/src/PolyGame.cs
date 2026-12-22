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
  private ReplayOverlay _replayOverlay = null!;

  private Vector2I? _selectedTile;
  /// <summary>Whether the selection is about the ground, and not about the unit that stands on it.</summary>
  private bool _looksAtGround;
  private Vector2I? _hoveredTile;
  private HashSet<Vector2I> _reachableTiles = [];
  private List<AttackTargetInfo> _attackTargets = [];

  /// <summary>When the last order was sent, 0 once the server has answered.</summary>
  private ulong _orderedAt;
  private bool _hasInitialFocus;
  private ulong _lastManualPanMs;
  private bool _hasClock;
  private uint _clockMode;
  private uint _clockPlayerId;
  private long _clockRemainingMs;
  private ulong _clockReceivedAt;
  private long _lastClockSecond = long.MinValue;
  private bool _lastClockOverdue;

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

    WireEvents();
    SoundManager.Instance?.Listen(_network);
    MusicPlayer.Instance?.Play(Mood.Match);

    if (_network.ActiveGameState is { Result: GameActionResult.Ok } active) {
      ApplyFullState(active);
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

  public override void _Process(double delta) {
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

    switch (key.Keycode) {
      case Key.T:
        _hud.ToggleTechTree(_state);
        GetViewport().SetInputAsHandled();
        break;
      case Key.C:
        FocusCapital();
        GetViewport().SetInputAsHandled();
        break;
      case Key.G:
        _hud.ToggleMinimap();
        GetViewport().SetInputAsHandled();
        break;
      case Key.Tab:
      case Key.N:
      case Key.Space:
        FocusNextUnactedUnit();
        GetViewport().SetInputAsHandled();
        break;
      case Key.Enter:
      case Key.KpEnter:
        _hud.PressEndTurn();
        GetViewport().SetInputAsHandled();
        break;
      case Key.Escape:
        if (_hud.CloseSidePanel()) {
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

  private void Sub(Action subscribe, Action unsubscribe) {
    subscribe();
    _cleanups.Add(unsubscribe);
  }

  private void WireEvents() {
    Sub(() => _network.OnGameState += OnGameState, () => _network.OnGameState -= OnGameState);
    Sub(() => _network.OnGameClock += OnGameClock, () => _network.OnGameClock -= OnGameClock);
    Sub(() => _network.OnTroopMoved += OnTroopMoved, () => _network.OnTroopMoved -= OnTroopMoved);
    Sub(() => _network.OnCombat += OnCombat, () => _network.OnCombat -= OnCombat);
    Sub(() => _network.OnTroopTrained += OnTroopTrained, () => _network.OnTroopTrained -= OnTroopTrained);
    Sub(() => _network.OnTechResearched += OnTechResearched, () => _network.OnTechResearched -= OnTechResearched);
    Sub(() => _network.OnBuildingBuilt += OnBuildingBuilt, () => _network.OnBuildingBuilt -= OnBuildingBuilt);
    Sub(() => _network.OnCityCaptured += OnCityCaptured, () => _network.OnCityCaptured -= OnCityCaptured);
    Sub(() => _network.OnCityRewardChosen += OnCityRewardChosen, () => _network.OnCityRewardChosen -= OnCityRewardChosen);
    Sub(() => _network.OnTileActionApplied += OnTileActionApplied, () => _network.OnTileActionApplied -= OnTileActionApplied);
    Sub(() => _network.DiplomacyActionSucceeded += OnDiplomacyActionSucceeded, () => _network.DiplomacyActionSucceeded -= OnDiplomacyActionSucceeded);
    Sub(() => _network.DiplomacyActionFailed += OnDiplomacyActionFailed, () => _network.DiplomacyActionFailed -= OnDiplomacyActionFailed);
    Sub(() => _network.OnChatMessage += OnChatMessage, () => _network.OnChatMessage -= OnChatMessage);
    Sub(() => _network.OnMapPing += OnMapPing, () => _network.OnMapPing -= OnMapPing);
    Sub(() => _network.OnTurnStarted += OnTurnStarted, () => _network.OnTurnStarted -= OnTurnStarted);
    Sub(() => _network.OnPlayerEliminated += OnPlayerEliminated, () => _network.OnPlayerEliminated -= OnPlayerEliminated);
    Sub(() => _network.OnGameOver += OnGameOver, () => _network.OnGameOver -= OnGameOver);
    Sub(() => _network.MatchReplayReceived += OnMatchReplayReceived, () => _network.MatchReplayReceived -= OnMatchReplayReceived);
    Sub(() => _network.OnActionResult += OnActionResult, () => _network.OnActionResult -= OnActionResult);
    Sub(() => _network.OnMembershipResult += OnMembershipResult, () => _network.OnMembershipResult -= OnMembershipResult);
    Sub(() => _network.OnDisconnected += OnDisconnected, () => _network.OnDisconnected -= OnDisconnected);
    Sub(() => _network.OnAuthenticated += OnAuthenticated, () => _network.OnAuthenticated -= OnAuthenticated);

    _camera.OnTileClicked += HandleTileClicked;
    _camera.OnTileHovered += HandleTileHovered;

    _hud.OnEndTurnPressed += () => {
      Order(() => _network.EndTurn(_state.GameId, _state.Turn));
    };
    _hud.OnBackToLobbyPressed += ReturnToLobby;
    _hud.OnLeaveSpectatePressed += ReturnToLobby;
    _hud.OnRematchPressed += () => {
      NetworkNode.PendingRematch = true;
      ReturnToLobby();
    };
    _hud.OnWatchTimelapsePressed += () => {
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
    _hud.OnNextUnitPressed += FocusNextUnactedUnit;
    _hud.OnMinimapJump += tile => _camera.FocusOnTile(tile, instant: false);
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
        _camera.FocusOnTile(start, instant: true);
      }
    }

    if (_selectedTile is { } sel && !_state.IsInside(sel)) _selectedTile = null;
    RecomputeSelectionAndRefresh();

    if (_state.Over) {
      _hasClock = false;
      _lastClockSecond = long.MinValue;
      _lastClockOverdue = false;
      _hud.UpdateClock(0, 0, 0, false, false);
      _hud.ShowGameOver(_state);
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
    var now = Time.GetTicksMsec();
    if (!_state.IsMyTurn || (_orderedAt != 0 && now - _orderedAt < ORDER_TIMEOUT_MS)) return;
    _orderedAt = Math.Max(1, now);
    send();
  }

  private void HandleTileClicked(Vector2I tile) {
    if (_hud.IsModalOpen || _replayOverlay.Visible || _state.GameId == 0 || !_state.IsInside(tile)) return;

    if (!_state.IsSpectator && Input.IsKeyPressed(Key.Alt)) {
      if (_state.IsTileExplored(tile)) _network.SendMapPing(_state.GameId, tile);
      return;
    }

    if (_selectedTile is { } from && _state.IsMyTurn) {
      if (_reachableTiles.Contains(tile)) {
        Order(() => _network.MoveTroop(_state.GameId, _state.Turn, from, tile));
        return;
      }
      if (_attackTargets.Any(t => t.Position == tile)) {
        Order(() => _network.Attack(_state.GameId, _state.Turn, from, tile));
        return;
      }
    }

    // The first click is for the unit, the second for what is below it, the third puts everything back.
    if (_selectedTile != tile) SelectTile(tile);
    else if (!_looksAtGround && _state.IsTileExplored(tile) && _state.Troops[tile].IsValid()) SelectTile(tile, ground: true);
    else SelectTile(null);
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

    _board.UpdateHighlights(_state, _selectedTile, _reachableTiles, _attackTargets, SelectedCity());
    RefreshHud();
  }

  /// <summary>The city whose land is in question: the one selected, or the one that the selected ground belongs to.</summary>
  private uint SelectedCity() {
    if (_selectedTile is not { } sel || !_state.IsTileExplored(sel)) return 0;
    if (_state.Troops[sel].IsValid() && !_looksAtGround) return 0;
    var tile = _state.Grid[sel];
    return tile.Owner > 0 ? (uint)tile.City : 0;
  }

  private AttackTargetInfo? FindHoveredAttack() {
    if (_hoveredTile is { } hov) {
      foreach (var target in _attackTargets) {
        if (target.Position == hov) return target;
      }
    }
    return null;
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
    GetTree().ChangeSceneToFile("res://src/Lobby.tscn");
  }

  private readonly record struct TileSnapshot(Vector2I Pos, Tile OldTile, CityData? OldCity, TroopData OldTroop);

  /// <summary>Applies an update and shows what changed: growing cities, wounds, losses, achievements.</summary>
  /// <param name="update">What changed.</param>
  /// <param name="told">Tiles whose units already have an animation of their own.</param>
  private void ApplyUpdateWithFeedback(GameUpdate update, params ReadOnlySpan<Vector2I> told) {
    var before = _state.MyPlayer;
    var snapshots = TakeSnapshots(update, out var changed);
    _state.ApplyUpdate(update);
    ShowChanges(before, snapshots, changed, told);
  }

  private List<TileSnapshot> TakeSnapshots(GameUpdate update, out uint[] changed) {
    var cells = _state.Grid.Size * _state.Grid.Size;
    var snapshots = new List<TileSnapshot>(update.Tiles.Count);
    var seen = new HashSet<uint>(update.Tiles.Count);
    changed = new uint[update.Tiles.Count];
    for (var i = 0; i < update.Tiles.Count; i++) {
      var index = update.Tiles[i].Index;
      changed[i] = index;
      if (index >= cells || !seen.Add(index)) continue;
      var pos = _state.Grid.IndexToGridPosition(index);
      // What has just come out of the fog is new to the player, but it did not happen now.
      if (_state.IsTileExplored(index)) snapshots.Add(new TileSnapshot(pos, _state.Grid[index], _state.GetCityAt(pos), _state.Troops[pos]));
    }
    return snapshots;
  }

  private void ShowChanges(GamePlayerData? before, List<TileSnapshot> snapshots, uint[] changed, params ReadOnlySpan<Vector2I> told) {
    _board.RefreshTiles(_state, changed);
    foreach (var snap in snapshots) {
      ShowGroundChange(snap);
      if (!told.Contains(snap.Pos)) ShowTroopChange(snap, snapshots);
    }
    if (before != null && _state.MyPlayer is { } me) ShowAchievements(before, me);
  }

  private void ShowGroundChange(in TileSnapshot snap) {
    var (tile, city) = (_state.Grid[snap.Pos], _state.GetCityAt(snap.Pos));
    var gold = UiTheme.BrassLight;
    if (snap.OldTile.Ruin && !tile.Ruin) {
      SoundManager.Instance?.PlayRuin();
      _board.SpawnBurst(snap.Pos, gold, 10);
    }

    if (snap.OldCity is { Level: > 0 } oldCity && city is { } grown && grown.Level > oldCity.Level) {
      SoundManager.Instance?.PlayLevelUp();
      _board.SpawnFloatingText(snap.Pos, $"★ Level {grown.Level}!", gold);
      _board.SpawnBurst(snap.Pos, gold, 12);
      var who = grown.Owner == (int)_state.MyPlayerId ? "Your city" : $"{PlayerName((uint)grown.Owner)}'s city";
      _hud.ShowToast($"{who} reached Level {grown.Level}!", gold);
      _hud.AddActivity($"{who} reached Level {grown.Level}!", gold);
    }

    if (_state.IsMyTurn && city is { } rewardCity && rewardCity.Owner == (int)_state.MyPlayerId &&
        rewardCity.PendingRewardLevel >= 2 &&
        (snap.OldCity is not { } prevCity || prevCity.PendingRewardLevel != rewardCity.PendingRewardLevel)) {
      OfferReward(snap.Pos);
    }
  }

  /// <summary>Numbers over the units that something happened to: splashes, tentacles, rest, a promotion.</summary>
  private void ShowTroopChange(in TileSnapshot snap, List<TileSnapshot> snapshots) {
    var (old, now) = (snap.OldTroop, _state.Troops[snap.Pos]);
    if (!old.IsValid()) return;
    if (!now.IsValid()) {
      if (WentElsewhere(old, snapshots)) return;
      _board.AnimateLoss(snap.Pos);
      _board.SpawnFloatingText(snap.Pos, $"-{old.Hp}!", BoardRenderer.DamageColor);
      return;
    }
    if (now.Player != old.Player) return;

    if (!old.Veteran && now.Veteran && now.Type == old.Type) {
      CelebrateVeteran(snap.Pos, now);
    }
    else if (now.Type != old.Type) {
      if (_state.Troops[old.Type].GrowsInto != now.Type) return;
      var name = TechCatalog.TroopDisplayName(now.Type);
      SoundManager.Instance?.PlayLevelUp();
      _board.SpawnFloatingText(snap.Pos, $"{name}!", UiTheme.BrassLight);
      _board.SpawnBurst(snap.Pos, UiTheme.BrassLight, 10);
      if (now.Player == _state.MyPlayerId) _hud.ShowToast($"Your {TechCatalog.TroopDisplayName(old.Type)} grew into a {name}!", UiTheme.BrassLight);
    }
    else if (now.Hp > old.Hp) {
      _board.SpawnFloatingText(snap.Pos, $"+{now.Hp - old.Hp}", UiTheme.Success);
    }
    else if (now.Hp < old.Hp) {
      _board.SpawnFloatingText(snap.Pos, $"-{old.Hp - now.Hp}", BoardRenderer.DamageColor);
    }
  }

  /// <summary>Whether a unit that left its tile has turned up on another one: pushed, sent away, or dragged along.</summary>
  private bool WentElsewhere(TroopData troop, List<TileSnapshot> snapshots) {
    foreach (var other in snapshots) {
      var now = _state.Troops[other.Pos];
      if (now.IsValid() && now.Type == troop.Type && now.Player == troop.Player && other.OldTroop.Raw != now.Raw) return true;
    }
    return false;
  }

  private void ShowAchievements(GamePlayerData before, GamePlayerData me) {
    var gold = UiTheme.BrassLight;
    if ((me.Lighthouses & ~before.Lighthouses) != 0) {
      SoundManager.Instance?.PlayRuin();
      var found = System.Numerics.BitOperations.PopCount(me.Lighthouses);
      _hud.ShowToast($"You found a lighthouse! People move to your capital ({found} of {Monuments.LIGHTHOUSES})", gold);
      _hud.AddActivity($"Lighthouse found, {found} of {Monuments.LIGHTHOUSES}", gold);
    }
    foreach (var wonder in Monuments.All) {
      if ((me.MonumentsReady & ~before.MonumentsReady & Monuments.Bit(wonder)) == 0) continue;
      SoundManager.Instance?.PlayLevelUp();
      _hud.ShowToast($"You earned the {TechCatalog.WonderName(wonder)}: build it for free on empty land of yours", gold);
      _hud.AddActivity($"Monument earned: {TechCatalog.WonderName(wonder)}", gold);
    }
  }

  private void CelebrateVeteran(Vector2I pos, TroopData troop) {
    var gold = UiTheme.BrassLight;
    var unitName = TechCatalog.TroopDisplayName(troop.Type);
    SoundManager.Instance?.PlayLevelUp();
    _board.SpawnFloatingText(pos, "★ Veteran!", gold);
    _board.SpawnBurst(pos, gold, 10);
    _hud.AddActivity($"{PlayerName(troop.Player)}'s {unitName} became a Veteran!", gold);
  }

  private string PlayerName(uint playerId) =>
    _state.GetPlayer(playerId) is { } p && !string.IsNullOrWhiteSpace(p.Name) ? p.Name : $"Player {playerId}";

  // --- Network event handlers ---

  private void OnGameState(GameStatePacket packet) {
    if (packet.Result != GameActionResult.Ok) {
      _hud.ShowToast(TechCatalog.ActionResultMessage(packet.Result), UiTheme.Danger);
      return;
    }
    if (_state.GameId != 0 && packet.GameId != _state.GameId) return;
    ApplyFullState(packet);
  }

  private void OnGameClock(GameClockPacket packet) {
    if (_state.GameId != 0 && packet.GameId != _state.GameId) return;
    ApplyClock(packet);
  }

  private void OnTroopMoved(TroopMovedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    var mover = _state.IsInside(packet.From) ? _state.Troops[packet.From] : default;
    ApplyUpdateWithFeedback(packet.Update, packet.From, packet.To);
    _board.AnimateTroopMove(packet.From, packet.To);
    ShowWelcome(mover, packet.To);
    MaybeFollowOpponentAction(packet.PlayerId, packet.To);
    if (_selectedTile == packet.From) (_selectedTile, _looksAtGround) = (packet.To, false);
    RecomputeSelectionAndRefresh();
  }

  /// <summary>Fights that the player is in decide when the music changes.</summary>
  private void HearFight(int weight) {
    _drums.Fight(weight);
    if (_drums.War) MusicPlayer.Instance?.Play(Mood.War);
  }

  /// <summary>What a unit has gone through on arrival, tentacles for example.</summary>
  private void ShowWelcome(TroopData mover, Vector2I to) {
    if (!mover.IsValid() || !_state.IsInside(to) || !_state.IsTileExplored(to)) return;
    var now = _state.Troops[to];
    if (!now.IsValid()) _board.SpawnFloatingText(to, $"-{mover.Hp}!", BoardRenderer.DamageColor);
    else if (now.Player == mover.Player && now.Hp < mover.Hp) _board.SpawnFloatingText(to, $"-{mover.Hp - now.Hp}", BoardRenderer.DamageColor);
  }

  private void OnCombat(CombatPacket packet) {
    if (packet.GameId != _state.GameId) return;
    var oldAttacker = _state.IsInside(packet.From) ? _state.Troops[packet.From] : default;
    var oldDefender = _state.IsInside(packet.Target) ? _state.Troops[packet.Target] : default;
    var oldAttackerHp = oldAttacker.IsValid() ? oldAttacker.Hp : 0u;
    var oldDefenderHp = oldDefender.IsValid() ? oldDefender.Hp : 0u;
    var dmgToDefender = oldDefenderHp > packet.DefenderHp ? oldDefenderHp - packet.DefenderHp : 0u;
    var dmgToAttacker = oldAttackerHp > packet.AttackerHp ? oldAttackerHp - packet.AttackerHp : 0u;

    ApplyUpdateWithFeedback(packet.Update, packet.From, packet.Target, packet.AttackerPosition);
    _board.AnimateCombat(packet.From, packet.Target, dmgToDefender, dmgToAttacker, packet.DefenderKilled);
    if (packet.DefenderKilled || packet.AttackerKilled)
      _camera.Shake(0.09f, 0.18f);
    if (packet.PlayerId == _state.MyPlayerId || oldDefender.Player == _state.MyPlayerId) HearFight(1);
    MaybeFollowOpponentAction(packet.PlayerId, packet.Target);

    if (!packet.DefenderKilled && oldDefender.IsValid() && _state.IsInside(packet.Target)) {
      var newDefender = _state.Troops[packet.Target];
      if (newDefender.IsValid() && oldDefender.Player != newDefender.Player) {
        var violet = UiTheme.Magic;
        var unitName = TechCatalog.TroopDisplayName(newDefender.Type);
        _board.SpawnFloatingText(packet.Target, "Converted!", violet);
        _hud.ShowToast($"{PlayerName(newDefender.Player)} converted a {unitName}!", violet);
        _hud.AddActivity($"{PlayerName(newDefender.Player)} converted {PlayerName(oldDefender.Player)}'s {unitName}!", violet);
      }
    }

    if (packet.DefenderKilled && oldDefender.IsValid()) {
      var color = TechCatalog.PlayerColor(packet.PlayerId);
      _hud.AddActivity($"{PlayerName(packet.PlayerId)} defeated {PlayerName(oldDefender.Player)}'s {TechCatalog.TroopDisplayName(oldDefender.Type)}", color);
    }

    if (packet.AttackerKilled && oldAttacker.IsValid() && oldDefender.IsValid()) {
      var color = TechCatalog.PlayerColor(oldDefender.Player);
      _hud.AddActivity($"{PlayerName(oldDefender.Player)} defeated {PlayerName(packet.PlayerId)}'s {TechCatalog.TroopDisplayName(oldAttacker.Type)}", color);
    }

    if (packet.PlayerId == _state.MyPlayerId && !packet.AttackerKilled && _state.IsInside(packet.AttackerPosition) &&
        TileActions.Check(_state, (int)_state.MyPlayerId, packet.AttackerPosition, TileActionKind.Promote) == GameActionResult.Ok)
      _hud.ShowToast("Three victories: this unit can become a veteran", UiTheme.BrassLight);

    if (_selectedTile == packet.From) {
      (_selectedTile, _looksAtGround) = (packet.AttackerKilled ? null : packet.AttackerPosition, false);
    }
    RecomputeSelectionAndRefresh();
  }

  private void OnTroopTrained(TroopTrainedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyUpdateWithFeedback(packet.Update);
    var name = TechCatalog.TroopDisplayName((TroopType)packet.TroopType);
    _board.SpawnFloatingText(packet.Position, $"+{name}", TechCatalog.PlayerColor(packet.PlayerId));
    MaybeFollowOpponentAction(packet.PlayerId, packet.Position);
    RecomputeSelectionAndRefresh();
  }

  private void OnTechResearched(TechResearchedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyUpdateWithFeedback(packet.Update);
    var techName = TechCatalog.TechDisplayName(packet.TechId);
    var who = packet.PlayerId == _state.MyPlayerId ? "You" : PlayerName(packet.PlayerId);
    var color = TechCatalog.PlayerColor(packet.PlayerId);
    _hud.ShowToast($"{who} researched {techName}", color);
    _hud.AddActivity($"{who} researched {techName}", color);
    RecomputeSelectionAndRefresh();
  }

  private void OnBuildingBuilt(BuildingBuiltPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyUpdateWithFeedback(packet.Update);
    var building = (BuildingType)packet.Building;
    var bName = TechCatalog.BuildingDisplayName(building);
    _board.SpawnFloatingText(packet.Position, bName, UiTheme.BrassLight);
    if (_state.Buildings[building] is { Wonder: not Wonder.None }) {
      var builder = packet.PlayerId == _state.MyPlayerId ? "You" : PlayerName(packet.PlayerId);
      _board.SpawnBurst(packet.Position, UiTheme.BrassLight, 16);
      _hud.ShowToast($"{builder} built the {bName}!", UiTheme.BrassLight);
      _hud.AddActivity($"{builder} built the {bName}", UiTheme.BrassLight);
    }
    MaybeFollowOpponentAction(packet.PlayerId, packet.Position);
    RecomputeSelectionAndRefresh();
  }

  private void OnCityCaptured(CityCapturedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    var loser = _state.IsInside(packet.Position) ? _state.GetCityAt(packet.Position)?.Owner ?? 0 : 0;
    if (loser != 0 && (loser == (int)_state.MyPlayerId || packet.PlayerId == _state.MyPlayerId)) HearFight(3);
    ApplyUpdateWithFeedback(packet.Update);
    var color = TechCatalog.PlayerColor(packet.PlayerId);
    _board.SpawnFloatingText(packet.Position, "Captured!", color);
    _board.SpawnBurst(packet.Position, color, 12);
    _camera.Shake(0.11f, 0.22f);
    MaybeFollowOpponentAction(packet.PlayerId, packet.Position);
    var msg = $"{PlayerName(packet.PlayerId)} captured a city!";
    if (packet.EliminatedPlayer != 0) msg += $" {PlayerName(packet.EliminatedPlayer)} eliminated!";
    _hud.ShowToast(msg, color);
    _hud.AddActivity(msg, color);
    RecomputeSelectionAndRefresh();
  }

  private void OnCityRewardChosen(CityRewardChosenPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyUpdateWithFeedback(packet.Update);
    var (rewardLabel, rewardDetail) = (packet.Level, packet.Choice) switch {
      (2, 0) => ("Workshop", "+1★/turn"),
      (2, 1) => ("Explorer", "Fog Scout"),
      (3, 0) => ("City Wall", "4× Defense"),
      (3, 1) => ("+5★", "+5 Stars"),
      (4, 0) => ("Border Growth", "Expanded 5×5"),
      (4, 1) => ("+3 Pop", "+3 Population"),
      (>= 5, 0) => ("Super Unit!", TechCatalog.TroopDisplayName(_state.Troops[packet.Position].Type)),
      (>= 5, 1) => ("Park", "+1★/turn & +250 pts"),
      _ => ("Reward", "City Upgrade"),
    };
    var gold = UiTheme.BrassLight;
    SoundManager.Instance?.PlayLevelUp();
    _board.SpawnFloatingText(packet.Position, $"★ {rewardLabel}", gold);
    _board.SpawnBurst(packet.Position, gold, 10);
    var who = packet.PlayerId == _state.MyPlayerId ? "You" : PlayerName(packet.PlayerId);
    _hud.AddActivity($"{who} chose Lv.{packet.Level} {rewardLabel} ({rewardDetail})", gold);
    RecomputeSelectionAndRefresh();
    if (packet.PlayerId == _state.MyPlayerId) OfferReward(packet.Position);
  }

  /// <summary>
  /// Lets the player choose between the gifts of a city that has grown, once what made it grow has been seen. When that
  /// one has nothing left to give, it is the turn of another.
  /// </summary>
  private void OfferReward(Vector2I first) {
    bool HasGifts(Vector2I pos) => _state.GetCityAt(pos) is { PendingRewardLevel: >= 2 } city && city.Owner == (int)_state.MyPlayerId;
    GetTree().CreateTimer(REWARD_DELAY).Timeout += () => {
      if (!IsInstanceValid(this) || !IsInsideTree() || !_state.IsMyTurn || _hud.IsModalOpen) return;
      IMatch match = _state;
      var city = HasGifts(first) ? first : match.CityIdsOf((int)_state.MyPlayerId).Select(match.FindCityPosition).FirstOrDefault(pos => pos is { } at && HasGifts(at));
      if (city is not { } place) return;
      var tile = _state.Grid[place];
      _hud.ShowCityRewardModal(place, CityNames.NameFor(tile.Biome, (uint)tile.City, place), _state.GetCityAt(place)!.Value.PendingRewardLevel);
    };
  }

  private void OnTileActionApplied(TileActionAppliedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    var action = (TileActionKind)packet.Action;
    var knownBefore = _state.MyPlayer?.ResearchedTechs ?? [];
    ApplyUpdateWithFeedback(packet.Update);

    var gold = UiTheme.BrassLight;
    var (text, accent) = action switch {
      TileActionKind.Disband => ("Disbanded", UiTheme.Cream),
      TileActionKind.GrowForest => ("Forest Grown", UiTheme.Cream),
      TileActionKind.BurnForest => ("Forest Burned", UiTheme.Cream),
      TileActionKind.ClearForest => ("+1★", gold),
      TileActionKind.DestroyBuilding => ("Destroyed", UiTheme.Cream),
      TileActionKind.BreakIce => ("Ice Broken", UiTheme.Cream),
      TileActionKind.Explode => ("BOOM!", UiTheme.Toxic),
      TileActionKind.HarvestStarfish => ($"+{TileActions.STARFISH_STARS}★", gold),
      TileActionKind.Swarm => ("Boosted!", gold),
      TileActionKind.EnchantAnimal => ("Enchanted!", UiTheme.Magic),
      TileActionKind.FreezeArea => ("Frozen!", UiTheme.Sea),
      TileActionKind.UpgradeScout or TileActionKind.UpgradeRammer or TileActionKind.UpgradeBomber =>
        (TechCatalog.TroopDisplayName(TileActions.UpgradeOf(action)), UiTheme.Cream),
      // Health, stars of a promotion and the treasures of ruins speak for themselves.
      _ => ("", UiTheme.Cream),
    };
    SoundManager.Instance?.PlayBuild();
    if (text.Length > 0) _board.SpawnFloatingText(packet.Position, text, accent);
    if (action == TileActionKind.Explode) {
      _camera.Shake(0.08f, 0.16f);
      _board.SpawnBurst(packet.Position, UiTheme.Toxic, 12);
    }
    if (action == TileActionKind.ExamineRuin) TellAboutRuin(packet, knownBefore);

    MaybeFollowOpponentAction(packet.PlayerId, packet.Position);
    RecomputeSelectionAndRefresh();
  }

  private void TellAboutRuin(TileActionAppliedPacket packet, List<string> knownBefore) {
    var gold = UiTheme.BrassLight;
    if (packet.PlayerId != _state.MyPlayerId) {
      _hud.AddActivity($"{PlayerName(packet.PlayerId)} examined a ruin", gold);
      return;
    }
    var reward = (RuinReward)packet.Detail;
    var found = TechCatalog.RuinRewardText(reward);
    if (reward == RuinReward.Tech && _state.MyPlayer?.ResearchedTechs.Except(knownBefore).FirstOrDefault() is { } tech)
      found = $"the secrets of {TechCatalog.TechDisplayName(tech)}";
    _board.SpawnFloatingText(packet.Position, reward == RuinReward.Stars ? $"+{TileActions.RUIN_STARS}★" : "✦", gold);
    _hud.ShowToast($"In the ruin: {found}!", gold);
    _hud.AddActivity($"In the ruin: {found}", gold);
  }

  private void OnDiplomacyActionSucceeded(DiplomacyActionSuccessPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyUpdateWithFeedback(packet.Update);

    var action = (DiplomacyAction)packet.Action;
    var actor = PlayerName(packet.PlayerId);
    var target = PlayerName(packet.TargetPlayerId);

    switch (action) {
      case DiplomacyAction.EstablishEmbassy:
      case DiplomacyAction.AcceptPeace:
        SoundManager.Instance?.PlayTech();
        break;
      case DiplomacyAction.BreakPeace:
        SoundManager.Instance?.PlayError();
        break;
      default:
        SoundManager.Instance?.PlayClick();
        break;
    }

    var (message, accent) = action switch {
      DiplomacyAction.EstablishEmbassy => ($"{actor} established an Embassy with {target}", UiTheme.BrassLight),
      DiplomacyAction.OfferPeace => ($"{actor} offered Peace to {target}", UiTheme.Sea),
      DiplomacyAction.AcceptPeace => ($"{actor} and {target} signed a Peace Treaty!", UiTheme.Success),
      DiplomacyAction.DeclinePeace => ($"{actor} declined Peace from {target}", UiTheme.Brass),
      DiplomacyAction.BreakPeace => ($"{actor} broke Peace with {target}!", UiTheme.Danger),
      _ => ($"{actor} updated diplomacy with {target}", TechCatalog.PlayerColor(packet.PlayerId)),
    };

    _hud.ShowToast(message, accent);
    _hud.AddActivity(message, accent);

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
    var color = player != null ? TechCatalog.PlayerColor(player.PlayerId) : UiTheme.Sea;
    _hud.AddChatMessage(name, packet.Text, color);
  }

  private void OnMapPing(MapPingPacket packet) {
    if (packet.GameId != _state.GameId || !_state.IsInside(packet.Tile)) return;
    var player = _state.Players.FirstOrDefault(p => p.PlayerId == packet.SenderId) ??
      _state.Players.FirstOrDefault(p => p.AccountId == packet.SenderId);
    var senderName = player != null
      ? (!string.IsNullOrWhiteSpace(player.Name) ? player.Name : $"Player {player.PlayerId}")
      : PlayerName(packet.SenderId);
    var color = player != null ? TechCatalog.PlayerColor(player.PlayerId) : TechCatalog.PlayerColor(packet.SenderId);
    _board.SpawnMapPing(packet.Tile, color, packet.PingKind);
    SoundManager.Instance?.PlaySelect();
    _hud.AddActivity($"{senderName} pinged ({packet.Tile.X}, {packet.Tile.Y})", color);
  }

  private void OnTurnStarted(TurnStartedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    var before = _state.MyPlayer;
    var snapshots = TakeSnapshots(packet.Update, out var changed);
    _state.ApplyTurnStarted(packet);
    ShowChanges(before, snapshots, changed);
    (_selectedTile, _looksAtGround) = (null, false);
    _hud.CloseCityRewardModal();
    RecomputeSelectionAndRefresh();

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
      _hud.AddActivity($"Turn {packet.Turn}: {PlayerName(packet.PlayerId)}'s turn", TechCatalog.PlayerColor(packet.PlayerId));
    }
  }

  private void OnPlayerEliminated(PlayerEliminatedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyUpdateWithFeedback(packet.Update);
    var red = UiTheme.Danger;
    var msg = $"{PlayerName(packet.PlayerId)} has been eliminated!";
    _hud.ShowToast(msg, red);
    _hud.AddActivity(msg, red);
    RecomputeSelectionAndRefresh();
  }

  private void OnGameOver(GameOverPacket packet) {
    if (packet.GameId != _state.GameId) return;
    _state.ApplyGameOver(packet);
    var won = packet.Winner != 0 && packet.Winner == _state.MyPlayerId;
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
    RecomputeSelectionAndRefresh();
    _hud.ShowGameOver(_state);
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
    _orderedAt = 0;
    _hasClock = false;
    _lastClockSecond = long.MinValue;
    _lastClockOverdue = false;
    _hud.UpdateClock(0, 0, 0, false, false);
    _hud.ShowToast("Disconnected from server — reconnecting...", UiTheme.Danger);
  }

  private void OnAuthenticated(bool ok) {
    if (ok && _state.GameId != 0) {
      _hud.ShowToast("Reconnected — syncing match...", UiTheme.Sea);
      _network.OpenGame(_state.GameId);
    }
  }
}
