namespace OpenPolytopia.Common;

using OpenPolytopia.Common.Gameplay;

/// <summary>
/// Continents: pieces of land with the sea between them, about half and half. Everybody starts on one of their own as
/// long as there are enough, and some villages wait on islets out at sea. In Pangea there is only one, in the middle, and
/// everybody starts on its coast; in a water world there is none.
/// </summary>
public partial class TerrainGeneration {
  /// <summary>Land of an average continent, and the least that deserves the name.</summary>
  private const int CONTINENT_SIZE = 58;
  private const int MIN_CONTINENT_SIZE = 22;
  private const float SIZE_VARIETY = 0.15f;
  private const float LAND_VARIETY = 0.06f;
  /// <summary>Steps that spread the continents over the map: with too many, all maps would look alike.</summary>
  private const int SPREADING = 3;

  // What makes a tile emerge before another one: the noise, how close to the heart of the continent it is, how much land
  // is already around it. The edge of the map is no place for villages.
  private const float RUGGEDNESS = 1.5f;
  private const float COMPACTNESS = 0.05f;
  private const float EDGE_PENALTY = 0.25f;
  /// <summary>Pangea has the sea all around.</summary>
  private const float PANGEA_EDGE_PENALTY = 3f;
  private const int COAST_LAND = 5, COAST_WATER = 2;

  /// <summary>In a water world, tiles for every village out at sea, and the land around each.</summary>
  private const int CELLS_PER_ISLAND = 26;
  private const int MIN_ISLAND = 2, MAX_ISLAND = 4;
  private const int WATER_WORLD_HOME = 9;

  private const int CELLS_PER_ISLET = 100;
  private const int SMALLEST_SIZE_WITH_ISLETS = 14;
  private const int ISLET_NEIGHBORS = 3;
  private const int CAPITAL_ROOM = 2;
  private const int GOOD_CAPITAL_ROOM = 16;
  private const int CAPITAL_SLACK = 2;
  private const int SEA = -1;

  /// <summary>The continent of each tile.</summary>
  private int[] _continents = [];

  private int CountIslets() => grid.Size < SMALLEST_SIZE_WITH_ISLETS ? 0 : (int)(grid.Size * grid.Size) / CELLS_PER_ISLET;

  private float Vary(float share) => 1f + (((_rng.NextSingle() * 2f) - 1f) * share);

  private void RaiseContinents() {
    var cells = (int)(grid.Size * grid.Size);
    var land = (int)(cells * Math.Clamp(InitialLand, 0f, 1f) * Vary(LAND_VARIETY)) - (CountIslets() * 2);
    var wanted = Math.Max(players.Length, (int)MathF.Round(land / (float)CONTINENT_SIZE));
    var hearts = MapType == MapType.Pangea ? [((grid.Size - 1) * 0.5f, (grid.Size - 1) * 0.5f)]
      : SpreadHearts(Math.Clamp(wanted, 1, Math.Max(1, land / MIN_CONTINENT_SIZE)));
    var shares = hearts.Select(_ => Vary(SIZE_VARIETY)).ToArray();
    var quotas = shares.Select(share => Math.Max(1, (int)(land * share / shares.Sum()))).ToArray();

    Grow(hearts, quotas);
    FillHoles();
    for (var i = 0u; i < cells; i++) {
      var kind = _continents[i] == SEA ? TileKind.Ocean : TileKind.Field;
      grid.ModifyTile(i, (ref Tile tile) => tile.Kind = kind);
    }
  }

