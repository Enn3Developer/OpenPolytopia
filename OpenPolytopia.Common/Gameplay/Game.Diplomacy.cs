namespace OpenPolytopia.Common.Gameplay;

using System.Collections.Generic;
using System.Linq;
using Godot;

public enum DiplomacyState : byte { Neutral = 0, PeacePending = 1, Peace = 2, War = 3 }

public enum DiplomacyAction : byte {
  EstablishEmbassy = 0,
  OfferPeace = 1,
  AcceptPeace = 2,
  DeclinePeace = 3,
  BreakPeace = 4,
}

/// <summary>Diplomatic treaties, embassies, peace cooldowns, and anti-backstab locks.</summary>
public partial class Game {
  private readonly Dictionary<(int A, int B), DiplomacyState> _diplomacyStates = [];
  private readonly Dictionary<(int A, int B), (int OffererId, uint OfferedTurn)> _peaceOffers = [];
  private readonly Dictionary<(int A, int B), uint> _warBrokenTurns = [];
  private readonly HashSet<(int From, int To)> _embassies = [];
  private readonly Dictionary<int, HashSet<int>> _attackLocks = [];

  private static (int A, int B) PairKey(int x, int y) => x < y ? (x, y) : (y, x);

  public DiplomacyState GetDiplomacyState(int a, int b) =>
    a != b && _diplomacyStates.TryGetValue(PairKey(a, b), out var state) ? state : DiplomacyState.Neutral;

  public bool HasEmbassy(int fromPlayerId, int toPlayerId) => _embassies.Contains((fromPlayerId, toPlayerId));

  /// <summary>Whether it's still too early for anybody to do any harm.</summary>
  public bool IsMorning => Settings.House.Has(HouseRules.SlowMorning) && Turn <= House.MORNING;

  public bool IsAttackLocked(int attackerId, int targetId) =>
    (IsMorning && attackerId != targetId && targetId != 0) || (_attackLocks.TryGetValue(attackerId, out var locked) && locked.Contains(targetId));

  public IReadOnlyList<uint> EmbassiesOf(int playerId) =>
    [.. _embassies.Where(e => e.From == playerId).Select(e => e.To).OrderBy(id => id).Select(id => (uint)id)];

  public IReadOnlyList<uint> PeaceAlliesOf(int playerId) =>
    [.. Players
      .Where(p => p.Id != playerId && p.Alive && GetDiplomacyState(playerId, p.Id) == DiplomacyState.Peace)
      .Select(p => p.Id)
      .OrderBy(id => id)
      .Select(id => (uint)id)];

  public IReadOnlyList<uint> PendingPeaceFromOf(int playerId) =>
    [.. _peaceOffers
      .Where(entry => (entry.Key.A == playerId || entry.Key.B == playerId) &&
                      entry.Value.OffererId != playerId &&
                      GetDiplomacyState(entry.Key.A, entry.Key.B) == DiplomacyState.PeacePending)
      .Select(entry => entry.Value.OffererId)
      .OrderBy(id => id)
      .Select(id => (uint)id)];

  public IReadOnlyList<uint> AttackLockedTargetsOf(int playerId) => [.. Players.Where(other => IsAttackLocked(playerId, other.Id)).Select(other => (uint)other.Id).OrderBy(id => id)];

  public int DiplomacyIncome(int playerId) {
    if (this[playerId] is not { Alive: true }) return 0;
    var income = 0;
    foreach (var (from, to) in _embassies) {
      if (from != playerId && to != playerId) continue;
      if (this[from]?.Alive != true || this[to]?.Alive != true) continue;
      income += GetDiplomacyState(from, to) == DiplomacyState.Peace ? 4 : 2;
    }

    foreach (var other in Players) {
      if (other.Id != playerId && other.Alive && GetDiplomacyState(playerId, other.Id) == DiplomacyState.Peace)
        income += 2;
    }
    return income;
  }

