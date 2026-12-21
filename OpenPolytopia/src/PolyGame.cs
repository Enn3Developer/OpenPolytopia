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

  private readonly List<Action> _cleanups = [];
  private readonly ClientGameState _state = new();

  private NetworkNode _network = null!;
  private BoardRenderer _board = null!;
  private IsometricCamera _camera = null!;
  private SoundManager _sound = null!;
  private GameHud _hud = null!;
  private ReplayOverlay _replayOverlay = null!;

  private Vector2I? _selectedTile;
  private Vector2I? _hoveredTile;
  private HashSet<Vector2I> _reachableTiles = [];
  private List<AttackTargetInfo> _attackTargets = [];

  private bool _hasInitialFocus;
  private bool _followEnabled = true;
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

    _sound = new SoundManager { Name = "SoundManager" };
    AddChild(_sound);

    _hud = new GameHud { Name = "GameHud" };
    AddChild(_hud);

    var replayLayer = new CanvasLayer { Name = "ReplayLayer", Layer = 20 };
    AddChild(replayLayer);
    _replayOverlay = new ReplayOverlay { Name = "ReplayOverlay" };
    replayLayer.AddChild(_replayOverlay);
    _replayOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

    WireEvents();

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
        FocusNextUnactedUnit();
        GetViewport().SetInputAsHandled();
        break;
      case Key.Escape:
        if (_selectedTile != null) {
          SelectTile(null);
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
      if (_state.IsMyTurn) _network.EndTurn(_state.GameId, _state.Turn);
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
    _hud.OnFollowToggled += enabled => _followEnabled = enabled;
    _hud.OnResignConfirmed += () => {
      if (_state.GameId != 0) _network.ResignGame(_state.GameId);
    };
    _hud.OnSkipOverduePressed += () => {
      if (_state.GameId != 0) _network.ResolveOverdueTurn(_state.GameId, _state.Turn, _state.CurrentPlayerId, false);
    };
    _hud.OnKickOverdueConfirmed += () => {
      if (_state.GameId != 0) _network.ResolveOverdueTurn(_state.GameId, _state.Turn, _state.CurrentPlayerId, true);
    };
    _hud.OnCapturePressed += pos => {
      if (_state.IsMyTurn) _network.Capture(_state.GameId, _state.Turn, pos);
    };
    _hud.OnBuildPressed += (pos, building) => {
      if (_state.IsMyTurn) _network.Build(_state.GameId, _state.Turn, pos, building);
    };
    _hud.OnTrainPressed += (city, troop) => {
      if (_state.IsMyTurn) _network.TrainTroop(_state.GameId, _state.Turn, city, troop);
    };
    _hud.OnCityRewardChosen += (pos, choice) => {
      if (_state.IsMyTurn) _network.ChooseCityReward(_state.GameId, _state.Turn, pos, choice);
    };
    _hud.OnTileActionPressed += (pos, action) => {
      if (_state.IsMyTurn) _network.PerformTileAction(_state.GameId, _state.Turn, pos, action);
    };
    _hud.OnChatSubmitted += text => {
      if (_state.GameId != 0) _network.SendChatMessage(_state.GameId, text);
    };
    _hud.OnResearchPressed += techId => {
      if (_state.IsMyTurn) _network.ResearchTech(_state.GameId, _state.Turn, techId);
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

  private void HandleTileClicked(Vector2I tile) {
    if (_hud.IsModalOpen || _replayOverlay.Visible || _state.GameId == 0 || !_state.IsInside(tile)) return;

    if (_state.IsSpectator) {
      SelectTile(_selectedTile == tile ? null : tile);
      return;
    }

    if (Input.IsKeyPressed(Key.Alt)) {
      if (_state.IsTileExplored(tile))
        _network.SendMapPing(_state.GameId, tile);
      return;
    }

    if (_selectedTile is { } from && _state.IsMyTurn) {
      if (_reachableTiles.Contains(tile)) {
        _network.MoveTroop(_state.GameId, _state.Turn, from, tile);
        return;
      }
      if (_attackTargets.Any(t => t.Position == tile) || CanConvertTarget(from, tile)) {
        _network.Attack(_state.GameId, _state.Turn, from, tile);
        return;
      }
    }

    SelectTile(_selectedTile == tile ? null : tile);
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

  private void SelectTile(Vector2I? tile) {
    if (tile != null && tile != _selectedTile) SoundManager.Instance?.PlaySelect();
    _selectedTile = tile;
    RecomputeSelectionAndRefresh();
  }

  private void RecomputeSelectionAndRefresh() {
    if (_selectedTile is { } sel && _state.IsMyTurn) {
      _reachableTiles = _state.GetReachableTiles(sel);
      _attackTargets = _state.GetAttackableTargets(sel);
    }
    else {
      _reachableTiles = [];
      _attackTargets = [];
    }

    _board.UpdateHighlights(_state, _selectedTile, _reachableTiles, _attackTargets);
    RefreshHud();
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
    _hud.RefreshState(_state, _selectedTile, _hoveredTile, hoveredAttack, _reachableTiles);
  }

  private void RefreshHover() {
    var hoveredAttack = FindHoveredAttack();
    _board.SetAttackPreview(_state, hoveredAttack);
    _hud.RefreshHover(_state, _selectedTile, _hoveredTile, hoveredAttack, _reachableTiles);
  }

  private void MaybeFollowOpponentAction(uint actingPlayerId, Vector2I tile) {
    if (!_followEnabled || _state.IsMyTurn || actingPlayerId == _state.MyPlayerId ||
        !_state.IsInside(tile) || !_state.IsTileExplored(tile))
      return;
    if (_lastManualPanMs != 0 && Time.GetTicksMsec() - _lastManualPanMs < MANUAL_PAN_GRACE_MS)
      return;
    _camera.FocusOnTile(tile, instant: false);
  }

  private void RequestFogSyncIfNeeded(uint actingPlayerId, Vector2I pos) {
    if (actingPlayerId != _state.MyPlayerId || !_state.HasFog || _state.GameId == 0) return;
    if (_state.HasUnexploredNeighbor(pos, 2))
      _network.RequestGameState(_state.GameId);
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
      _hud.ShowToast("All units have acted this turn!", new Color(0.32f, 0.84f, 0.54f));
    }
  }

  private bool CanConvertTarget(Vector2I from, Vector2I target) {
    if (!_state.IsInside(from) || !_state.IsInside(target) || from == target) return false;
    var attacker = _state.Troops[from];
    if (!attacker.IsValid() || attacker.Player != _state.MyPlayerId || attacker.Attacked) return false;
    var stats = _state.Troops[attacker.Type];
    if (!stats.Skills.HasSkill(Skill.Convert)) return false;
    if (attacker.Moved && !stats.Skills.HasSkill(Skill.Dash)) return false;
    var defender = _state.Troops[target];
    if (!defender.IsValid() || defender.Player == attacker.Player) return false;
    var distance = Math.Max(Math.Abs(from.X - target.X), Math.Abs(from.Y - target.Y));
    return distance <= (int)stats.Range;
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

  private void ApplyIncrementalUpdate(GameUpdate update) => ApplyUpdateWithFeedback(update);

  private void ApplyUpdateWithFeedback(GameUpdate update, Vector2I? suppressVeteranAt = null) {
    var cells = _state.Grid.Size * _state.Grid.Size;
    var snapshots = new List<TileSnapshot>(update.Tiles.Count);
    var seenIndices = new HashSet<uint>(update.Tiles.Count);
    var changed = new uint[update.Tiles.Count];

    for (var i = 0; i < update.Tiles.Count; i++) {
      var index = update.Tiles[i].Index;
      changed[i] = index;
      if (index >= cells || !seenIndices.Add(index)) continue;
      var pos = _state.Grid.IndexToGridPosition(index);
      snapshots.Add(new TileSnapshot(pos, _state.Grid[index], _state.GetCityAt(pos), _state.Troops[pos]));
    }

    _state.ApplyUpdate(update);
    _board.RefreshTiles(_state, changed);

    foreach (var snap in snapshots) {
      var newTile = _state.Grid[snap.Pos];
      var newCity = _state.GetCityAt(snap.Pos);
      var newTroop = _state.Troops[snap.Pos];

      if (snap.OldTile.Ruin && !newTile.Ruin) {
        var gold = new Color(0.99f, 0.84f, 0.28f);
        SoundManager.Instance?.PlayRuin();
        _board.SpawnFloatingText(snap.Pos, "✦ Ruin Explored!", gold);
        _board.SpawnBurst(snap.Pos, gold, 10);
        _hud.ShowToast("Ancient Ruin explored!", gold);
        _hud.AddActivity("Ancient Ruin explored!", gold);
      }

      if (snap.OldCity is { Level: > 0 } oldCity && newCity is { } updatedCity && updatedCity.Level > oldCity.Level) {
        var gold = new Color(0.99f, 0.86f, 0.32f);
        SoundManager.Instance?.PlayLevelUp();
        _board.SpawnFloatingText(snap.Pos, $"★ Level {updatedCity.Level}!", gold);
        _board.SpawnBurst(snap.Pos, gold, 12);
        var who = updatedCity.Owner == (int)_state.MyPlayerId ? "Your city" : $"{PlayerName((uint)updatedCity.Owner)}'s city";
        _hud.ShowToast($"{who} reached Level {updatedCity.Level}!", gold);
        _hud.AddActivity($"{who} reached Level {updatedCity.Level}!", gold);
      }

      if (_state.IsMyTurn && newCity is { } rewardCity && rewardCity.Owner == (int)_state.MyPlayerId &&
          rewardCity.PendingRewardLevel >= 2 &&
          (snap.OldCity is not { } prevCity || prevCity.PendingRewardLevel != rewardCity.PendingRewardLevel)) {
        var cityName = CityNames.NameFor(newTile.Biome, (uint)newTile.City, snap.Pos);
        _hud.ShowCityRewardModal(snap.Pos, cityName, rewardCity.PendingRewardLevel);
      }

      if (suppressVeteranAt != snap.Pos &&
          snap.OldTroop.IsValid() && !snap.OldTroop.Veteran &&
          newTroop.IsValid() && newTroop.Veteran &&
          newTroop.Player == snap.OldTroop.Player) {
        CelebrateVeteran(snap.Pos, newTroop);
      }
    }
  }

  private void CelebrateVeteran(Vector2I pos, TroopData troop) {
    var gold = new Color(0.99f, 0.78f, 0.26f);
    var unitName = TechCatalog.TroopDisplayName(troop.Type);
    _board.SpawnFloatingText(pos, "★ Veteran! (+5 HP)", gold);
    if (troop.Player == _state.MyPlayerId) {
      _hud.ShowToast($"{unitName} promoted to Veteran! (+5 HP)", gold);
    }
    _hud.AddActivity($"{PlayerName(troop.Player)}'s {unitName} became a Veteran!", gold);
  }

  private string PlayerName(uint playerId) =>
    _state.GetPlayer(playerId) is { } p && !string.IsNullOrWhiteSpace(p.Name) ? p.Name : $"Player {playerId}";

  // --- Network event handlers ---

  private void OnGameState(GameStatePacket packet) {
    if (packet.Result != GameActionResult.Ok) {
      _hud.ShowToast(TechCatalog.ActionResultMessage(packet.Result), new Color(0.95f, 0.35f, 0.35f));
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
    ApplyIncrementalUpdate(packet.Update);
    _board.AnimateTroopMove(packet.From, packet.To);
    MaybeFollowOpponentAction(packet.PlayerId, packet.To);
    if (_selectedTile == packet.From) _selectedTile = packet.To;
    RecomputeSelectionAndRefresh();
    RequestFogSyncIfNeeded(packet.PlayerId, packet.To);
  }

  private void OnCombat(CombatPacket packet) {
    if (packet.GameId != _state.GameId) return;
    var oldAttacker = _state.IsInside(packet.From) ? _state.Troops[packet.From] : default;
    var oldDefender = _state.IsInside(packet.Target) ? _state.Troops[packet.Target] : default;
    var oldAttackerHp = oldAttacker.IsValid() ? oldAttacker.Hp : 0u;
    var oldDefenderHp = oldDefender.IsValid() ? oldDefender.Hp : 0u;
    var dmgToDefender = oldDefenderHp > packet.DefenderHp ? oldDefenderHp - packet.DefenderHp : 0u;
    var dmgToAttacker = oldAttackerHp > packet.AttackerHp ? oldAttackerHp - packet.AttackerHp : 0u;

    ApplyUpdateWithFeedback(packet.Update, suppressVeteranAt: packet.AttackerKilled ? null : packet.AttackerPosition);
    _board.AnimateCombat(packet.From, packet.Target, dmgToDefender, dmgToAttacker, packet.DefenderKilled);
    if (packet.DefenderKilled || packet.AttackerKilled)
      _camera.Shake(0.09f, 0.18f);
    MaybeFollowOpponentAction(packet.PlayerId, packet.Target);

    if (!packet.DefenderKilled && oldDefender.IsValid() && _state.IsInside(packet.Target)) {
      var newDefender = _state.Troops[packet.Target];
      if (newDefender.IsValid() && oldDefender.Player != newDefender.Player) {
        var violet = Color.FromHtml("#E879F9");
        var unitName = TechCatalog.TroopDisplayName(newDefender.Type);
        _board.SpawnFloatingText(packet.Target, "✨ Converted!", violet);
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

    if (!packet.AttackerKilled && _state.IsInside(packet.AttackerPosition)) {
      var newAttacker = _state.Troops[packet.AttackerPosition];
      if (oldAttacker.IsValid() && !oldAttacker.Veteran && newAttacker.IsValid() && newAttacker.Veteran) {
        CelebrateVeteran(packet.AttackerPosition, newAttacker);
      }
    }

    if (_selectedTile == packet.From) {
      _selectedTile = packet.AttackerKilled ? null : packet.AttackerPosition;
    }
    RecomputeSelectionAndRefresh();
    if (!packet.AttackerKilled) RequestFogSyncIfNeeded(packet.PlayerId, packet.AttackerPosition);
  }

  private void OnTroopTrained(TroopTrainedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyIncrementalUpdate(packet.Update);
    var name = TechCatalog.TroopDisplayName((TroopType)packet.TroopType);
    _board.SpawnFloatingText(packet.Position, $"+{name}", TechCatalog.PlayerColor(packet.PlayerId));
    MaybeFollowOpponentAction(packet.PlayerId, packet.Position);
    RecomputeSelectionAndRefresh();
    RequestFogSyncIfNeeded(packet.PlayerId, packet.Position);
  }

  private void OnTechResearched(TechResearchedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyIncrementalUpdate(packet.Update);
    var techName = TechCatalog.TechDisplayName(packet.TechId);
    var who = packet.PlayerId == _state.MyPlayerId ? "You" : PlayerName(packet.PlayerId);
    var color = TechCatalog.PlayerColor(packet.PlayerId);
    _hud.ShowToast($"{who} researched {techName}", color);
    _hud.AddActivity($"{who} researched {techName}", color);
    RecomputeSelectionAndRefresh();
  }

  private void OnBuildingBuilt(BuildingBuiltPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyIncrementalUpdate(packet.Update);
    var bName = TechCatalog.BuildingDisplayName((BuildingType)packet.Building);
    _board.SpawnFloatingText(packet.Position, bName, new Color(0.98f, 0.84f, 0.32f));
    MaybeFollowOpponentAction(packet.PlayerId, packet.Position);
    RecomputeSelectionAndRefresh();
    RequestFogSyncIfNeeded(packet.PlayerId, packet.Position);
  }

  private void OnCityCaptured(CityCapturedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyIncrementalUpdate(packet.Update);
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
    RequestFogSyncIfNeeded(packet.PlayerId, packet.Position);
  }

  private void OnCityRewardChosen(CityRewardChosenPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyIncrementalUpdate(packet.Update);
    var (rewardLabel, rewardDetail) = (packet.Level, packet.Choice) switch {
      (2, 0) => ("Workshop", "+1★/turn"),
      (2, 1) => ("Explorer", "Fog Scout"),
      (3, 0) => ("City Wall", "4× Defense"),
      (3, 1) => ("+5★", "+5 Stars"),
      (4, 0) => ("Border Growth", "Expanded 5×5"),
      (4, 1) => ("+3 Pop", "+3 Population"),
      (>= 5, 0) => ("Giant!", "Super Unit"),
      (>= 5, 1) => ("Park", "+1★/turn & +200 pts"),
      _ => ("Reward", "City Upgrade"),
    };
    var gold = new Color(0.99f, 0.86f, 0.32f);
    SoundManager.Instance?.PlayLevelUp();
    _board.SpawnFloatingText(packet.Position, $"★ {rewardLabel}", gold);
    _board.SpawnBurst(packet.Position, gold, 10);
    var who = packet.PlayerId == _state.MyPlayerId ? "You" : PlayerName(packet.PlayerId);
    _hud.AddActivity($"{who} chose Lv.{packet.Level} {rewardLabel} ({rewardDetail})", gold);
    if (packet.PlayerId == _state.MyPlayerId &&
        ((packet.Level == 2 && packet.Choice == 1) || (packet.Level == 4 && packet.Choice == 0))) {
      _network.RequestGameState(_state.GameId);
    }
    RecomputeSelectionAndRefresh();
    if (packet.PlayerId == _state.MyPlayerId && _state.IsMyTurn &&
        _state.IsInside(packet.Position) &&
        _state.GetCityAt(packet.Position) is { } nextCity && nextCity.PendingRewardLevel >= 2) {
      var nextTile = _state.Grid[packet.Position];
      var nextName = CityNames.NameFor(nextTile.Biome, (uint)nextTile.City, packet.Position);
      _hud.ShowCityRewardModal(packet.Position, nextName, nextCity.PendingRewardLevel);
    }
  }

  private void OnTileActionApplied(TileActionAppliedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyIncrementalUpdate(packet.Update);
    var action = (TileActionKind)packet.Action;
    var actionText = action switch {
      TileActionKind.Disband => "Disbanded",
      TileActionKind.GrowForest => "Forest Grown",
      TileActionKind.BurnForest => "Forest Burned",
      TileActionKind.DestroyBuilding => "Destroyed",
      TileActionKind.BreakIce => "Ice Broken",
      TileActionKind.Explode => "BOOM!",
      _ => "Updated",
    };
    var accent = action == TileActionKind.Explode
      ? new Color(0.54f, 0.92f, 0.28f)
      : new Color(0.84f, 0.72f, 0.98f);
    SoundManager.Instance?.PlayBuild();
    _board.SpawnFloatingText(packet.Position, actionText, accent);
    if (action == TileActionKind.Explode) {
      _camera.Shake(0.08f, 0.16f);
      _board.SpawnBurst(packet.Position, new Color(0.54f, 0.92f, 0.28f), 12);
    }
    MaybeFollowOpponentAction(packet.PlayerId, packet.Position);
    RecomputeSelectionAndRefresh();
    RequestFogSyncIfNeeded(packet.PlayerId, packet.Position);
  }

  private void OnDiplomacyActionSucceeded(DiplomacyActionSuccessPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyIncrementalUpdate(packet.Update);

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
      DiplomacyAction.EstablishEmbassy => ($"{actor} established an Embassy with {target}", new Color(0.99f, 0.84f, 0.30f)),
      DiplomacyAction.OfferPeace => ($"{actor} offered Peace to {target}", new Color(0.45f, 0.80f, 0.98f)),
      DiplomacyAction.AcceptPeace => ($"{actor} and {target} signed a Peace Treaty!", new Color(0.32f, 0.86f, 0.56f)),
      DiplomacyAction.DeclinePeace => ($"{actor} declined Peace from {target}", new Color(0.96f, 0.68f, 0.32f)),
      DiplomacyAction.BreakPeace => ($"{actor} broke Peace with {target}!", new Color(0.95f, 0.38f, 0.36f)),
      _ => ($"{actor} updated diplomacy with {target}", TechCatalog.PlayerColor(packet.PlayerId)),
    };

    _hud.ShowToast(message, accent);
    _hud.AddActivity(message, accent);

    if (packet.PlayerId == _state.MyPlayerId && action == DiplomacyAction.EstablishEmbassy && _state.HasFog)
      _network.RequestGameState(_state.GameId);

    RecomputeSelectionAndRefresh();
  }

  private void OnDiplomacyActionFailed(DiplomacyActionFailurePacket packet) {
    if (packet.GameId != _state.GameId) return;
    SoundManager.Instance?.PlayError();
    _hud.ShowToast(TechCatalog.ActionResultMessage(packet.Result), new Color(0.95f, 0.35f, 0.35f));
  }

  private void OnChatMessage(ChatMessagePacket packet) {
    if (packet.GameId != _state.GameId) return;
    var player = _state.Players.FirstOrDefault(p => p.AccountId == packet.SenderId) ??
      _state.Players.FirstOrDefault(p => p.PlayerId == packet.SenderId);
    var name = player != null
      ? (!string.IsNullOrWhiteSpace(player.Name) ? player.Name : $"Player {player.PlayerId}")
      : (!string.IsNullOrWhiteSpace(packet.SenderName) ? packet.SenderName : "Player");
    var color = player != null ? TechCatalog.PlayerColor(player.PlayerId) : new Color(0.45f, 0.76f, 0.98f);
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
    var changed = packet.Update.Tiles.Select(t => t.Index).ToArray();
    _state.ApplyTurnStarted(packet);
    _board.RefreshTiles(_state, changed);
    _selectedTile = null;
    RecomputeSelectionAndRefresh();

    var turnSubtitle = _state.MaxTurns > 0 ? $"Turn {packet.Turn} / {_state.MaxTurns}" : $"Turn {packet.Turn}";
    if (packet.PlayerId == _state.MyPlayerId) {
      var green = new Color(0.22f, 0.82f, 0.48f);
      _hud.ShowTurnBanner("YOUR TURN", turnSubtitle, green);
      DisplayServer.WindowRequestAttention();
      _hud.ShowToast($"Turn {packet.Turn} — Your turn!", green);
      _hud.AddActivity($"Turn {packet.Turn} — Your turn!", green);
    }
    else {
      var color = TechCatalog.PlayerColor(packet.PlayerId);
      var currentName = PlayerName(packet.PlayerId);
      _hud.ShowTurnBanner($"{currentName}'s Turn", turnSubtitle, color);
      _hud.ShowToast($"Turn {packet.Turn} — {currentName}'s turn", color);
      _hud.AddActivity($"Turn {packet.Turn} — {currentName}'s turn", color);
    }
  }

  private void OnPlayerEliminated(PlayerEliminatedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyIncrementalUpdate(packet.Update);
    var red = new Color(0.92f, 0.32f, 0.32f);
    var msg = $"{PlayerName(packet.PlayerId)} has been eliminated!";
    _hud.ShowToast(msg, red);
    _hud.AddActivity(msg, red);
    RecomputeSelectionAndRefresh();
  }

  private void OnGameOver(GameOverPacket packet) {
    if (packet.GameId != _state.GameId) return;
    _state.ApplyGameOver(packet);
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
      _hud.ShowToast($"Replay unavailable: {TechCatalog.ActionResultMessage(packet.Result)}", new Color(0.95f, 0.35f, 0.35f));
  }

  private void OnActionResult(string action, GameActionResult result) {
    if (result == GameActionResult.Ok) return;
    _hud.ShowToast($"{action}: {TechCatalog.ActionResultMessage(result)}", new Color(0.95f, 0.35f, 0.35f));
  }

  private void OnMembershipResult(MembershipResultPacket packet) {
    if (packet.GameId != _state.GameId) return;
    if (packet.Result != GameActionResult.Ok) {
      _hud.ShowToast(TechCatalog.ActionResultMessage(packet.Result), new Color(0.95f, 0.35f, 0.35f));
    }
  }

  private void OnDisconnected() {
    _hasClock = false;
    _lastClockSecond = long.MinValue;
    _lastClockOverdue = false;
    _hud.UpdateClock(0, 0, 0, false, false);
    _hud.ShowToast("Disconnected from server — reconnecting...", new Color(0.95f, 0.55f, 0.25f));
  }

  private void OnAuthenticated(bool ok) {
    if (ok && _state.GameId != 0) {
      _hud.ShowToast("Reconnected — syncing match...", new Color(0.32f, 0.72f, 0.96f));
      _network.OpenGame(_state.GameId);
    }
  }
}