  /// <summary>Scatters the hearts of the continents, then pushes each one towards the middle of the room it has.</summary>
  private (float X, float Y)[] SpreadHearts(int count) {
    var size = (int)grid.Size;
    var hearts = Enumerable.Range(0, count).Select(_ => (X: _rng.NextSingle() * size, Y: _rng.NextSingle() * size)).ToArray();
    for (var step = 0; step < SPREADING; step++) {
      var sums = new (float X, float Y, int Tiles)[count];
      for (var y = 0; y < size; y++) {
        for (var x = 0; x < size; x++) {
          var closest = Enumerable.Range(0, count).MinBy(i => SquaredDistance(hearts[i], x, y));
          var (sumX, sumY, tiles) = sums[closest];
          sums[closest] = (sumX + x, sumY + y, tiles + 1);
        }
      }
      for (var i = 0; i < count; i++) {
        if (sums[i].Tiles > 0) hearts[i] = (sums[i].X / sums[i].Tiles, sums[i].Y / sums[i].Tiles);
      }
    }
    return hearts;
  }

  private static float SquaredDistance((float X, float Y) heart, int x, int y) =>
    ((heart.X - x) * (heart.X - x)) + ((heart.Y - y) * (heart.Y - y));

  /// <summary>
  /// Lets the continents emerge a tile at a time, all together, until each has its share. They never touch: there is
  /// always at least a tile of water in between.
  /// </summary>
  private void Grow((float X, float Y)[] hearts, int[] quotas) {
    var size = (int)grid.Size;
    var coasts = CreateNoiseLayer(Math.Max(3f, size / 3.2f));
    var coves = CreateNoiseLayer(Math.Max(5f, size / 1.8f));
    _continents = new int[size * size];
    Array.Fill(_continents, SEA);
    var tiles = new int[hearts.Length];
    var shores = hearts.Select(heart => new HashSet<uint> { grid.GridPositionToIndex((int)heart.X, (int)heart.Y) }).ToArray();

    float Score(int continent, uint index) {
      grid.IndexToGridPosition(index, out var x, out var y);
      var around = 0;
      ForEachInRadius(index, 1, next => around += _continents[next] == continent ? 1 : 0);
      var isEdge = x == 0 || y == 0 || x == size - 1 || y == size - 1;
      var radius = MathF.Sqrt(quotas[continent] / MathF.PI);
      return (RUGGEDNESS * ((coasts.Sample(x, y, size) * 0.7f) + (coves.Sample(x, y, size) * 0.3f))) -
             (MathF.Sqrt(SquaredDistance(hearts[continent], (int)x, (int)y)) / radius) + (COMPACTNESS * around) -
             (isEdge ? MapType == MapType.Pangea ? PANGEA_EDGE_PENALTY : EDGE_PENALTY : 0f);
    }

    bool IsFree(int continent, uint index) {
      var free = _continents[index] == SEA;
      ForEachInRadius(index, 1, next => free &= _continents[next] == SEA || _continents[next] == continent);
      return free;
    }

    while (true) {
      var next = -1;
      for (var i = 0; i < hearts.Length; i++) {
        shores[i].RemoveWhere(index => !IsFree(i, index));
        if (shores[i].Count > 0 && tiles[i] < quotas[i] &&
            (next < 0 || (float)tiles[i] / quotas[i] < (float)tiles[next] / quotas[next]))
          next = i;
      }
      if (next < 0) return;
      var emerging = shores[next].MaxBy(index => Score(next, index));
      _continents[emerging] = next;
      tiles[next]++;
      ForEachInRadius(emerging, 1, around => {
        // Only through the sides: land that touches at a corner is not land that one can walk on.
        if (IsBeside(emerging, around)) shores[next].Add(around);
      });
    }
  }

  private bool IsBeside(uint a, uint b) {
    grid.IndexToGridPosition(a, out var ax, out var ay);
    grid.IndexToGridPosition(b, out var bx, out var by);
    return ax == bx || ay == by;
  }

  /// <summary>Ponds of a single tile are the rivers' business, not the coasts'.</summary>
  private void FillHoles() {
    for (var i = 0u; i < _continents.Length; i++) {
      if (_continents[i] != SEA) continue;
      var (land, water) = (SEA, 0);
      ForEachInRadius(i, 1, next => {
        if (!IsBeside(i, next)) return;
        if (_continents[next] == SEA) water++;
        else land = _continents[next];
      });
      if (water == 0) _continents[i] = land;
    }
  }

