namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;

public enum DiplomacyState : byte { Neutral = 0, PeacePending = 1, Peace = 2, War = 3 }

public enum DiplomacyAction : byte {
  EstablishEmbassy = 0,
  OfferPeace = 1,
  AcceptPeace = 2,
  DeclinePeace = 3,
  BreakPeace = 4,
}

/// <summary>How two players stand to each other, the one with the lower number first.</summary>
/// <param name="PlayerA">One of them.</param>
/// <param name="PlayerB">The other one.</param>
/// <param name="State">What there is between them.</param>
/// <param name="PeaceOffererId">Who waits for an answer; 0 when nobody does.</param>
/// <param name="PeaceOfferedTurn">Since when.</param>
/// <param name="WarBrokenTurn">When their last war has begun; 0 when there was none.</param>
public sealed record Relation(int PlayerA, int PlayerB, DiplomacyState State, int PeaceOffererId, uint PeaceOfferedTurn,
  uint WarBrokenTurn);

public sealed record EmbassySnapshot(int FromPlayerId, int ToPlayerId);

/// <summary>
/// Who has made peace with whom, who has offered it, who has broken it, and who has an embassy where. What any of that does to the board is
/// up to the <see cref="Game"/>.
/// </summary>
public sealed class Diplomacy {
  /// <summary>How many turns an offer is good for, and how long nobody wants to hear about peace after a war has begun.</summary>
  private const uint PATIENCE = 2;
  /// <summary>
  /// What an embassy gives to both sides every turn, and what it gives when they are at peace, and what peace gives without one.
  /// </summary>
  private const int EMBASSY = 2, EMBASSY_OF_FRIENDS = 4, PEACE = 2;

  private readonly IReadOnlyList<PlayerState> _players;
  private readonly Dictionary<(int A, int B), Relation> _relations = [];
  private readonly HashSet<(int From, int To)> _embassies = [];
  /// <summary>Who has just broken a treaty has to wait for a turn before they can attack.</summary>
  private readonly Dictionary<int, HashSet<int>> _locks = [];

  public Diplomacy(IReadOnlyList<PlayerState> players) => _players = players;

  /// <summary>Goes on where a match has been put away. Whatever is about somebody who doesn't play in it is left out.</summary>
  internal Diplomacy(IReadOnlyList<PlayerState> players, GameSnapshot saved) : this(players) {
    bool AreHere(int a, int b) => a != b && Find(a) != null && Find(b) != null;
    foreach (var relation in saved.DiplomacyPairs ?? []) {
      if (AreHere(relation.PlayerA, relation.PlayerB)) _relations[KeyOf(relation.PlayerA, relation.PlayerB)] = relation;
    }
    foreach (var (from, to) in saved.Embassies ?? []) {
      if (AreHere(from, to)) _embassies.Add((from, to));
    }
    foreach (var (attacker, targets) in saved.AttackLocks ?? []) {
      foreach (var target in targets ?? []) {
        if (AreHere(attacker, target)) Lock(attacker, target);
      }
    }
  }

  public DiplomacyState StateOf(int a, int b) =>
    a != b && _relations.TryGetValue(KeyOf(a, b), out var relation) ? relation.State : DiplomacyState.Neutral;

  public bool HasEmbassy(int from, int to) => _embassies.Contains((from, to));

  /// <summary>Whether somebody can't attack somebody else before their next turn.</summary>
  public bool IsLocked(int attacker, int target) => _locks.TryGetValue(attacker, out var targets) && targets.Contains(target);

  /// <summary>Where a player has an embassy.</summary>
  public IReadOnlyList<uint> EmbassiesOf(int player) =>
    InOrder(_embassies.Where(embassy => embassy.From == player).Select(embassy => embassy.To));

  /// <summary>Everybody who is at peace with a player.</summary>
  public IReadOnlyList<uint> FriendsOf(int player) =>
    InOrder(_players.Where(other => other.Alive && StateOf(player, other.Id) == DiplomacyState.Peace).Select(other => other.Id));

