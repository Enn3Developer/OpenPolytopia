namespace OpenPolytopia;

using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>From what the player wants to what the server is told, and what can be seen of it in the meantime.</summary>
public partial class MatchScreen {
  private const string END_OF_TURN = "the end of the turn";
  /// <summary>When the server hasn't said a word for this long, the player should know that it isn't because of them.</summary>
  private const ulong SLOW_MS = 1200;
  /// <summary>By then everybody else would have answered, or hung up: this order is lost.</summary>
  private const ulong LOST_MS = 8000;

  private readonly Orders _orders = new();
  /// <summary>A click that came while the selected unit was still busy. It counts as soon as the unit is where it's going.</summary>
  private Vector2I? _nextClick;
  /// <summary>The turn that was about to end when the line went dead, or 0.</summary>
  private uint _turnToEnd;

  /// <summary>Whether the unit on a tile has been told what to do, and hasn't done it yet.</summary>
  private bool IsUnderWay(Vector2I? unit) => unit is { } tile && _orders.Has(tile);

  private void Give(Order order) {
    if (!_state.IsMyTurn || IsCatchingUp || !_session.Authenticated || _orders.Has(END_OF_TURN) || !_orders.Give(order)) return;
    RecomputeSelectionAndRefresh();
  }

  /// <summary>Asks a unit to do something. It has to be the same one when the time comes: somebody else may have taken its place.</summary>
  private void Command(Vector2I unit, Vector2I? target, System.Action send, System.Func<GameActionResult> check) {
    (uint, TroopType, uint) Who() => (_state.Troops[unit].Player, _state.Troops[unit].Type, _state.Troops[unit].City);
    var who = Who();
    Give(new Order($"unit {unit}", send) { Unit = unit, Target = target, Check = () => Who() == who ? check() : GameActionResult.NoTroop });
  }

  private void Move(Vector2I from, Vector2I to) =>
    Command(from, to, () => _session.MoveTroop(_state.GameId, _state.Turn, from, to),
      () => _state.GetReachableTiles(from).Contains(to) ? GameActionResult.Ok : _state.Troops[to].IsValid() ? GameActionResult.TileOccupied : GameActionResult.Unreachable);

  private void Attack(Vector2I from, Vector2I target) =>
    Command(from, target, () => _session.Attack(_state.GameId, _state.Turn, from, target),
      () => _state.GetAttackableTargets(from).Exists(attack => attack.Position == target) ? GameActionResult.Ok : _state.Troops[target].IsValid() ? GameActionResult.OutOfRange : GameActionResult.NoTarget);

  private int Me => (int)_state.MyPlayerId;

  private void WireOrders() {
    _orders.OnPointless += (order, reason) => {
      // The last unit has gone where it was sent, and there it could do something more.
      if (order.About == END_OF_TURN) _hud.Turn.Ask();
      else Refuse(reason);
    };
    _hud.OnEndTurnPressed += sure => Give(new Order(END_OF_TURN, () => _session.EndTurn(_state.GameId, _state.Turn)) {
      Check = () => sure || !_state.HasUnactedUnits() ? GameActionResult.Ok : GameActionResult.NothingToDo
    });
    _hud.OnCapturePressed += pos => Command(pos, null, () => _session.Capture(_state.GameId, _state.Turn, pos), () => ((IMatch)_state).CheckCapture(Me, pos));
    _hud.OnBuildPressed += (pos, building) => Give(new Order($"build {pos}", () => _session.Build(_state.GameId, _state.Turn, pos, building)) {
      Check = () => Construction.Check(_state, Me, pos, building)
    });
    _hud.OnTrainPressed += (city, troop) => Give(new Order($"train {city}", () => _session.TrainTroop(_state.GameId, _state.Turn, city, troop)) {
      Check = () => Training.Check(_state, Me, city, troop)
    });
    _hud.OnCityRewardChosen += (pos, choice) => Give(new Order($"gift {pos}", () => _session.ChooseCityReward(_state.GameId, _state.Turn, pos, choice)) {
      Check = () => HasGifts(pos) ? GameActionResult.Ok : GameActionResult.NothingToDo
    });
    _hud.OnTileActionPressed += (pos, action) => {
      void Send() => _session.PerformTileAction(_state.GameId, _state.Turn, pos, action);
      GameActionResult Check() => TileActions.Check(_state, Me, pos, action);
      if (TileActions.IsForTroop(action)) Command(pos, null, Send, Check);
      else Give(new Order($"ground {pos}", Send) { Check = Check });
    };
    _hud.OnResearchPressed += id => Give(new Order($"learn {id}", () => _session.ResearchTech(_state.GameId, _state.Turn, id)) {
      Check = () => _state.GetTechTreeForMe().Find(tech => tech.Id == id) switch {
        { CanResearch: false } => GameActionResult.TechLocked,
        { CanAfford: false } => GameActionResult.NotEnoughStars,
        _ => GameActionResult.Ok
      }
    });
    _hud.OnDiplomacyActionPressed += (targetId, action) =>
      Give(new Order($"{action} with {targetId}", () => _session.SendDiplomacyAction(_state.GameId, _state.Turn, targetId, (byte)action)));
  }