  /// <summary>
  /// Gives every player a continent; they share one only when there are not enough. Everybody starts as far from the
  /// others as their continents allow, give or take a little so that maps are not all alike.
  /// </summary>
  private List<uint> PlanCapitalsOnContinents() {
    var spots = new Dictionary<int, List<uint>>();
    for (var i = 0u; i < _continents.Length; i++) {
      grid.IndexToGridPosition(i, out var x, out var y);
      if (_continents[i] == SEA || Math.Min(x, y) < CAPITAL_EDGE_MARGIN || Math.Max(x, y) >= grid.Size - CAPITAL_EDGE_MARGIN)
        continue;
      if (!spots.TryGetValue(_continents[i], out var list)) spots[_continents[i]] = list = [];
      list.Add(i);
    }
    if (spots.Count == 0) return [];
    foreach (var (continent, list) in spots.ToList()) spots[continent] = [.. MapType == MapType.Pangea ? CoastOf(list) : RoomiestOf(list)];

    var plans = Enumerable.Range(0, CAPITAL_PLANS).Select(_ => PlanOnce(ChooseHomes(spots))).ToList();
    var best = plans.Max(plan => plan.Nearest);
    // Too many players for the land there is: the usual way of placing them copes better.
    if (best <= VILLAGE_DISTANCE && players.Length > 1) return [];
    var good = plans.Where(plan => plan.Nearest >= best - Math.Min(CAPITAL_SLACK, best / 5)).ToList();
    return good[_rng.Next(good.Count)].Spots;
  }

  /// <summary>Deals the continents out, one each while they last; after that, the ones with more land for everybody.</summary>
  private List<List<uint>> ChooseHomes(Dictionary<int, List<uint>> spots) {
    var land = _continents.Where(continent => continent != SEA).CountBy(continent => continent).ToDictionary();
    var guests = spots.Keys.ToDictionary(continent => continent, _ => 0);
    var homes = new List<List<uint>>(players.Length);
    foreach (var _ in players) {
      var room = spots.Keys.ToDictionary(continent => continent, continent => land[continent] / (float)(guests[continent] + 1));
      var most = room.Values.Max();
      var roomy = room.Keys.Where(continent => room[continent] >= most * (1f - (2f * SIZE_VARIETY))).ToList();
      var home = roomy[_rng.Next(roomy.Count)];
      guests[home]++;
      homes.Insert(_rng.Next(homes.Count + 1), spots[home]);
    }
    return homes;
  }

  private (List<uint> Spots, int Nearest) PlanOnce(List<List<uint>> homes) {
    var plan = homes.Select(home => home[_rng.Next(home.Count)]).ToList();
    for (var round = 0; round < 2; round++) {
      for (var i = 0; i < plan.Count && plan.Count > 1; i++) {
        var others = plan.Where((_, player) => player != i).ToList();
        var distances = homes[i].Select(spot => others.Min(other => Distance(spot, other))).ToList();
        var farthest = distances.Max();
        var far = homes[i].Where((_, spot) => distances[spot] >= farthest - 1).ToList();
        plan[i] = far[_rng.Next(far.Count)];
      }
    }
    return (plan, plan.SelectMany((a, i) => plan.Skip(i + 1).Select(b => Distance(a, b))).DefaultIfEmpty(int.MaxValue).Min());
  }

  /// <summary>Whether a tile can become land without joining the continent of a capital to another one.</summary>
  private bool KeepsContinentsApart(uint capital, uint tile) {
    if (_continents.Length == 0) return true;
    var isApart = _continents[tile] == SEA || _continents[tile] == _continents[capital];
    ForEachInRadius(tile, 1, next => isApart &= _continents[next] == SEA || _continents[next] == _continents[capital]);
    return isApart;
  }

  /// <summary>The spots by the sea that still have some land around them, or all of them when there is none.</summary>
  private List<uint> CoastOf(List<uint> spots) {
    var coast = spots.Where(spot => {
      var land = CountLandInRadius(spot, 1);
      return land >= COAST_LAND && 9 - land >= COAST_WATER;
    }).ToList();
    return coast.Count >= players.Length ? coast : spots;
  }