  /// <summary>Everybody who waits for the answer of a player.</summary>
  public IReadOnlyList<uint> OffersTo(int player) => InOrder(_relations.Values
    .Where(relation => IsAbout(relation, player) && relation.State == DiplomacyState.PeacePending && relation.PeaceOffererId != player)
    .Select(relation => relation.PeaceOffererId));

  /// <summary>Everybody whom a player can't attack before their next turn.</summary>
  public IReadOnlyList<uint> LockedTargetsOf(int player) =>
    InOrder(_players.Where(other => IsLocked(player, other.Id)).Select(other => other.Id));

  /// <summary>
  /// What a player gets out of it every turn. Bots ask again and again while they think, so there are no lists here that somebody has to
  /// clean up.
  /// </summary>
  public int IncomeOf(int player) {
    if (Find(player) is not { Alive: true }) return 0;
    var (income, friends) = (0, 0);
    foreach (var (from, to) in _embassies) {
      if ((from == player || to == player) && Find(from == player ? to : from) is { Alive: true })
        income += WorthOf(StateOf(from, to) == DiplomacyState.Peace);
    }
    foreach (var other in _players) {
      if (other.Alive && StateOf(player, other.Id) == DiplomacyState.Peace) friends++;
    }
    return income + (friends * PEACE);
  }

  /// <summary>What an embassy brings in for both of them.</summary>
  private static int WorthOf(bool areFriends) => areFriends ? EMBASSY_OF_FRIENDS : EMBASSY;

  /// <summary>What treaties bring in every turn, whoever keeps the books.</summary>
  /// <param name="embassies">Whether they are friends, for every embassy that one of them has at the other's.</param>
  /// <param name="friends">With how many somebody is at peace.</param>
  public static int WorthOf(IEnumerable<bool> embassies, int friends) =>
    embassies.Sum(WorthOf) + (friends * PEACE);

  /// <summary>What it costs to do something; only embassies cost anything.</summary>
  public int CostOf(PlayerState actor, DiplomacyAction action) =>
    action == DiplomacyAction.EstablishEmbassy ? Economy.EmbassyCost(_embassies.Count(embassy => embassy.From == actor.Id)) : 0;

  /// <summary>Whether somebody can do something with somebody else now, and if not, why.</summary>
  public GameActionResult Check(PlayerState actor, PlayerState target, DiplomacyAction action, uint turn) {
    if (actor == target || !target.Alive || !Enum.IsDefined(action)) return GameActionResult.InvalidParameters;
    if (actor.IsTeammateOf(target)) return GameActionResult.DiplomacyBlocked;
    var isApproach = action is DiplomacyAction.EstablishEmbassy or DiplomacyAction.OfferPeace;
    if (isApproach && !actor.TechTree.Unlocks(TechIds.DIPLOMACY)) return GameActionResult.TechLocked;
    if (isApproach && !actor.MetPlayers.Contains(target.Id)) return GameActionResult.DiplomacyBlocked;

    var between = Between(actor.Id, target.Id);
    var isPossible = action switch {
      DiplomacyAction.EstablishEmbassy => between.State != DiplomacyState.War && !HasEmbassy(actor.Id, target.Id),
      DiplomacyAction.OfferPeace => between.State == DiplomacyState.Neutral || (between.State == DiplomacyState.War &&
        (between.WarBrokenTurn == 0 || turn >= between.WarBrokenTurn + PATIENCE)),
      DiplomacyAction.BreakPeace => between.State == DiplomacyState.Peace,
      _ => between.State == DiplomacyState.PeacePending && between.PeaceOffererId == target.Id,
    };
    if (!isPossible) return GameActionResult.DiplomacyBlocked;
    return actor.Stars < CostOf(actor, action) ? GameActionResult.NotEnoughStars : GameActionResult.Ok;
  }

