namespace OpenPolytopia.Server;

using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>How bots keep the cities they have. A city without anybody in it is a city for anybody.</summary>
public static partial class BotBrain {
  /// <summary>What a guard that falls counts against one that doesn't.</summary>
  private const double FALLS = 100.0;
  /// <summary>What it's worth to have somebody sturdy inside, next to what they leave behind to get there.</summary>
  private const double STURDY = 2.0;
  /// <summary>How often somebody who isn't that good sees that a city could be taken together.</summary>
  private const double DARE = 0.35;

  /// <summary>
  /// The board as the bot knows it, to try things out: who would walk into a city if nobody was there. What it can't see is
  /// not on it.
  /// </summary>
  private sealed class Lookout {
    private readonly BotTurn _turn;
    private readonly TroopManager _board;
    private readonly TroopMovement _movement;
    private readonly byte[] _overlays;
    private readonly byte[] _statuses;
    private readonly List<Vector2I> _enemies = [];
    private readonly Dictionary<Vector2I, List<Vector2I>> _comers = [];

    public Lookout(BotTurn turn) {
      var game = turn.Game;
      (_turn, _board) = (turn, new TroopManager(game.Grid.Size));
      foreach (var type in _troopTypes) {
        if (game.Troops.IsRegistered(type)) _board.RegisterTroop(type, game.Troops[type]);
      }
      foreach (var (index, troop) in game.Troops.Troops()) {
        var position = game.Grid.IndexToGridPosition(index);
        if (!turn.Visible.Contains(index) || game.IsTroopHiddenFrom(turn.BotId, position)) continue;
        _board.SetRaw(index, troop.Raw);
        // Segments can't take anything on their own.
        if (troop.Type != TroopType.Segment && IsHostile((int)troop.Player)) _enemies.Add(position);
      }
      _movement = new TroopMovement(_board, game.Grid);
      (_overlays, _statuses) = (game.CopyTileOverlays(), game.CopyTroopStatuses());
    }

    /// <summary>The enemies that can be in a city on their next turn if nobody stands in it.</summary>
    public List<Vector2I> ComersTo(Vector2I city) =>
      _comers.TryGetValue(city, out var known) ? known : _comers[city] = FindComers(city, null);

    /// <summary>Whether somebody can walk into a city after whoever is in it has gone out to take the place of an enemy.</summary>
    public bool IsOpenAfter(Vector2I city, Vector2I beaten) => FindComers(city, beaten).Count > 0;

    private List<Vector2I> FindComers(Vector2I city, Vector2I? beaten) {
      var inside = _board[city].Raw;
      var enemy = beaten is { } target ? _board[target].Raw : 0;
      Place(city, 0);
      if (beaten is { } ground) Place(ground, inside);
      try {
        return [.. _enemies.Where(from => from != city && from != beaten && CanReach(from, city))];
      }
      finally {
        if (beaten is { } back) Place(back, enemy);
        Place(city, inside);
      }
    }

    private void Place(Vector2I position, uint troop) => _board.SetRaw(_board.GridPositionToIndex(position), troop);

    private bool CanReach(Vector2I from, Vector2I city) =>
      MatchExtensions.Distance(from, city) <= StridesOf(_turn.Game, from) &&
      _turn.Game.ImagineReach(_movement, from, _overlays, _statuses, _turn.Visible.Contains).Contains(city);

    private bool IsHostile(int playerId) =>
      !_turn.Game.AreFriends(_turn.BotId, playerId) && !_turn.Game.IsAttackLocked(playerId, _turn.BotId);
  }

  /// <summary>First things first: whoever stands in a city has to go, and no city is left to whoever comes by.</summary>
  private static bool TryDefend(BotTurn turn, out BotStepResult step) {
    var cities = CitiesToKeep(turn);
    foreach (var city in cities) {
      // Whoever stands in a city takes it on their next turn.
      if (HoldsVisibleEnemy(turn, city) && TryOverwhelm(turn, city, isAllOrNothing: false, out step)) return true;
    }
    var open = cities.Where(city => !turn.Game.Troops[city].IsValid() && turn.Lookout.ComersTo(city).Count > 0).ToList();
    for (var i = 0; i < open.Count; i++) {
      if (TryTrainGuard(turn, open[i], citiesLeft: open.Count - i - 1, out step) || TryCallGuard(turn, open[i], out step)) return true;
    }
    if (turn.Difficulty >= CAREFUL) {
      foreach (var city in cities) {
        if (TrySortie(turn, city, out step)) return true;
      }
    }
    step = default;
    return false;
  }

