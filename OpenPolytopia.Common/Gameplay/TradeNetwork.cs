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

  private readonly IMatch _match;
  private readonly int _player;
  private readonly Func<uint, bool> _isExplored;
  private readonly bool _canCrossOcean;
  private readonly bool _walksOnAlgae;
  private readonly HashSet<uint> _cities = [];
  private readonly List<TradeRoute> _routes = [];

  /// <summary>The cities that have a way to the capital, and the capital itself; none without a capital.</summary>
  public IReadOnlySet<uint> Cities => _cities;

  /// <summary>The ways that aren't roads. Two places have none to each other when there is a third one between them.</summary>
  public IReadOnlyList<TradeRoute> Routes { get; }

  private TradeNetwork(IMatch match, int player) {
    (_match, _player, _isExplored) = (match, player, match.ExploredBy(player));
    _canCrossOcean = match.Unlocks(player, TechIds.SAILING);
    _walksOnAlgae = match.TribeOf(player) == TribeType.Cymanti;
    var capital = match.CityIdsOf(player).Where(id => match.FindCity(id) is { Capital: true })
      .Select(match.FindCityPosition).FirstOrDefault();
    if (capital is { } heart) Follow(heart);
    Routes = [.. _routes.Where(route => !HasStopover(route))];
  }

  public static TradeNetwork Of(IMatch match, int player) => new(match, player);

  private void Follow(Vector2I capital) {
    var visited = new HashSet<Vector2I> { capital };
    var queue = new Queue<Vector2I>([capital]);
    while (queue.TryDequeue(out var at)) {
      if (_match.CityAt(at) is { } city && city.Owner == _player) _cities.Add((uint)_match.Grid[at].City);
      var next = _match.NeighborsOf(at)
        .Where(to => (IsRoad(to) || IsHarbor(to)) && (IsRoad(at) || IsHarbor(at)) &&
                     TroopMovement.FollowsBridges(_match.Grid[at], _match.Grid[to], to - at));
      if (IsHarbor(at)) next = next.Concat(Reach(at, TradeWay.Sea, SEA_REACH + 1, IsHarbor, IsOpenWater));
      if (IsMycelium(at)) next = next.Concat(Reach(at, TradeWay.Roots, ROOT_REACH, to => IsMycelium(to) || IsCity(to), IsSoil));
      else if (IsAtoll(at)) next = next.Concat(Reach(at, TradeWay.Currents, CURRENT_REACH, to => IsAtoll(to) || IsCity(to), IsWet));
      else if (IsCity(at)) {
        next = next.Concat(Reach(at, TradeWay.Roots, ROOT_REACH, IsMycelium, IsSoil))
          .Concat(Reach(at, TradeWay.Currents, CURRENT_REACH, IsAtoll, IsWet));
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
  private List<Vector2I> Reach(Vector2I from, TradeWay way, int steps, Func<Vector2I, bool> isEnd,
    Func<Vector2I, bool> isPassable) {
    var ends = new List<Vector2I>();
    var distances = new Dictionary<Vector2I, int> { [from] = 0 };
    List<Vector2I> front = [from];
    for (var distance = 1; distance <= steps; distance++) {
      var farther = new List<Vector2I>();
      foreach (var next in front.SelectMany(at => _match.NeighborsOf(at))) {
        if (distances.ContainsKey(next)) continue;
        if (isEnd(next)) ends.Add(next);
        else if (isPassable(next)) farther.Add(next);
        else continue;
        distances[next] = distance;
      }
      front = farther;
    }

    foreach (var end in ends) {
      if (_routes.Exists(route => route.Way == way && route.Joins(from, end))) continue;
      var tiles = new List<Vector2I> { end };
      while (tiles[^1] != from) {
        var left = distances[tiles[^1]] - 1;
        tiles.Add(_match.NeighborsOf(tiles[^1])
          .Where(next => distances.TryGetValue(next, out var distance) && distance == left && !ends.Contains(next))
          .MinBy(next => Math.Abs(((end.X - from.X) * (next.Y - from.Y)) - ((end.Y - from.Y) * (next.X - from.X)))));
      }
      tiles.Reverse();
      _routes.Add(new TradeRoute(way, tiles));
    }
    return ends;
  }

  /// <summary>Whether both ends of a route are closer to some other place than to each other.</summary>
  private bool HasStopover(TradeRoute route) => _routes.Exists(first =>
    first.Way == route.Way && first.Tiles.Count < route.Tiles.Count && first.Start != first.End &&
    (first.Start == route.Start || first.End == route.Start) &&
    _routes.Exists(second => second.Way == route.Way && second.Tiles.Count < route.Tiles.Count &&
                             second.Joins(first.Start == route.Start ? first.End : first.Start, route.End)));

  /// <summary>Whether goods may be on a tile at all.</summary>
  private bool IsOpen(Vector2I position) =>
    _isExplored(_match.Grid.GridPositionToIndex(position)) &&
    (_match.Grid[position].Owner == 0 || _match.AreFriends(_player, _match.Grid[position].Owner));

  private bool IsCity(Vector2I position) => _match.CityAt(position) is { Owner: > 0 } && IsOpen(position);

  private bool IsAlgae(Vector2I position) => _match.GetOverlay(position) == TileOverlay.Algae;

  private bool IsRoad(Vector2I position) =>
    (TroopMovement.IsRoad(_match.Grid[position]) || (_walksOnAlgae && IsAlgae(position))) && IsOpen(position);

  private bool IsHarbor(Vector2I position) {
    var tile = _match.Grid[position];
    return (Construction.IsPort(tile) || (TroopMovement.IsWater(tile) && tile.Building == (int)WaterTileBuilding.Outpost)) && IsOpen(position);
  }

  /// <summary>Wherever a ship could go: flooded land will do.</summary>
  private bool IsOpenWater(Vector2I position) => IsOpen(position) && _match.Grid[position].Kind switch {
    TileKind.Water => true,
    TileKind.Ocean => _canCrossOcean || _match.GetOverlay(position) == TileOverlay.Ice,
    _ => _match.GetOverlay(position) == TileOverlay.Flooded,
  };

  private bool IsMycelium(Vector2I position) =>
    Construction.IsMycelium(_match.Grid[position]) && _match.Grid[position].Owner != 0 && IsOpen(position);

  private bool IsAtoll(Vector2I position) =>
    Construction.IsAtoll(_match.Grid[position]) && _match.Grid[position].Owner != 0 && IsOpen(position);

  /// <summary>Currents go wherever there is water, deep or not, and through flooded land.</summary>
  private bool IsWet(Vector2I position) =>
    (TroopMovement.IsWater(_match.Grid[position]) || _match.GetOverlay(position) == TileOverlay.Flooded) && IsOpen(position);

  /// <summary>Roots find their way below fields and forests, and through algae.</summary>
  private bool IsSoil(Vector2I position) =>
    (_match.Grid[position].Kind is TileKind.Field or TileKind.Forest || IsAlgae(position)) && IsOpen(position);
}