  /// <summary>The spots with land all around them, or the best ones when there is none.</summary>
  private IEnumerable<uint> RoomiestOf(List<uint> spots) {
    int Room(uint spot) => Math.Min(GOOD_CAPITAL_LAND, CountLandInRadius(spot, 1)) * 100 +
                           Math.Min(GOOD_CAPITAL_ROOM, CountLandInRadius(spot, CAPITAL_ROOM));
    var best = spots.Max(Room);
    return spots.Where(spot => Room(spot) == best);
  }

  /// <summary>Puts some villages out at sea, each with a strip of land that leads nowhere.</summary>
  private async Task RaiseIsletsAsync() {
    for (var left = CountIslets(); left > 0; left--) {
      var spots = new List<uint>();
      for (var i = 0u; i < grid.Size * grid.Size; i++) {
        grid.IndexToGridPosition(i, out var x, out var y);
        if (_zoneMap[i] == ZONE_FREE && x > 0 && y > 0 && x < grid.Size - 1 && y < grid.Size - 1 &&
            CountLandInRadius(i, 1) == 0)
          spots.Add(i);
      }
      if (spots.Count == 0 || _citiesCount >= CityManager.MAX_CITIES) return;

      var village = spots[_rng.Next(spots.Count)];
      await PlaceVillageAsync(village);
      var beaches = new List<uint>();
      ForEachInRadius(village, 1, beaches.Add);
      for (var tries = _rng.Next(1, ISLET_NEIGHBORS + 1); tries > 0; tries--) {
        var beach = beaches[_rng.Next(beaches.Count)];
        var isAlone = true;
        ForEachInRadius(beach, 1, next => isAlone &= !IsLand(grid[next].Kind) || Distance(next, village) <= 1);
        if (isAlone) Raise(beach);
      }
    }
  }

  /// <summary>
  /// A water world: villages out at sea, each on an island of its own that is small and has no regular shape. They keep a
  /// distance from each other, and only stop when there is no room or there are enough.
  /// </summary>
  private async Task ScatterIslandsAsync() {
    for (var left = (int)(grid.Size * grid.Size) / CELLS_PER_ISLAND; left > 0 && _citiesCount < CityManager.MAX_CITIES; left--) {
      var spots = new List<uint>();
      for (var i = 0u; i < grid.Size * grid.Size; i++) {
        grid.IndexToGridPosition(i, out var x, out var y);
        if (_zoneMap[i] == ZONE_FREE && x > 0 && y > 0 && x < grid.Size - 1 && y < grid.Size - 1 && CountLandInRadius(i, 1) == 0) spots.Add(i);
      }
      if (spots.Count == 0) return;
      var village = spots[_rng.Next(spots.Count)];
      await PlaceVillageAsync(village);
      var island = new List<uint> { village };
      for (var tiles = _rng.Next(MIN_ISLAND, MAX_ISLAND + 1); island.Count < tiles;) {
        var shore = new List<uint>();
        foreach (var tile in island)
          ForEachInRadius(tile, 1, next => {
            if (IsBeside(tile, next) && Distance(next, village) <= 2 && !island.Contains(next) && IsLonely(next, island)) shore.Add(next);
          });
        if (shore.Count == 0) break;
        // Tiles with more neighbors are there more than once: islands come out round rather than long.
        var emerging = shore[_rng.Next(shore.Count)];
        Raise(emerging);
        island.Add(emerging);
      }
    }
  }

  /// <summary>Whether a tile of the sea only touches the land of its own island.</summary>
  private bool IsLonely(uint tile, List<uint> island) {
    var isLonely = !IsLand(grid[tile].Kind) && grid[tile].Owner == 0;
    ForEachInRadius(tile, 1, next => isLonely &= !IsLand(grid[next].Kind) || island.Contains(next));
    return isLonely;
  }
}
