namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;

/// <summary>
/// From what the player wants to what the server is told. One order goes out after the other: the next ones wait here, and before each of them it's
/// checked whether it still makes sense.
/// </summary>
internal sealed class Commander {
  private const string END_OF_TURN = "the end of the turn";
  /// <summary>When the server hasn't said a word for this long, the player should know that it isn't because of them.</summary>
  private const ulong SLOW_MS = 1200;
  /// <summary>By then everybody else would have answered, or hung up: this order is lost.</summary>
  private const ulong LOST_MS = 8000;

  private readonly Session _session = Session.Current;
  private readonly ClientGameState _state;
  private readonly Retelling _past;
  /// <summary>The turn that was about to end when the line went dead, or 0.</summary>
  private uint _turnToEnd;
  /// <summary>A click that came while the selected unit was still busy. It counts as soon as the unit is where it's going.</summary>
  private Vector2I? _nextClick;

  /// <summary>Raised when the units can do something else than a moment ago.</summary>
  public event Action? Changed;
  /// <summary>Raised when an order has been done, and everybody has seen it.</summary>
  public event Action? Done;
  /// <summary>Raised when something doesn't work, with the reason.</summary>
  public event Action<GameActionResult>? Refused;
  /// <summary>Raised when the turn should end, but somebody could still do something now.</summary>
  public event Action? HasDoubts;

  internal Orders Orders { get; } = new();

  public bool IsBusy => Orders.IsBusy;
  /// <summary>Whether the player has passed the turn on, and the server hasn't said yes yet.</summary>
  public bool IsEnding => Orders.Has(END_OF_TURN);
  /// <summary>Whether the unit on a tile has been told what to do, and hasn't done it yet.</summary>
  public bool IsUnderWay(Vector2I? unit) => unit is { } tile && Orders.Has(tile);
  /// <summary>Who is on the way, and where to.</summary>
  public IEnumerable<(Vector2I From, Vector2I To)> Marches => Orders.All.Where(order => order is { Unit: not null, Target: not null }).Select(order => (order.Unit!.Value, order.Target!.Value));
  /// <summary>How many units have been told to do something, and could do it.</summary>
  public int UnitsUnderWay => Orders.All.Count(order => order.Unit is { } unit && _state.CanUnitAct(unit));

  private int Me => (int)_state.MyPlayerId;

  /// <param name="state">The match that it's about.</param>
  /// <param name="past">What the player has missed. As long as that is being told nobody listens to them.</param>
  public Commander(ClientGameState state, Retelling past) {
    (_state, _past) = (state, past);
    Orders.OnPointless += (order, reason) => {
      // The last unit has gone where it was sent, and there it could do something more.
      if (order.About == END_OF_TURN) HasDoubts?.Invoke();
      else Refused?.Invoke(reason);
    };
  }

  // What the player can want --------------------------------------------------------------------------------------------------------

  public void Move(Vector2I from, Vector2I to) => Command(from, to, new MoveTroopPacket { From = from, To = to },
    () => _state.GetReachableTiles(from).Contains(to) ? GameActionResult.Ok : _state.Troops[to].IsValid() ? GameActionResult.TileOccupied : GameActionResult.Unreachable);

  public void Attack(Vector2I from, Vector2I target) => Command(from, target, new AttackPacket { From = from, Target = target },
    () => _state.GetAttackableTargets(from).Exists(attack => attack.Position == target) ? GameActionResult.Ok : _state.Troops[target].IsValid() ? GameActionResult.OutOfRange : GameActionResult.NoTarget);

  public void Capture(Vector2I at) => Command(at, null, new CapturePacket { Position = at }, () => ((IMatch)_state).CheckCapture(Me, at));

  public void Build(Vector2I at, BuildingType building) =>
    Give($"build {at}", new BuildPacket { Position = at, Building = (uint)building }, () => Construction.Check(_state, Me, at, building));

  public void Train(Vector2I city, TroopType troop) =>
    Give($"train {city}", new TrainTroopPacket { City = city, TroopType = (uint)troop }, () => Training.Check(_state, Me, city, troop));

  public void ChooseGift(Vector2I city, uint choice) =>
    Give($"gift {city}", new ChooseCityRewardPacket { Position = city, Choice = choice }, () => _state.HasGifts(city) ? GameActionResult.Ok : GameActionResult.NothingToDo);

  public void Act(Vector2I at, TileActionKind action) {
    var order = new TileActionPacket { Position = at, Action = (uint)action };
    GameActionResult Check() => TileActions.Check(_state, Me, at, action);
    if (TileActions.IsForTroop(action)) Command(at, null, order, Check);
    else Give($"ground {at}", order, Check);
  }

  public void Research(string tech) => Give($"learn {tech}", new ResearchTechPacket { TechId = tech }, () => _state.GetTechTreeForMe().Find(one => one.Id == tech) switch {
    { CanResearch: false } => GameActionResult.TechLocked,
    { CanAfford: false } => GameActionResult.NotEnoughStars,
    _ => GameActionResult.Ok,
  });

  public void Negotiate(uint other, DiplomacyAction action) =>
    Give($"{action} with {other}", new DiplomacyActionPacket { TargetPlayerId = other, Action = (byte)action }, () => GameActionResult.Ok);

  /// <param name="isSure">Whether that's what they want although somebody could still do something.</param>
  public void EndTurn(bool isSure) => Give(END_OF_TURN, new EndTurnPacket(), () => isSure || _state.UnactedUnitCount == 0 ? GameActionResult.Ok : GameActionResult.NothingToDo);