  /// <summary>Writes down what <see cref="Check"/> has allowed.</summary>
  public void Do(PlayerState actor, PlayerState target, DiplomacyAction action, uint turn) {
    var between = Between(actor.Id, target.Id);
    switch (action) {
      case DiplomacyAction.EstablishEmbassy:
        _embassies.Add((actor.Id, target.Id));
        break;
      case DiplomacyAction.OfferPeace:
        Write(between with { State = DiplomacyState.PeacePending, PeaceOffererId = actor.Id, PeaceOfferedTurn = turn });
        break;
      case DiplomacyAction.BreakPeace:
        GoToWar(actor.Id, target.Id, turn);
        Lock(actor.Id, target.Id);
        break;
      default:
        Settle(between, action == DiplomacyAction.AcceptPeace ? DiplomacyState.Peace : DiplomacyState.Neutral);
        break;
    }
  }

  /// <summary>Somebody has attacked somebody else: the ambassadors go home, and whatever they have talked about is off the table.</summary>
  public void GoToWar(int attacker, int defender, uint turn) {
    _embassies.Remove((attacker, defender));
    _embassies.Remove((defender, attacker));
    var between = Between(attacker, defender);
    if (between.State != DiplomacyState.War) Settle(between with { WarBrokenTurn = turn }, DiplomacyState.War);
  }

  /// <summary>
  /// The turn of a player begins: they can attack whom they want again, and offers that nobody has answered are off the table.
  /// </summary>
  public void BeginTurn(int player, uint turn) {
    _locks.Remove(player);
    foreach (var relation in _relations.Values.ToList()) {
      if (relation.State == DiplomacyState.PeacePending && turn >= relation.PeaceOfferedTurn + PATIENCE)
        Settle(relation, DiplomacyState.Neutral);
    }
  }

  /// <summary>Somebody is out of the match. Only the wars that they have been in stay in the books.</summary>
  public void Forget(int player) {
    _embassies.RemoveWhere(embassy => embassy.From == player || embassy.To == player);
    foreach (var relation in _relations.Values.Where(relation => IsAbout(relation, player)).ToList()) {
      if (relation.WarBrokenTurn > 0) Settle(relation, DiplomacyState.Neutral);
      else _relations.Remove(KeyOf(relation.PlayerA, relation.PlayerB));
    }
    _locks.Remove(player);
    foreach (var targets in _locks.Values) targets.Remove(player);
  }

  // What is put away with a match --------------------------------------------------------------------------------------

  internal IReadOnlyList<Relation>? Relations =>
    _relations.Count > 0 ? [.. _relations.Values.OrderBy(relation => relation.PlayerA).ThenBy(relation => relation.PlayerB)] : null;

  internal IReadOnlyList<EmbassySnapshot>? Embassies =>
    _embassies.Count > 0 ? [.. _embassies.Order().Select(embassy => new EmbassySnapshot(embassy.From, embassy.To))] : null;

  internal Dictionary<int, int[]>? Locks {
    get {
      var locks = _locks.Where(entry => entry.Value.Count > 0).ToDictionary(entry => entry.Key, entry => entry.Value.Order().ToArray());
      return locks.Count > 0 ? locks : null;
    }
  }

  private static (int A, int B) KeyOf(int a, int b) => a < b ? (a, b) : (b, a);
  private static bool IsAbout(Relation relation, int player) => relation.PlayerA == player || relation.PlayerB == player;
  private static IReadOnlyList<uint> InOrder(IEnumerable<int> players) => [.. players.Order().Select(id => (uint)id)];

  private PlayerState? Find(int id) {
    foreach (var player in _players) {
      if (player.Id == id) return player;
    }
    return null;
  }

  private Relation Between(int a, int b) =>
    _relations.GetValueOrDefault(KeyOf(a, b)) ?? new Relation(Math.Min(a, b), Math.Max(a, b), DiplomacyState.Neutral, 0, 0, 0);

  private void Write(Relation relation) => _relations[KeyOf(relation.PlayerA, relation.PlayerB)] = relation;

  /// <summary>Nobody waits for an answer any more.</summary>
  private void Settle(Relation between, DiplomacyState state) =>
    Write(between with { State = state, PeaceOffererId = 0, PeaceOfferedTurn = 0 });

  private void Lock(int attacker, int target) {
    if (!_locks.TryGetValue(attacker, out var targets)) _locks[attacker] = targets = [];
    targets.Add(target);
  }
}