  public GameActionResult PerformDiplomacyAction(int actorId, int targetId, DiplomacyAction action) {
    var turnResult = CheckTurn(actorId, out var actor);
    if (turnResult != GameActionResult.Ok) return turnResult;
    if (targetId == actorId || this[targetId] is not { Alive: true }) return GameActionResult.InvalidParameters;
    if (AreTeammates(actorId, targetId)) return GameActionResult.DiplomacyBlocked;

    var key = PairKey(actorId, targetId);
    var state = GetDiplomacyState(actorId, targetId);

    switch (action) {
      case DiplomacyAction.EstablishEmbassy: {
        if (!actor.TechTree.Unlocks(TechIds.DIPLOMACY)) return GameActionResult.TechLocked;
        if (!actor.MetPlayers.Contains(targetId)) return GameActionResult.DiplomacyBlocked;
        if (state == DiplomacyState.War || _embassies.Contains((actorId, targetId)))
          return GameActionResult.DiplomacyBlocked;
        var cost = Economy.EmbassyCost(EmbassiesOf(actorId).Count);
        if (actor.Stars < cost) return GameActionResult.NotEnoughStars;

        actor.Stars -= cost;
        _embassies.Add((actorId, targetId));
        var targetCityId = ResolveCapitalId(targetId);
        if (targetCityId == 0) targetCityId = CityIdsOf(targetId).FirstOrDefault();
        if (targetCityId != 0) {
          var targetCapPos = Grid.IndexToGridPosition(Cities.GetIndex(targetCityId));
          RevealAround(actor, targetCapPos, radius: 1);
        }
        Settle();
        return GameActionResult.Ok;
      }
      case DiplomacyAction.OfferPeace: {
        if (!actor.TechTree.Unlocks(TechIds.DIPLOMACY)) return GameActionResult.TechLocked;
        if (!actor.MetPlayers.Contains(targetId)) return GameActionResult.DiplomacyBlocked;
        var canOffer = state == DiplomacyState.Neutral ||
                       (state == DiplomacyState.War &&
                        (!_warBrokenTurns.TryGetValue(key, out var brokenTurn) || Turn >= brokenTurn + 2));
        if (!canOffer) return GameActionResult.DiplomacyBlocked;

        _diplomacyStates[key] = DiplomacyState.PeacePending;
        _peaceOffers[key] = (actorId, Turn);
        return GameActionResult.Ok;
      }
      case DiplomacyAction.AcceptPeace: {
        if (state != DiplomacyState.PeacePending ||
            !_peaceOffers.TryGetValue(key, out var offer) ||
            offer.OffererId != targetId)
          return GameActionResult.DiplomacyBlocked;

        _diplomacyStates[key] = DiplomacyState.Peace;
        _peaceOffers.Remove(key);
        return GameActionResult.Ok;
      }
      case DiplomacyAction.DeclinePeace: {
        if (state != DiplomacyState.PeacePending ||
            !_peaceOffers.TryGetValue(key, out var offer) ||
            offer.OffererId != targetId)
          return GameActionResult.DiplomacyBlocked;

        _diplomacyStates[key] = DiplomacyState.Neutral;
        _peaceOffers.Remove(key);
        return GameActionResult.Ok;
      }
      case DiplomacyAction.BreakPeace: {
        if (state != DiplomacyState.Peace) return GameActionResult.DiplomacyBlocked;

        _diplomacyStates[key] = DiplomacyState.War;
        _warBrokenTurns[key] = Turn;
        _peaceOffers.Remove(key);
        _embassies.Remove((actorId, targetId));
        _embassies.Remove((targetId, actorId));

        if (!_attackLocks.TryGetValue(actorId, out var locked)) {
          locked = [];
          _attackLocks[actorId] = locked;
        }
        locked.Add(targetId);

        EvictTroopsFromTerritory(actor, targetId);
        Settle();
        return GameActionResult.Ok;
      }
      default:
        return GameActionResult.InvalidParameters;
    }
  }

  internal void TriggerHostileWar(int attackerId, int defenderId) {
    if (attackerId == defenderId || AreTeammates(attackerId, defenderId)) return;
    var key = PairKey(attackerId, defenderId);
    _embassies.Remove((attackerId, defenderId));
    _embassies.Remove((defenderId, attackerId));
    _peaceOffers.Remove(key);
    if (GetDiplomacyState(attackerId, defenderId) != DiplomacyState.War) {
      _diplomacyStates[key] = DiplomacyState.War;
      _warBrokenTurns[key] = Turn;
    }
  }

  internal void OnBeginTurnDiplomacy(PlayerState player) {
    _attackLocks.Remove(player.Id);
    var expiredKeys = _peaceOffers
      .Where(entry => Turn >= entry.Value.OfferedTurn + 2)
      .Select(entry => entry.Key)
      .ToList();
    foreach (var key in expiredKeys) {
      _diplomacyStates[key] = DiplomacyState.Neutral;
      _peaceOffers.Remove(key);
    }
  }

  internal void CleanupDiplomacyForEliminated(int playerId) {
    _embassies.RemoveWhere(e => e.From == playerId || e.To == playerId);
    var offerKeys = _peaceOffers.Keys.Where(k => k.A == playerId || k.B == playerId).ToList();
    foreach (var key in offerKeys) _peaceOffers.Remove(key);
    var stateKeys = _diplomacyStates.Keys.Where(k => k.A == playerId || k.B == playerId).ToList();
    foreach (var key in stateKeys) _diplomacyStates.Remove(key);
    _attackLocks.Remove(playerId);
    foreach (var locked in _attackLocks.Values) locked.Remove(playerId);
  }

  private void EvictTroopsFromTerritory(PlayerState actor, int targetOwnerId) {
    var toEvict = Troops.Troops()
      .Where(e => e.Troop.Player == (uint)actor.Id && Grid[e.Index].Owner == targetOwnerId)
      .Select(e => e.Index)
      .ToList();
    if (toEvict.Count == 0) return;

    foreach (var index in toEvict) {
      var troop = Troops[index];
      if (!troop.IsValid()) continue;

      var origin = Grid.IndexToGridPosition(index);
      if (FindEvictionTile(actor.Id, origin, targetOwnerId, troop.Type) is not { } dest) {
        RemoveTroop(index);
        continue;
      }

      var wasMoved = troop.Moved;
      var wasAttacked = troop.Attacked;
      Troops.MoveTroop(origin, dest);
      MoveTroopAuxState(origin, dest);
      Reattach(origin, dest);
      Troops.ModifyTroop(dest, (ref TroopData data) => {
        data.Moved = wasMoved;
        data.Attacked = wasAttacked;
      });
      RevealAround(actor, dest, VisionRadiusAt(dest, troop.Type));
    }
  }

  /// <summary>The closest place out of somebody's land; between two of them, the one on the way the troop came from.</summary>
  private Vector2I? FindEvictionTile(int playerId, Vector2I origin, int forbiddenOwnerId, TroopType type) {
    var ways = Compass.FanOut(-this.FacingAt(origin)).ToList();
    var visited = new HashSet<Vector2I> { origin };
    var queue = new Queue<Vector2I>([origin]);

    while (queue.TryDequeue(out var current)) {
      foreach (var next in ways.Select(way => current + way)) {
        if (!IsInside(next) || !visited.Add(next)) continue;
        if (Grid[next].Owner != forbiddenOwnerId && !Troops[next].IsValid() && this.CanStand(playerId, type, next))
          return next;
        queue.Enqueue(next);
      }
    }
    return null;
  }
}
