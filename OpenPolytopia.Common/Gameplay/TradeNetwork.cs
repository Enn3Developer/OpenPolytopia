namespace OpenPolytopia.Common.Gameplay;

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What carries goods where there are no roads.</summary>
public enum TradeWay { Sea, Roots, Currents }

/// <summary>A way from one harbor, city, mycelium or atoll to another, tile by tile, both ends included.</summary>
public sealed record TradeRoute(TradeWay Way, IReadOnlyList<Vector2I> Tiles) {
  public Vector2I Start => Tiles[0];
  public Vector2I End => Tiles[^1];

  public bool Joins(Vector2I a, Vector2I b) => (Start == a && End == b) || (Start == b && End == a);
}

/// <summary>
/// Everything a capital trades with. Goods follow roads, which cities and villages are part of, cross the water from one
/// harbor to another that is close enough, and travel along the roots of a mycelium or with the currents around an atoll.
/// They go through the land of friends but not of enemies, and never into the unknown.
/// </summary>
public sealed class TradeNetwork {
  /// <summary>The most water, or ice, between two harbors that trade with each other.</summary>
  public const int SEA_REACH = 5;
  /// <summary>How far the roots of a mycelium go to find a city, or another mycelium.</summary>
  public const int ROOT_REACH = 3;
  /// <summary>How far the currents around an atoll go to find a city, or another atoll.</summary>
  public const int CURRENT_REACH = 3;

  /// <summary>What goods can do with a tile.</summary>
  [Flags]
  private enum Use { None = 0, Known = 1, Road = 2, Harbor = 4, OpenWater = 8, City = 16, Mycelium = 32, Soil = 64, Atoll = 128, Wet = 256 }

  private readonly IMatch _match;
  private readonly int _player;
  private readonly Func<uint, bool> _isExplored;
  private readonly bool _canCrossOcean;
  private readonly bool _walksOnAlgae;
  /// <summary>What each tile is good for, as soon as somebody has asked: every harbor looks at the same water as its neighbors.</summary>
  private readonly Use[] _uses;
  /// <summary>How many steps away each tile is on the way that is being looked for, or -1.</summary>
  private readonly int[] _distances;
  private readonly HashSet<uint> _cities = [];
  /// <summary>The ways that have been found so far; null when nobody is going to look at them.</summary>
  private readonly List<TradeRoute>? _routes;
  /// <summary>The ends of every way there, in both directions.</summary>
  private readonly HashSet<(TradeWay Way, Vector2I From, Vector2I To)> _joined = [];

  /// <summary>The cities that have a way to the capital, and the capital itself; none without a capital.</summary>
  public IReadOnlySet<uint> Cities => _cities;

  /// <summary>The ways that aren't roads. Two places have none to each other when there is a third one between them.</summary>
  public IReadOnlyList<TradeRoute> Routes { get; }

  private TradeNetwork(IMatch match, int player, bool isForDrawing) {
    (_match, _player, _isExplored) = (match, player, match.ExploredBy(player));
    if (isForDrawing) _routes = [];
    var tiles = match.Grid.Size * match.Grid.Size;
    (_uses, _distances) = (new Use[tiles], new int[tiles]);
    _canCrossOcean = match.Unlocks(player, TechIds.SAILING);
    _walksOnAlgae = match.TribeOf(player) == TribeType.Cymanti;
    var capital = match.CityIdsOf(player).Where(id => match.FindCity(id) is { Capital: true })
      .Select(match.FindCityPosition).FirstOrDefault();
    if (capital is { } heart) Follow(heart);
    Routes = _routes == null ? [] : WithoutStopovers(_routes);
  }

  public static TradeNetwork Of(IMatch match, int player) => new(match, player, isForDrawing: true);

  /// <summary>
  /// Only the cities. In a match with a few hundred harbors nearly all of the time goes into drawing the ways between them, and the
  /// rules ask after every step of everybody.
  /// </summary>
  public static IReadOnlySet<uint> CitiesOf(IMatch match, int player) => new TradeNetwork(match, player, isForDrawing: false).Cities;

  private void Follow(Vector2I capital) {
    var visited = new HashSet<Vector2I> { capital };
    var queue = new Queue<Vector2I>([capital]);
    while (queue.TryDequeue(out var at)) {
      if (_match.CityAt(at) is { } city && city.Owner == _player) _cities.Add((uint)_match.Grid[at].City);
      var next = _match.NeighborsOf(at)
        .Where(to => Is(to, Use.Road | Use.Harbor) && Is(at, Use.Road | Use.Harbor) &&
                     TroopMovement.FollowsBridges(_match.Grid[at], _match.Grid[to], to - at));
      if (Is(at, Use.Harbor)) next = next.Concat(Reach(at, TradeWay.Sea, SEA_REACH + 1, Use.Harbor, Use.OpenWater));
      if (Is(at, Use.Mycelium)) next = next.Concat(Reach(at, TradeWay.Roots, ROOT_REACH, Use.Mycelium | Use.City, Use.Soil));
      else if (Is(at, Use.Atoll)) next = next.Concat(Reach(at, TradeWay.Currents, CURRENT_REACH, Use.Atoll | Use.City, Use.Wet));
      else if (Is(at, Use.City)) {
        next = next.Concat(Reach(at, TradeWay.Roots, ROOT_REACH, Use.Mycelium, Use.Soil))
          .Concat(Reach(at, TradeWay.Currents, CURRENT_REACH, Use.Atoll, Use.Wet));
      }
      foreach (var to in next.ToList()) {
        if (visited.Add(to)) queue.Enqueue(to);
      }
    }
  }