  /// <summary>The bot's cities, the ones that it would miss the most first.</summary>
  private static List<Vector2I> CitiesToKeep(BotTurn turn) => [
    .. turn.Game.CityIdsOf(turn.BotId).Where(id => IsKept(turn, id))
      .OrderByDescending(id => turn.Game.Cities[id].Capital).ThenByDescending(id => turn.Game.Cities[id].Level)
      .Select(id => turn.Game.Grid.IndexToGridPosition(turn.Game.Cities.GetIndex(id)))
  ];

  /// <summary>Everybody thinks of their capital, but the easy ones may forget about a village that they have taken.</summary>
  private static bool IsKept(BotTurn turn, uint cityId) => turn.Difficulty > 1 || turn.Game.Cities[cityId].Capital ||
    ThinksOf(turn, $"keep:{cityId}", 1.0 - SlipOf(turn.Difficulty));

  /// <summary>
  /// Cities that can't help themselves when somebody comes: either they are already inside, or there is no room for one more
  /// unit. Where there is, a new guard is quicker than whoever is far away.
  /// </summary>
  private static List<Vector2I> CitiesInNeed(BotTurn turn) => [
    .. CitiesToKeep(turn).Where(city => HoldsVisibleEnemy(turn, city) ||
      (!turn.Game.Troops[city].IsValid() && !HasRoom(turn, city) && EnemiesNear(turn, city, NEARBY) > 0))
  ];

  private static bool HasRoom(BotTurn turn, Vector2I position) =>
    turn.Game.CityAt(position) is { } city && city.Troops < Training.CapacityOf(city);

  /// <summary>Whether a unit is all that keeps an enemy from walking into the city where it is.</summary>
  private static bool IsGuarding(BotTurn turn, Vector2I position) =>
    turn.Game.CityAt(position) is { } city && city.Owner == turn.BotId &&
    IsKept(turn, (uint)turn.Game.Grid[position].City) && turn.Lookout.ComersTo(position).Count > 0;

  /// <summary>Whether a new unit could take the place of the one that leaves a city, in the same turn.</summary>
  private static bool CanReplace(BotTurn turn, Vector2I position) => HasRoom(turn, position) &&
    turn.Bot.Stars >= (int)turn.Game.Troops[turn.Game.Troops.VariantFor(turn.Bot.Tribe, TroopType.Warrior)].Cost;

  /// <summary>Whether an attack would leave a city to the others: whoever wins next to the gates goes out after the enemy.</summary>
  private static bool LeavesOpen(BotTurn turn, Vector2I from, Vector2I target) {
    if (!IsGuarding(turn, from) || CanReplace(turn, from)) return false;
    var forecast = Combat.Forecast(turn.Game, from, target);
    return forecast.Dies || (MovesIn(turn, from, target, forecast) && turn.Lookout.IsOpenAfter(from, target));
  }

  /// <summary>Whether a unit takes the ground of the enemy that it beats.</summary>
  private static bool MovesIn(BotTurn turn, Vector2I from, Vector2I target, CombatForecast forecast) {
    var (game, type) = (turn.Game, turn.Game.Troops[from].Type);
    return forecast.Kills && game.Troops[type].Range == 1 &&
           (game.CanStand(turn.BotId, type, target) || (game.Troops[type].Skills.Walks() && IsPort(turn, target)));
  }

  private static bool IsPort(BotTurn turn, Vector2I position) => TroopMovement.IsFriendlyPort(turn.Game.Grid[position],
    (uint)turn.BotId, (a, b) => turn.Game.AreFriends((int)a, (int)b));

  /// <summary>While there are stars for a new guard, the old one can go out and beat whoever is in front of the gates.</summary>
  private static bool TrySortie(BotTurn turn, Vector2I city, out BotStepResult step) {
    step = default;
    if (!IsGuarding(turn, city)) return false;
    var prey = Combat.TargetsOf(turn.Game, turn.BotId, city)
      .Where(target => !turn.HasFailed($"attack:{city}:{target}") && Combat.Forecast(turn.Game, city, target).Kills && !LeavesOpen(turn, city, target)).ToList();
    return prey.Count > 0 && Strike(turn, city, prey.MaxBy(target => ScoreAttack(turn, city, target)), out step);
  }