  /// <summary>Tells one piece of news, and goes on with what the player wanted next if it was the answer to an order.</summary>
  private void TellAnswer(IPacket news, System.Action<IPacket> tell) {
    if (news is DiplomacyActionSuccessPacket talk && talk.PlayerId == _state.MyPlayerId) _orders.Answer(isAccepted: true);
    var isDone = news is not (ChatMessagePacket or ReactionPacket or GameStatePacket) && _orders.Finish();
    tell(news);
    if (!isDone) return;
    if (!_state.IsMyTurn) ForgetOrders();
    // Whoever has nothing to do after all is put down again.
    if (_orders.GoOn()) RecomputeSelectionAndRefresh();
    if (_nextClick is not { } tile || IsUnderWay(_selectedTile)) return;
    _nextClick = null;
    if (!_hud.IsModalOpen) Click(tile);
  }

  private void ForgetOrders() {
    _orders.Forget();
    _nextClick = null;
  }

  private void OnAnswer(IAnswer answer) {
    var result = answer.Result;
    _orders.Answer(result == GameActionResult.Ok);
    // Whoever has run out of time a moment before can see that for themselves.
    if (result == GameActionResult.Ok || (result == GameActionResult.NotYourTurn && !_state.IsMyTurn)) return;
    _nextClick = null;
    Refuse(result);
    RecomputeSelectionAndRefresh();
    // The same rules had allowed it here. If it isn't because of somebody in the fog, the board isn't as it should be.
    if (result is not (GameActionResult.HiddenEnemy or GameActionResult.Unreachable or GameActionResult.DiplomacyBlocked)) _session.Repair();
  }

  private void Refuse(GameActionResult reason) => _hud.ShowToast(TechCatalog.ActionResultMessage(reason), UiTheme.Danger);

  /// <summary>
  /// What the server says is told in turn with everything else that happens. A board where it's somebody else's turn has missed something, and
  /// nobody could go on with it.
  /// </summary>
  private void OnPulse(PulseResponsePacket pulse) {
    if (_state.GameId == 0 || pulse.GameId != _state.GameId || _state.Over || IsCatchingUp || _passing) return;
    if (pulse.IsThere && (pulse.Turn == 0 || (pulse.Turn, pulse.CurrentPlayer) == (_state.Turn, _state.CurrentPlayerId))) return;
    GD.PushWarning($"The board shows turn {_state.Turn} of player {_state.CurrentPlayerId}, and on the server it's {(pulse.IsThere ? $"turn {pulse.Turn} of player {pulse.CurrentPlayer}" : "not open")}");
    _session.Repair();
  }

  /// <summary>Whoever has ended their turn is somewhere else by now: if the line went dead in that very moment, it still counts.</summary>
  private void EndTheTurnAfterAll() {
    var turn = _turnToEnd;
    _turnToEnd = 0;
    if (turn != 0 && turn == _state.Turn && _state.IsMyTurn)
      Give(new Order(END_OF_TURN, () => _session.EndTurn(_state.GameId, _state.Turn)));
  }

  /// <summary>Lets the player know when it's the server that they are waiting for, and doesn't let them wait forever.</summary>
  private void WatchTheLine() {
    _hud.Turn.Line = !_session.Authenticated ? LineState.Gone : _orders.Silence > SLOW_MS ? LineState.Slow : LineState.Good;
    if (_orders.Silence < LOST_MS) return;
    // Whatever has become of it, the server knows how the board looks now.
    ForgetOrders();
    RecomputeSelectionAndRefresh();
    _session.Repair();
  }
}
