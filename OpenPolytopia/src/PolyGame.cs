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

  private readonly List<Action> _cleanups = [];
  private readonly ClientGameState _state = new();

  private NetworkNode _network = null!;
  private BoardRenderer _board = null!;
  private IsometricCamera _camera = null!;
  private GameHud _hud = null!;

  private Vector2I? _selectedTile;
  private Vector2I? _hoveredTile;
  private HashSet<Vector2I> _reachableTiles = [];
  private List<AttackTargetInfo> _attackTargets = [];

  private bool _hasInitialFocus;
  private bool _hasClock;
  private uint _clockMode;
  private uint _clockPlayerId;
  private long _clockRemainingMs;
  private ulong _clockReceivedAt;

  public override void _Ready() {
    _network = NetworkNode.Instance!;

    _board = new BoardRenderer { Name = "BoardRenderer" };
    AddChild(_board);

    _camera = new IsometricCamera { Name = "IsometricCamera" };
    AddChild(_camera);

    _hud = new GameHud { Name = "GameHud" };
    AddChild(_hud);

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
    _hud.UpdateClock(_clockMode, _clockPlayerId, left, true, CanResolveOverdue(left));
  }

  public override void _UnhandledKeyInput(InputEvent @event) {
    if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
    if (_hud.IsModalOpen) return;

    switch (key.Keycode) {
      case Key.T:
        _hud.ToggleTechTree(_state);
        GetViewport().SetInputAsHandled();
        break;
      case Key.C:
        FocusCapital();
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
    Sub(() => _network.OnTurnStarted += OnTurnStarted, () => _network.OnTurnStarted -= OnTurnStarted);
    Sub(() => _network.OnPlayerEliminated += OnPlayerEliminated, () => _network.OnPlayerEliminated -= OnPlayerEliminated);
    Sub(() => _network.OnGameOver += OnGameOver, () => _network.OnGameOver -= OnGameOver);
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
    _hud.OnResearchPressed += techId => {
      if (_state.IsMyTurn) _network.ResearchTech(_state.GameId, _state.Turn, techId);
    };
    _hud.OnFocusCapitalPressed += FocusCapital;
  }

  private void ApplyFullState(GameStatePacket packet) {
    _state.LoadState(packet, _network.PlayerId);
    _camera.ConfigureBounds(_state.WorldSize, BoardRenderer.TILE_SIZE);
    _board.RenderFull(_state);

    if (!_hasInitialFocus) {
      _hasInitialFocus = true;
      var start = _state.FindMyCapital() ?? new Vector2I((int)(_state.WorldSize / 2), (int)(_state.WorldSize / 2));
      _camera.FocusOnTile(start, instant: true);
    }

    if (_selectedTile is { } sel && !_state.IsInside(sel)) _selectedTile = null;
    RecomputeSelectionAndRefresh();

    if (_state.Over) {
      _hasClock = false;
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
    _hud.UpdateClock(_clockMode, _clockPlayerId, _clockRemainingMs, true, CanResolveOverdue(_clockRemainingMs));
  }

  private bool CanResolveOverdue(long remainingMs) =>
    _hasClock && _clockMode == TIMER_DAILY && !_state.Over &&
    _state.CurrentPlayerId != _state.MyPlayerId &&
    (_state.MyPlayer?.Alive ?? false) &&
    remainingMs <= 0;

  private void HandleTileClicked(Vector2I tile) {
    if (_hud.IsModalOpen || _state.GameId == 0 || !_state.IsInside(tile)) return;

    if (_selectedTile is { } from && _state.IsMyTurn) {
      if (_reachableTiles.Contains(tile)) {
        _network.MoveTroop(_state.GameId, _state.Turn, from, tile);
        return;
      }
      if (_attackTargets.Any(t => t.Position == tile)) {
        _network.Attack(_state.GameId, _state.Turn, from, tile);
        return;
      }
    }

    SelectTile(_selectedTile == tile ? null : tile);
  }

  private void HandleTileHovered(Vector2I? tile) {
    if (_hud.IsModalOpen || _state.GameId == 0) {
      if (_hoveredTile != null) {
        _hoveredTile = null;
        _board.SetHoveredTile(null);
      }
      return;
    }

    var validTile = tile is { } t && _state.IsInside(t) ? t : (Vector2I?)null;
    if (validTile == _hoveredTile) return;
    _hoveredTile = validTile;
    _board.SetHoveredTile(_hoveredTile);
    RefreshHud();
  }

  private void SelectTile(Vector2I? tile) {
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

  private void RefreshHud() {
    AttackTargetInfo? hoveredAttack = null;
    if (_hoveredTile is { } hov) {
      foreach (var target in _attackTargets) {
        if (target.Position == hov) {
          hoveredAttack = target;
          break;
        }
      }
    }
    _hud.RefreshState(_state, _selectedTile, _hoveredTile, hoveredAttack);
  }

  private void FocusCapital() {
    if (_state.FindMyCapital() is { } cap) _camera.FocusOnTile(cap, instant: false);
  }

  private void ReturnToLobby() {
    if (_state.GameId != 0) _network.CloseGame(_state.GameId);
    _network.ClearActiveGame();
    GetTree().ChangeSceneToFile("res://src/Lobby.tscn");
  }

  private void ApplyIncrementalUpdate(GameUpdate update) {
    var changed = update.Tiles.Select(t => t.Index).ToArray();
    _state.ApplyUpdate(update);
    _board.RefreshTiles(_state, changed);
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
    if (_selectedTile == packet.From) _selectedTile = packet.To;
    RecomputeSelectionAndRefresh();
  }

  private void OnCombat(CombatPacket packet) {
    if (packet.GameId != _state.GameId) return;
    var oldAttackerHp = _state.IsInside(packet.From) ? _state.Troops[packet.From].Hp : 0u;
    var oldDefenderHp = _state.IsInside(packet.Target) ? _state.Troops[packet.Target].Hp : 0u;
    var dmgToDefender = oldDefenderHp > packet.DefenderHp ? oldDefenderHp - packet.DefenderHp : 0u;
    var dmgToAttacker = oldAttackerHp > packet.AttackerHp ? oldAttackerHp - packet.AttackerHp : 0u;

    ApplyIncrementalUpdate(packet.Update);
    _board.AnimateCombat(packet.From, packet.Target, dmgToDefender, dmgToAttacker, packet.DefenderKilled);

    if (_selectedTile == packet.From) {
      _selectedTile = packet.AttackerKilled ? null : packet.AttackerPosition;
    }
    RecomputeSelectionAndRefresh();
  }

  private void OnTroopTrained(TroopTrainedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyIncrementalUpdate(packet.Update);
    var name = TechCatalog.TroopDisplayName((TroopType)packet.TroopType);
    _board.SpawnFloatingText(packet.Position, $"+{name}", TechCatalog.PlayerColor(packet.PlayerId));
    RecomputeSelectionAndRefresh();
  }

  private void OnTechResearched(TechResearchedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyIncrementalUpdate(packet.Update);
    var techName = TechCatalog.TechDisplayName(packet.TechId);
    var who = packet.PlayerId == _state.MyPlayerId ? "You" : PlayerName(packet.PlayerId);
    _hud.ShowToast($"{who} researched {techName}", TechCatalog.PlayerColor(packet.PlayerId));
    RecomputeSelectionAndRefresh();
  }

  private void OnBuildingBuilt(BuildingBuiltPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyIncrementalUpdate(packet.Update);
    var bName = TechCatalog.BuildingDisplayName((BuildingType)packet.Building);
    _board.SpawnFloatingText(packet.Position, bName, new Color(0.98f, 0.84f, 0.32f));
    RecomputeSelectionAndRefresh();
  }

  private void OnCityCaptured(CityCapturedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyIncrementalUpdate(packet.Update);
    var color = TechCatalog.PlayerColor(packet.PlayerId);
    _board.SpawnFloatingText(packet.Position, "Captured!", color);
    var msg = $"{PlayerName(packet.PlayerId)} captured a city!";
    if (packet.EliminatedPlayer != 0) msg += $" {PlayerName(packet.EliminatedPlayer)} eliminated!";
    _hud.ShowToast(msg, color);
    RecomputeSelectionAndRefresh();
  }

  private void OnTurnStarted(TurnStartedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    var changed = packet.Update.Tiles.Select(t => t.Index).ToArray();
    _state.ApplyTurnStarted(packet);
    _board.RefreshTiles(_state, changed);
    _selectedTile = null;
    RecomputeSelectionAndRefresh();

    if (packet.PlayerId == _state.MyPlayerId) {
      _hud.ShowToast($"Turn {packet.Turn} — Your turn!", new Color(0.22f, 0.82f, 0.48f));
    }
    else {
      _hud.ShowToast($"Turn {packet.Turn} — {PlayerName(packet.PlayerId)}'s turn", TechCatalog.PlayerColor(packet.PlayerId));
    }
  }

  private void OnPlayerEliminated(PlayerEliminatedPacket packet) {
    if (packet.GameId != _state.GameId) return;
    ApplyIncrementalUpdate(packet.Update);
    _hud.ShowToast($"{PlayerName(packet.PlayerId)} has been eliminated!", new Color(0.92f, 0.32f, 0.32f));
    RecomputeSelectionAndRefresh();
  }

  private void OnGameOver(GameOverPacket packet) {
    if (packet.GameId != _state.GameId) return;
    _state.ApplyGameOver(packet);
    _hasClock = false;
    _hud.UpdateClock(0, 0, 0, false, false);
    RecomputeSelectionAndRefresh();
    _hud.ShowGameOver(_state);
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