  /// <summary>Cities fall when everybody goes for them together.</summary>
  private static bool TryStorm(BotTurn turn, out BotStepResult step) {
    var game = turn.Game;
    foreach (var index in game.Cities.Cities) {
      var city = game.Grid.IndexToGridPosition(index);
      if (!IsPrize(turn, city) || !HoldsVisibleEnemy(turn, city)) continue;
      if (turn.Difficulty < CAREFUL && !ThinksOf(turn, $"storm:{city}", DARE)) continue;
      if (TryOverwhelm(turn, city, isAllOrNothing: true, out step)) return true;
    }
    step = default;
    return false;
  }

  /// <summary>What a unit can do to an enemy, from where it is or after a few steps.</summary>
  private readonly record struct Blow(Vector2I From, Vector2I At, CombatForecast Forecast, bool MovesIn) {
    /// <summary>Whether the enemy won't give any orders on its next turn.</summary>
    public bool Settles => Forecast.Kills || Forecast.Converts || Forecast.Freezes;
    public bool IsNear => From == At;
  }

  /// <summary>
  /// Goes for the enemy in a city. When the units around are enough they do it together, the archers first and whoever moves in
  /// last; when they aren't, they can still make sure that it doesn't come for free.
  /// </summary>
  private static bool TryOverwhelm(BotTurn turn, Vector2I city, bool isAllOrNothing, out BotStepResult step) {
    step = default;
    var blows = BlowsOn(turn, city);
    var last = blows.Where(b => b.Settles).ToList();
    var isEnough = last.Count > 0 || blows.Sum(b => b.Forecast.Damage) >= turn.Game.Troops[city].Hp;
    if (isAllOrNothing && !isEnough) return false;
    var next = last.Count > 0
      ? last.MaxBy(b => (b.MovesIn ? 2 : 0) + (b.IsNear ? 1 : 0))
      : blows.Where(b => isEnough || (b.IsNear && ScoreAttack(turn, b.From, city) > -turn.Nature.Nerve))
        .OrderBy(b => b.Forecast.Retaliation).ThenByDescending(b => b.Forecast.Damage).FirstOrDefault();
    if (next == default) return false;
    return next.IsNear ? Strike(turn, next.From, city, out step) : March(turn, next.From, next.At, out step);
  }

  /// <summary>Everybody who can hit the enemy in a city this turn, and live.</summary>
  private static List<Blow> BlowsOn(BotTurn turn, Vector2I city) {
    var game = turn.Game;
    List<Blow> blows = [];
    foreach (var (from, _) in turn.Units) {
      if (HasBetterToDo(turn, from, city) || turn.HasFailed($"attack:{from}:{city}") || FindStand(turn, from, city) is not { } at) continue;
      var forecast = Combat.Forecast(game, from, city, MatchExtensions.Distance(at, city));
      var blow = new Blow(from, at, forecast, MovesIn(turn, from, city, forecast));
      // The others need their guards too.
      var isMissed = (blow.MovesIn || !blow.IsNear) && IsGuarding(turn, from) && !CanReplace(turn, from);
      if (!forecast.Dies && !isMissed && (forecast.Damage > 0 || blow.Settles)) blows.Add(blow);
    }
    return blows;
  }

  /// <summary>Whether a unit is about to take a city, and shouldn't be called away for another one. For the capital it should.</summary>
  private static bool HasBetterToDo(BotTurn turn, Vector2I from, Vector2I city) =>
    IsPrize(turn, from) && turn.Game.IsFresh(from) && turn.Game.CityAt(city) is not { Capital: true };

  /// <summary>Where a unit would hit an enemy from: right here, or the best place that it can get to first.</summary>
  private static Vector2I? FindStand(BotTurn turn, Vector2I from, Vector2I target) {
    var (game, type) = (turn.Game, turn.Game.Troops[turn.Game.Troops[from].Type]);
    if (Combat.Check(game, turn.BotId, from, target) == GameActionResult.Ok) return from;
    if (!type.Skills.HasSkill(Skill.Dash) || Combat.CheckReady(game, turn.BotId, from) != GameActionResult.Ok ||
        MatchExtensions.Distance(from, target) > StridesOf(game, from) + (int)type.Range)
      return null;
    var stands = game.ReachableTiles(turn.BotId, from).Where(to => MatchExtensions.Distance(to, target) <= (int)type.Range &&
      !turn.HasFailed($"move:{from}:{to}") && ArrivesReady(turn, type, to)).ToList();
    return stands.Count == 0 ? null : stands.MaxBy(to => (MatchExtensions.Distance(to, target) * 2) - EnemiesNear(turn, to, 1));
  }