  /// <summary>
  /// Finds every end that can be reached from a place in some steps, and writes down the straightest of the shortest ways
  /// there.
  /// </summary>
  private List<Vector2I> Reach(Vector2I from, TradeWay way, int steps, Use goal, Use passage) {
    var ends = new List<Vector2I>();
    Array.Fill(_distances, -1);
    ref int DistanceOf(Vector2I tile) => ref _distances[_match.Grid.GridPositionToIndex(tile)];
    DistanceOf(from) = 0;
    List<Vector2I> front = [from];
    for (var distance = 1; distance <= steps; distance++) {
      var farther = new List<Vector2I>();
      foreach (var at in front) {
        foreach (var next in _match.NeighborsOf(at)) {
          if (DistanceOf(next) >= 0) continue;
          if (Is(next, goal)) ends.Add(next);
          else if (Is(next, passage)) farther.Add(next);
          else continue;
          DistanceOf(next) = distance;
        }
      }
      front = farther;
    }

    if (_routes == null) return ends;
    foreach (var end in ends) {
      if (!_joined.Add((way, from, end))) continue;
      _joined.Add((way, end, from));
      var tiles = new List<Vector2I> { end };
      while (tiles[^1] != from) {
        var left = DistanceOf(tiles[^1]) - 1;
        tiles.Add(_match.NeighborsOf(tiles[^1])
          .Where(next => DistanceOf(next) == left && (left == 0 || !Is(next, goal)))
          .MinBy(next => Math.Abs(((end.X - from.X) * (next.Y - from.Y)) - ((end.Y - from.Y) * (next.X - from.X)))));
      }
      tiles.Reverse();
      _routes.Add(new TradeRoute(way, tiles));
    }
    return ends;
  }

  /// <summary>Leaves out the ways whose ends are both closer to some other place than to each other.</summary>
  private static List<TradeRoute> WithoutStopovers(List<TradeRoute> routes) {
    var lengths = new Dictionary<(TradeWay Way, Vector2I Place), Dictionary<Vector2I, int>>();
    foreach (var route in routes) {
      foreach (var (from, to) in new[] { (route.Start, route.End), (route.End, route.Start) }) {
        if (!lengths.TryGetValue((route.Way, from), out var others)) lengths[(route.Way, from)] = others = [];
        others[to] = route.Tiles.Count;
      }
    }
    return routes.FindAll(route => {
      var (here, there) = (lengths[(route.Way, route.Start)], lengths[(route.Way, route.End)]);
      foreach (var (place, length) in here) {
        if (length < route.Tiles.Count && there.TryGetValue(place, out var rest) && rest < route.Tiles.Count) return false;
      }
      return true;
    });
  }

  private bool Is(Vector2I position, Use use) {
    ref var uses = ref _uses[_match.Grid.GridPositionToIndex(position)];
    if (uses == Use.None) uses = Use.Known | UsesOf(position);
    return (uses & use) != 0;
  }

  /// <summary>Nothing at all, where goods may not be.</summary>
  private Use UsesOf(Vector2I position) {
    var tile = _match.Grid[position];
    if (!_isExplored(_match.Grid.GridPositionToIndex(position)) || (tile.Owner != 0 && !_match.AreFriends(_player, tile.Owner))) return Use.None;
    var (overlay, isWater) = (_match.GetOverlay(position), TroopMovement.IsWater(tile));
    var uses = Use.None;
    if (_match.CityAt(position) is { Owner: > 0 }) uses |= Use.City;
    if (TroopMovement.IsRoad(tile) || (_walksOnAlgae && overlay == TileOverlay.Algae)) uses |= Use.Road;
    if (Construction.IsPort(tile) || (isWater && tile.Building == (int)WaterTileBuilding.Outpost)) uses |= Use.Harbor;
    if (tile.Owner != 0 && Construction.IsMycelium(tile)) uses |= Use.Mycelium;
    if (tile.Owner != 0 && Construction.IsAtoll(tile)) uses |= Use.Atoll;
    // Wherever a ship could go: flooded land will do.
    if (tile.Kind == TileKind.Water || overlay == TileOverlay.Flooded || (tile.Kind == TileKind.Ocean && (_canCrossOcean || overlay == TileOverlay.Ice))) uses |= Use.OpenWater;
    // Currents go wherever there is water, deep or not, and through flooded land.
    if (isWater || overlay == TileOverlay.Flooded) uses |= Use.Wet;
    // Roots find their way below fields and forests, and through algae.
    if (tile.Kind is TileKind.Field or TileKind.Forest || overlay == TileOverlay.Algae) uses |= Use.Soil;
    return uses;
  }
}