  /// <summary>Asks a unit to do something. It has to be the same one when the time comes: somebody else may have taken its place.</summary>
  private void Command(Vector2I unit, Vector2I? target, IOrder order, Func<GameActionResult> check) {
    (uint, TroopType, uint) Who() => (_state.Troops[unit].Player, _state.Troops[unit].Type, _state.Troops[unit].City);
    var who = Who();
    Give($"unit {unit}", order, () => Who() == who ? check() : GameActionResult.NoTroop, unit, target);
  }

  /// <param name="about">What it's about.</param>
  /// <param name="order">What to tell the server.</param>
  /// <param name="check">Whether it still makes sense when it's its turn.</param>
  /// <param name="unit">Who has to do it, if it's a unit.</param>
  /// <param name="target">Where it goes, or whom it hits.</param>
  private void Give(string about, IOrder order, Func<GameActionResult> check, Vector2I? unit = null, Vector2I? target = null) {
    void Send() {
      (order.GameId, order.ExpectedTurn) = (_state.GameId, _state.Turn);
      _session.Send(order);
    }
    if (!_state.IsMyTurn || _past.IsGoingOn || !_session.Authenticated || IsEnding) return;
    if (Orders.Give(new Order(about, Send) { Unit = unit, Target = target, Check = check })) Changed?.Invoke();
  }

  // What the server says about it --------------------------------------------------------------------------------------------------

  /// <summary>Tells one piece of news, and goes on with what the player wanted next if it was the answer to an order.</summary>
  public void Around(IPacket news, Action tell) {
    if (news is DiplomacyActionSuccessPacket talk && talk.PlayerId == _state.MyPlayerId) Orders.Answer(isAccepted: true);
    var isDone = news is not (ChatMessagePacket or ReactionPacket or GameStatePacket) && Orders.Finish();
    tell();
    if (!isDone) return;
    if (!_state.IsMyTurn) Forget();
    // Whoever has nothing to do after all is put down again.
    if (Orders.GoOn()) Changed?.Invoke();
    Done?.Invoke();
  }

  public void Hear(IAnswer answer) {
    var result = answer.Result;
    Orders.Answer(result == GameActionResult.Ok);
    // Whoever has run out of time a moment before can see that for themselves.
    if (result == GameActionResult.Ok || (result == GameActionResult.NotYourTurn && !_state.IsMyTurn)) return;
    _nextClick = null;
    Refused?.Invoke(result);
    Changed?.Invoke();
    // The same rules had allowed it here. If it isn't because of somebody in the fog, the board isn't as it should be.
    if (result is not (GameActionResult.HiddenEnemy or GameActionResult.Unreachable or GameActionResult.DiplomacyBlocked)) _session.Repair();
  }

  /// <summary>
  /// What the server says is told in turn with everything else that happens. A board where it's somebody else's turn has missed something, and
  /// nobody could go on with it.
  /// </summary>
  public void Hear(PulseResponsePacket pulse) {
    if (_state.GameId == 0 || pulse.GameId != _state.GameId || _state.Over || _past.IsGoingOn) return;
    if (pulse.IsThere && (pulse.Turn == 0 || (pulse.Turn, pulse.CurrentPlayer) == (_state.Turn, _state.CurrentPlayerId))) return;
    GD.PushWarning($"The board shows turn {_state.Turn} of player {_state.CurrentPlayerId}, and on the server it's {(pulse.IsThere ? $"turn {pulse.Turn} of player {pulse.CurrentPlayer}" : "not open")}");
    _session.Repair();
  }

  public void Forget() {
    Orders.Forget();
    _nextClick = null;
  }

  /// <summary>Somebody has clicked on a tile while the selected unit was busy: that is about what it does next, from wherever it will be then.</summary>
  public void KeepNextClick(Vector2I unit, Vector2I tile) {
    if (tile != unit && !Marches.Any(march => march.From == unit && march.To == tile)) _nextClick = tile;
  }

  /// <summary>That click, as soon as the unit is there.</summary>
  /// <param name="selected">Where it is.</param>
  public Vector2I? TakeNextClick(Vector2I? selected) {
    if (IsUnderWay(selected)) return null;
    var tile = _nextClick;
    _nextClick = null;
    return tile;
  }

  // The line -----------------------------------------------------------------------------------------------------------------------

  /// <summary>Nobody will answer any more. Whoever has ended their turn in that very moment is somewhere else by now, though: that still counts.</summary>
  public void LoseTheLine() {
    _turnToEnd = Orders.Now?.About == END_OF_TURN ? _state.Turn : 0;
    Forget();
    Changed?.Invoke();
  }

  /// <summary>Everybody is back, and the board is as it should be.</summary>
  public void EndTheTurnAfterAll() {
    var turn = _turnToEnd;
    _turnToEnd = 0;
    if (turn != 0 && turn == _state.Turn) EndTurn(isSure: true);
  }

  /// <summary>Says how the line is, so that the player knows when it's the server that they are waiting for, and doesn't let them wait forever.</summary>
  public LineState Watch() {
    var silence = Orders.Silence;
    if (silence >= LOST_MS) {
      // Whatever has become of it, the server knows how the board looks now.
      Forget();
      Changed?.Invoke();
      _session.Repair();
    }
    return !_session.Authenticated ? LineState.Gone : silence > SLOW_MS ? LineState.Slow : LineState.Good;
  }
}