  /// <summary>How many tiles away a unit can be at most after a move, on the best of roads.</summary>
  private static int StridesOf(Game game, Vector2I position) => 2 * (int)TroopMovement.PointsOf(game.Troops[game.Troops[position].Type],
    game.GetTroopStatus(position), game.GetTroopNote(position).Tail);

  /// <summary>Whether a unit can still fight when it gets to a tile: going aboard, ashore or off the ice takes a whole turn.</summary>
  private static bool ArrivesReady(BotTurn turn, Troop type, Vector2I to) {
    var isWater = TroopMovement.IsWater(turn.Game.Grid[to]);
    if (type.Skills.HasSkill(Skill.Carry)) return isWater;
    if (type.Skills.HasSkill(Skill.Skate)) return isWater && turn.Game.GetOverlay(to) == TileOverlay.Ice;
    return !type.Skills.Walks() || !IsPort(turn, to);
  }

  /// <summary>Trains the best guard for a city that can be paid for, and keeps something for the cities that come after it.</summary>
  private static bool TryTrainGuard(BotTurn turn, Vector2I city, int citiesLeft, out BotStepResult step) {
    step = default;
    var game = turn.Game;
    int CostOf(TroopType type) => (int)game.Troops[type].Cost;
    var recruits = _troopTypes.Where(type => !turn.HasFailed($"train:{city}:{type}") &&
      Training.Check(game, turn.BotId, city, type) == GameActionResult.Ok).ToList();
    if (recruits.Count == 0) return false;
    var cheapest = recruits.Min(CostOf);
    var purse = Math.Max(cheapest, turn.Bot.Stars - (citiesLeft * cheapest));
    return Train(turn, city, recruits.Where(type => CostOf(type) <= purse).MaxBy(type => ScoreGuard(turn, city, type)), out step);
  }

  /// <summary>Whoever lives through what is coming will do; among those, the one that is of more use afterwards.</summary>
  private static double ScoreGuard(BotTurn turn, Vector2I city, TroopType type) {
    var (game, unit) = (turn.Game, turn.Game.Troops[type]);
    var shelter = !unit.Skills.HasSkill(Skill.Fortify) ? 1f : game.CityAt(city) is { Wall: true } ? Combat.WALL_BONUS : Combat.TERRAIN_BONUS;
    var blows = turn.Lookout.ComersTo(city).Sum(enemy => DamageCalculator.ComputeRangedDamage(Combat.AttackOf(game, enemy),
      game.Troops[enemy].Hp, game.MaxHpAt(enemy), unit.Defense, unit.MaxHp, unit.MaxHp, shelter));
    return ScoreUnit(turn, type, isFrontline: true) - (blows < unit.MaxHp ? 0.0 : FALLS * blows / unit.MaxHp);
  }

  /// <summary>How long somebody holds out inside a city; a warrior in good health is worth 3.</summary>
  private static double SturdinessOf(Troop unit, uint hp) => hp * unit.Defense * (unit.Skills.HasSkill(Skill.Fortify) ? Combat.TERRAIN_BONUS : 1.0) / 10.0;

  /// <summary>Without stars, or without room for one more, somebody has to come back: whoever is missed the least.</summary>
  private static bool TryCallGuard(BotTurn turn, Vector2I city, out BotStepResult step) {
    step = default;
    var game = turn.Game;
    var isCapital = game.CityAt(city) is { Capital: true };
    var sights = LookAround(turn);
    var (bestFrom, bestScore) = (default(Vector2I), double.NegativeInfinity);
    foreach (var (from, troop) in turn.Units) {
      if (!game.CanStillMove(from) || HasBetterToDo(turn, from, city) || turn.HasFailed($"move:{from}:{city}") || !game.ReachableTiles(turn.BotId, from).Contains(city)) continue;
      // Nobody opens a door to close another one, unless it's the one of the capital.
      if (IsGuarding(turn, from) && !isCapital && !CanReplace(turn, from)) continue;
      var type = game.Troops[troop.Type];
      var score = (SturdinessOf(type, troop.Hp) * STURDY) - ScorePosition(turn, sights, from, type);
      if (score > bestScore) (bestFrom, bestScore) = (from, score);
    }
    return !double.IsNegativeInfinity(bestScore) && March(turn, bestFrom, city, out step);
  }
}
