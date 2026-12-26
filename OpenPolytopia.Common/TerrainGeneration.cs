namespace OpenPolytopia.Common;

using System.Runtime.CompilerServices;
using OpenPolytopia.Common.Gameplay;

/// <summary>Polytopia map generator: land, capitals, terrain/biomes, villages, resources, and ruins.</summary>
public partial class TerrainGeneration(
  Grid grid,
  CityManager cityManager,
  TribeManager tribeManager,
  IPlayer[] players,
  int? seed = null) {
  private const float BASE_FOREST_RATE = 0.38f;
  private const float BASE_MOUNTAIN_RATE = 0.14f;
  private const float BASE_FIELD_RATE = 1f - BASE_FOREST_RATE - BASE_MOUNTAIN_RATE;
  // Resources are a share of all the land next to a city, but every one is drawn only where it can be: 19% of the land
  // has animals, which is half of the forests.
  private const float BASE_FRUIT_RATE = 0.18f / BASE_FIELD_RATE;
  private const float BASE_CROP_RATE = 0.18f / BASE_FIELD_RATE;
  private const float BASE_ANIMAL_RATE = 0.19f / BASE_FOREST_RATE;
  private const float BASE_MINERAL_RATE = 0.11f / BASE_MOUNTAIN_RATE;
  private const float BASE_FISH_RATE = 0.5f;
  private const float BORDER_EXPANSION_RATE = 1f / 3f;
  private const float MAX_FIELD_RATE = 0.9f;

  private const int CAPITAL_EDGE_MARGIN = 2;
  private const int CAPITAL_PLANS = 24;
  private const float CAPITAL_SPREAD = 0.75f;
  private const int CAPITAL_ISLAND_RADIUS = 2;
  private const int MIN_CAPITAL_ISLAND = 14;
  private const int GOOD_CAPITAL_LAND = 7;
  private const int MIN_CAPITAL_LAND_TILES = 5;
  private const int MAX_CAPITAL_MOUNTAINS = 2;
  private const int MIN_CAPITAL_RESOURCES = 2;
  private const int RUINS_DIVISOR = 40;
  /// <summary>How much of the open sea around cities and villages has kelp, when Aquarion play.</summary>
  private const float KELP_RATE = 0.6f;
  private const int STARFISH_DIVISOR = 25;
  private const int STARFISH_SPACING = 2;
  private const int VILLAGE_DISTANCE = 3;
  private const int MIN_VILLAGE_ROOM = 3;
  private const float VILLAGE_LAND_RATE = 0.6f;
  private const int SUBURBS = 2;
  private const int SUBURB_DISTANCE = 4;
  private const int MAX_CITIES = 255;
  private const int MAX_PLAYERS = 16;

  private const byte ZONE_FREE = 0;
  private const byte ZONE_BORDER = 1;
  private const byte ZONE_TERRITORY = 2;
  private const byte ZONE_CITY = 3;

  private readonly Random _rng = seed == null ? new Random() : new Random(seed.Value);
  private readonly byte[] _zoneMap = new byte[grid.Size * grid.Size];
  private readonly List<uint> _capitals = new(players.Length);

  private int _citiesCount;
  private bool _generated;

  public float InitialLand { get; init; } = 0.5f;
  public int Smoothing { get; init; } = 3;
  public int Relief { get; init; } = 4;
  public float WaterRate { get; init; } = 0.02f;
  public MapType MapType { get; init; } = MapType.Continents;
  /// <summary>Whether there is something to discover: then there is a lighthouse in every corner.</summary>
  public bool Lighthouses { get; init; } = true;
  /// <summary>How many times as many ruins as usual there are.</summary>
  public int Treasures { get; init; } = 1;

  /// <summary>Maps where the land comes in large pieces with the sea around them, and some villages are out there.</summary>
  private bool HasContinents => MapType is MapType.Continents or MapType.Pangea;

  private (float InitialLand, float WaterRate, float ContinentalBias, int Smoothing) EffectiveMapParameters() =>
    MapType switch {
      MapType.Dryland => (0.90f, 0.01f, 0.14f, Smoothing),
      MapType.Lakes => (0.72f, 0.08f, 0.16f, Smoothing),
      MapType.Archipelago => (0.38f, 0.06f, 0.06f, Math.Min(Smoothing, 1)),
      // There is only the land that people stand on.
      MapType.WaterWorld => (0f, 0f, 0f, 0),
      // Continents have the sea around them, and few ponds inside.
      _ => (InitialLand, WaterRate, 0f, 0),
    };

  public async Task GenerateMapAsync() {
    if (_generated)
      throw new InvalidOperationException(
        "the map has already been generated; create a new TerrainGeneration to generate another map");
    if (players.Length is 0 or > MAX_PLAYERS)
      throw new InvalidOperationException(
        $"invalid number of players: {players.Length}; must be between 1 and {MAX_PLAYERS}");

    var seenIds = 0;
    foreach (var player in players) {
      if (player.Id is < 1 or > MAX_PLAYERS)
        throw new InvalidOperationException($"invalid player id: {player.Id}; must be between 1 and {MAX_PLAYERS}");
      if ((seenIds & (1 << player.Id)) != 0)
        throw new InvalidOperationException($"duplicate player id: {player.Id}");
      seenIds |= 1 << player.Id;
      if (!Enum.IsDefined(player.Tribe))
        throw new InvalidOperationException($"invalid tribe: {player.Tribe}");
    }

    _generated = true;
    if (HasContinents) RaiseContinents();
    else await GenerateLandAsync();
    if (MapType == MapType.WaterWorld) (_continents = new int[grid.Size * grid.Size]).AsSpan().Fill(SEA);
    await GenerateInitialCitiesAsync();
    if (HasContinents) await RaiseIsletsAsync();
    if (MapType == MapType.WaterWorld) await ScatterIslandsAsync();
    await GenerateTerrainAsync();
    PlaceLighthouses();
    await GenerateCitiesAsync();
    await GenerateResourcesAsync();
    await GenerateRuinsAsync();
    await GenerateStarfishAsync();
    GrowKelp();
  }

  private async Task GenerateLandAsync() {
    var size = (int)grid.Size;
    var cells = size * size;
    for (var i = 0u; i < cells; i++) grid.ModifyTile(i, (ref Tile tile) => tile.Kind = TileKind.Ocean);

    var (effectiveInitialLand, _, continentalBiasScale, effectiveSmoothing) = EffectiveMapParameters();
    var target = (int)(cells * Math.Clamp(effectiveInitialLand, 0f, 1f));
    if (target <= 0) return;
    if (target >= cells) {
      for (var i = 0u; i < cells; i++) grid.ModifyTile(i, (ref Tile tile) => tile.Kind = TileKind.Field);
      return;
    }

    var macro = CreateNoiseLayer(Math.Max(2.2f, size / 3.5f));
    var mid = CreateNoiseLayer(Math.Max(3.5f, size / 6f));
    var detail = CreateNoiseLayer(Math.Max(5f, size / 10f));

    var elevation = new float[cells];
    var order = new int[cells];
    var half = Math.Max(0.5f, (size - 1) * 0.5f);

    for (var y = 0; y < size; y++) {
      for (var x = 0; x < size; x++) {
        var idx = (y * size) + x;
        var noise = (macro.Sample(x, y, size) * 0.58f) +
                    (mid.Sample(x, y, size) * 0.29f) +
                    (detail.Sample(x, y, size) * 0.13f);
        var dx = (x - half) / half;
        var dy = (y - half) / half;
        var radial = MathF.Sqrt((dx * dx) + (dy * dy));
        var continentalBias = (1f - Math.Clamp(radial, 0f, 1.35f)) * continentalBiasScale;
        elevation[idx] = noise + continentalBias;
        order[idx] = idx;
      }
    }

    Array.Sort(order, (a, b) => elevation[b].CompareTo(elevation[a]));
    for (var k = 0; k < target; k++) {
      var index = (uint)order[k];
      grid.ModifyTile(index, (ref Tile tile) => tile.Kind = TileKind.Field);
    }

    var relief = Math.Clamp(Relief, 0, 8);
    var erodeMax = Math.Clamp(relief - 2, 1, 4);
    var fillMin = Math.Clamp(10 - relief, 5, 7);
    var snapshot = new TileKind[cells];

    for (var pass = 0; pass < effectiveSmoothing; pass++) {
      await Task.Yield();
      var landTotal = 0;
      for (var i = 0u; i < cells; i++) {
        snapshot[i] = grid[i].Kind;
        if (snapshot[i] == TileKind.Field) landTotal++;
      }

      var nextLandTotal = landTotal;
      var changes = 0;
      for (var y = 0; y < size; y++) {
        for (var x = 0; x < size; x++) {
          var landNeighbors = 0;
          for (var dy = -1; dy <= 1; dy++) {
            for (var dx = -1; dx <= 1; dx++) {
              if (dx == 0 && dy == 0) continue;
              int nx = x + dx, ny = y + dy;
              if (nx >= 0 && ny >= 0 && nx < size && ny < size && snapshot[(ny * size) + nx] == TileKind.Field)
                landNeighbors++;
            }
          }

          var idx = (y * size) + x;
          var current = snapshot[idx];
          var next = current;
          if (current == TileKind.Ocean && landNeighbors >= fillMin) next = TileKind.Field;
          else if (current == TileKind.Field && landNeighbors <= erodeMax) next = TileKind.Ocean;

          if (next == current) continue;
          if (next == TileKind.Ocean && nextLandTotal <= 1) continue;
          if (next == TileKind.Field && nextLandTotal >= cells - 1) continue;

          nextLandTotal += next == TileKind.Field ? 1 : -1;
          changes++;
          var index = grid.GridPositionToIndex(x, y);
          var tile = grid[index];
          tile.Kind = next;
          grid[index] = tile;
        }
      }

      if (changes == 0) break;
    }
  }

  private async Task GenerateInitialCitiesAsync() {
    var components = ComputeLandComponents(out var largestComponent, out var componentSizes);
    var minPreferredComponentSize = Math.Max(9, (int)(grid.Size * grid.Size) / (Math.Max(1, players.Length) * 4));

    var plan = HasContinents ? PlanCapitalsOnContinents() : [];
    if (plan.Count == 0) plan = PlanCapitals(components, largestComponent, componentSizes, minPreferredComponentSize);

    foreach (var player in players) {
      await Task.Yield();
      var index = plan.Count > _capitals.Count && IsFreeForCapital(plan[_capitals.Count])
        ? plan[_capitals.Count]
        : FarFrom(CollectCapitalCandidates(components, largestComponent, componentSizes, minPreferredComponentSize), _capitals);
      _capitals.Add(index);
      _citiesCount++;
      // In a water world everybody has an island of their own.
      if (MapType == MapType.WaterWorld) _continents[index] = _capitals.Count;

      var cityId = cityManager.RegisterCity(index);
      grid.ModifyTile(index, (ref Tile tile) => {
        tile.Owner = player.Id;
        tile.Kind = TileKind.Village;
        tile.Modifier = (int)VillageTileModifier.City;
        tile.Biome = player.Tribe;
      });
      cityManager.ModifyCity(cityId, (ref CityData city) => {
        city.Capital = true;
        city.Owner = player.Id;
        city.Level = 1;
      });

      EnsureCapitalLand(index);

      ForEachInRadius(index, 1, neighbor => grid.ModifyTile(neighbor, (ref Tile tile) => {
        if (tile.Owner != 0 || tile.Kind == TileKind.Village) return;
        tile.Owner = player.Id;
        tile.City = (int)cityId;
      }));
      MarkCityZone(index);
    }

    foreach (var capital in _capitals) {
      GrowIsland(capital);
      LeaveRoomForVillage(capital);
    }
  }

  /// <summary>
  /// Chooses where everybody starts, all together: as far from each other as the land allows, give or take a tile so
  /// that maps are not all alike. One at a time, whoever comes second would be close to a first one who got the middle
  /// of the map. Where the main land is too small for all of them, some start on an island of their own.
  /// </summary>
  private List<uint> PlanCapitals(int[] components, int largestComponent, List<int> componentSizes, int minPreferredComponentSize) {
    if (players.Length < 2) return [];
    var everywhere = new List<uint>();
    for (var i = 0u; i < grid.Size * grid.Size; i++) {
      grid.IndexToGridPosition(i, out var x, out var y);
      if (Math.Min(x, y) >= CAPITAL_EDGE_MARGIN && Math.Max(x, y) < grid.Size - CAPITAL_EDGE_MARGIN) everywhere.Add(i);
    }
    var land = everywhere.Where(i => grid[i].Kind == TileKind.Field).ToList();
    var mainland = land.Where(i => components[i] == largestComponent || componentSizes[components[i]] >= minPreferredComponentSize).ToList();

    // The distance between the corners of a regular grid with room for everybody.
    var corners = (int)Math.Ceiling(Math.Sqrt(players.Length));
    var wanted = (grid.Size - 1 - (2 * CAPITAL_EDGE_MARGIN)) / Math.Max(1, corners - 1) * CAPITAL_SPREAD;
    (List<uint> Spots, int Nearest) plan = ([], 0);
    foreach (var candidates in (List<uint>[])[mainland, land, everywhere]) {
      if (plan.Nearest >= wanted) break;
      if (BestPlan(candidates) is var other && other.Nearest > plan.Nearest) plan = other;
    }
    return plan.Spots;
  }

  private (List<uint> Spots, int Nearest) BestPlan(List<uint> candidates) {
    if (candidates.Count < players.Length) return ([], 0);
    var plans = new List<(List<uint> Spots, int Nearest)>();
    for (var attempt = 0; attempt < CAPITAL_PLANS; attempt++) {
      var spots = new List<uint> { candidates[_rng.Next(candidates.Count)] };
      while (spots.Count < players.Length) spots.Add(FarFrom(candidates, spots));
      // Now that there is somebody to stay away from, everybody has another chance: the first one was only a guess.
      for (var i = 0; i < spots.Count * 2; i++) {
        spots.RemoveAt(0);
        spots.Add(FarFrom(candidates, spots));
      }
      plans.Add((spots, spots.Min(a => spots.Where(b => b != a).Select(b => Distance(a, b)).DefaultIfEmpty(0).Min())));
    }
    var best = plans.Max(p => p.Nearest);
    var good = plans.Where(p => p.Nearest >= best - 1).ToList();
    return good[_rng.Next(good.Count)];
  }

  /// <summary>A spot about as far as possible from the ones already taken, on good land if there is a choice.</summary>
  private uint FarFrom(List<uint> candidates, List<uint> taken) {
    var distances = new int[candidates.Count];
    var farthest = 0;
    for (var i = 0; i < candidates.Count; i++) {
      var nearest = int.MaxValue;
      foreach (var spot in taken) nearest = Math.Min(nearest, Distance(candidates[i], spot));
      distances[i] = nearest;
      farthest = Math.Max(farthest, nearest);
    }
    var far = Enumerable.Range(0, candidates.Count).Where(i => distances[i] >= farthest - 1 && distances[i] > 0).Select(i => candidates[i]).ToList();
    if (far.Count == 0) far = candidates;
    var land = far.Max(spot => Math.Min(GOOD_CAPITAL_LAND, CountLandInRadius(spot, 1)));
    var best = far.Where(spot => Math.Min(GOOD_CAPITAL_LAND, CountLandInRadius(spot, 1)) == land).ToList();
    return best[_rng.Next(best.Count)];
  }

  private bool IsFreeForCapital(uint index) =>
    grid[index].Kind != TileKind.Village && grid[index].Owner == 0 && _zoneMap[index] == ZONE_FREE;

  /// <summary>Makes sure that there is something to live on around a capital, even in the middle of the sea.</summary>
  private void GrowIsland(uint capital) {
    var land = LandAround(capital);
    var least = MapType == MapType.WaterWorld ? WATER_WORLD_HOME : MIN_CAPITAL_ISLAND;
    while (land.Count < least) {
      // The closest tiles first, or the island would have holes.
      var shore = new List<uint>();
      ForEachInRadius(capital, CAPITAL_ISLAND_RADIUS, tile => {
        var touches = false;
        ForEachInRadius(tile, 1, next => touches |= land.Contains(next));
        if (touches && !land.Contains(tile) && IsOpenTo(capital, tile)) shore.Add(tile);
      });
      if (shore.Count == 0) return;
      var nearest = shore.Min(tile => Distance(tile, capital));
      var ring = shore.Where(tile => Distance(tile, capital) == nearest).ToList();
      Raise(ring[_rng.Next(ring.Count)], capital);
      land = LandAround(capital);
    }
  }

  /// <summary>Makes sure that the first village can be reached on foot, with a strip of land where there is only sea.</summary>
  private void LeaveRoomForVillage(uint capital) {
    // Some of these may become mountains later: one is not enough.
    var room = LandAround(capital).Count(tile => Distance(tile, capital) <= SUBURB_DISTANCE && IsRoomForVillage(tile));
    if (room >= MIN_VILLAGE_ROOM) return;
    var sites = new List<uint>();
    ForEachInRadius(capital, VILLAGE_DISTANCE, tile => {
      if (Distance(tile, capital) == VILLAGE_DISTANCE && IsRoomForVillage(tile) && IsOpenTo(capital, tile)) sites.Add(tile);
    });
    if (sites.Count == 0) return;

    var site = sites[_rng.Next(sites.Count)];
    grid.IndexToGridPosition(capital, out var fromX, out var fromY);
    grid.IndexToGridPosition(site, out var toX, out var toY);
    for (var step = 1; step <= VILLAGE_DISTANCE; step++) {
      var x = (int)fromX + (int)Math.Round(((int)toX - (int)fromX) * step / (float)VILLAGE_DISTANCE);
      var y = (int)fromY + (int)Math.Round(((int)toY - (int)fromY) * step / (float)VILLAGE_DISTANCE);
      var tile = grid.GridPositionToIndex(x, y);
      if (IsOpenTo(capital, tile)) Raise(tile, capital);
    }
    ForEachInRadius(site, 1, tile => {
      if (IsOpenTo(capital, tile) && _rng.NextSingle() < VILLAGE_LAND_RATE) Raise(tile, capital);
    });
  }

  private bool IsOpenTo(uint capital, uint tile) =>
    grid[tile].Kind != TileKind.Village && (grid[tile].Owner == 0 || grid[tile].Owner == grid[capital].Owner) &&
    KeepsContinentsApart(capital, tile);

  /// <summary>Turns sea into land, for the island of a capital if there is one.</summary>
  private void Raise(uint index, uint? capital = null) {
    if (IsLand(grid[index].Kind)) return;
    grid.ModifyTile(index, (ref Tile tile) => tile.Kind = TileKind.Field);
    if (capital is { } home && _continents.Length > 0) _continents[index] = _continents[home];
  }

  /// <summary>All the land that can be reached on foot from a tile, itself included.</summary>
  private HashSet<uint> LandAround(uint start) {
    HashSet<uint> land = [start];
    var pending = new Queue<uint>();
    pending.Enqueue(start);
    while (pending.TryDequeue(out var tile)) {
      ForEachInRadius(tile, 1, next => {
        if (IsLand(grid[next].Kind) && land.Add(next)) pending.Enqueue(next);
      });
    }
    return land;
  }

  private void EnsureCapitalLand(uint capitalIndex) {
    var landCount = 1; // The capital village itself is land.
    var oceanNeighbors = new List<uint>(8);
    ForEachInRadius(capitalIndex, 1, neighbor => {
      if (IsLand(grid[neighbor].Kind)) landCount++;
      else if (grid[neighbor].Kind == TileKind.Ocean && grid[neighbor].Owner == 0) oceanNeighbors.Add(neighbor);
    });

    while (landCount < MIN_CAPITAL_LAND_TILES && oceanNeighbors.Count > 0) {
      var pick = _rng.Next(oceanNeighbors.Count);
      var neighbor = oceanNeighbors[pick];
      oceanNeighbors.RemoveAt(pick);
      Raise(neighbor, capitalIndex);
      landCount++;
    }
  }

  private int[] ComputeLandComponents(out int largestComponent, out List<int> componentSizes) {
    var size = (int)grid.Size;
    var cells = size * size;
    var component = new int[cells];
    Array.Fill(component, -1);
    componentSizes = [];
    largestComponent = -1;
    var largestSize = 0;
    var queue = new Queue<int>();

    for (var start = 0; start < cells; start++) {
      if (component[start] != -1 || grid[(uint)start].Kind != TileKind.Field) continue;

      var id = componentSizes.Count;
      var count = 0;
      component[start] = id;
      queue.Enqueue(start);

      while (queue.Count > 0) {
        var cur = queue.Dequeue();
        count++;
        var cx = cur % size;
        var cy = cur / size;
        if (cx > 0) TryEnqueue(cur - 1);
        if (cx < size - 1) TryEnqueue(cur + 1);
        if (cy > 0) TryEnqueue(cur - size);
        if (cy < size - 1) TryEnqueue(cur + size);
      }

      componentSizes.Add(count);
      if (count > largestSize) {
        largestSize = count;
        largestComponent = id;
      }

      void TryEnqueue(int next) {
        if (component[next] != -1 || grid[(uint)next].Kind != TileKind.Field) return;
        component[next] = id;
        queue.Enqueue(next);
      }
    }

    return component;
  }

  private List<uint> CollectCapitalCandidates(
    int[] components,
    int largestComponent,
    List<int> componentSizes,
    int minPreferredComponentSize) {
    var cells = grid.Size * grid.Size;
    var candidates = new List<uint>();

    if (largestComponent >= 0) {
      for (var i = 0u; i < cells; i++) {
        grid.IndexToGridPosition(i, out var x, out var y);
        var comp = components[i];
        if (comp >= 0 && (comp == largestComponent || componentSizes[comp] >= minPreferredComponentSize) &&
            grid[i].Kind == TileKind.Field && grid[i].Owner == 0 && _zoneMap[i] == ZONE_FREE &&
            x >= CAPITAL_EDGE_MARGIN && y >= CAPITAL_EDGE_MARGIN &&
            x < grid.Size - CAPITAL_EDGE_MARGIN && y < grid.Size - CAPITAL_EDGE_MARGIN) {
          candidates.Add(i);
        }
      }
      if (candidates.Count > 0) return candidates;
    }

    (int margin, byte maxZone)[] tiers = [(CAPITAL_EDGE_MARGIN, ZONE_FREE), (1, ZONE_FREE), (0, ZONE_BORDER)];
    foreach (var (margin, maxZone) in tiers) {
      for (var i = 0u; i < cells; i++) {
        grid.IndexToGridPosition(i, out var x, out var y);
        if (grid[i].Kind == TileKind.Field && grid[i].Owner == 0 && _zoneMap[i] <= maxZone && !IsCorner(i) &&
            x >= margin && y >= margin && x < grid.Size - margin && y < grid.Size - margin) {
          candidates.Add(i);
        }
      }
      if (candidates.Count > 0) return candidates;
    }

    // However crowded it is, rather somebody close by than a corner: that belongs to the lighthouse.
    List<uint> free = [], unclaimed = [];
    for (var i = 0u; i < cells; i++) {
      if (grid[i].Kind == TileKind.Village || grid[i].Owner != 0 || IsCorner(i)) continue;
      unclaimed.Add(i);
      if (_zoneMap[i] == ZONE_FREE) free.Add(i);
    }

    var pool = free.Count > 0 ? free : unclaimed;
    if (pool.Count == 0) throw new InvalidOperationException("not enough tiles to place all the capitals");

    var index = pool[_rng.Next(pool.Count)];
    grid.ModifyTile(index, (ref Tile tile) => tile.Kind = TileKind.Field);
    candidates.Add(index);
    return candidates;
  }

  private async Task GenerateTerrainAsync() {
    var size = (int)grid.Size;
    var cells = (uint)(size * size);

    var biomeNoiseX = CreateNoiseLayer(Math.Max(2.5f, size / 4.5f));
    var biomeNoiseY = CreateNoiseLayer(Math.Max(2.5f, size / 4.5f));
    var forestMacro = CreateNoiseLayer(Math.Max(3f, size / 4f));
    var forestFine = CreateNoiseLayer(Math.Max(4.5f, size / 2.2f));
    var mountainRidge = CreateNoiseLayer(Math.Max(3f, size / 3.8f));
    var mountainCluster = CreateNoiseLayer(Math.Max(2.2f, size / 6f));

    var (_, effectiveWaterRate, _, _) = EffectiveMapParameters();
    var fieldIndices = new List<uint>();

    for (var i = 0u; i < cells; i++) {
      if (i % grid.Size == 0) await Task.Yield();

      grid.IndexToGridPosition(i, out var x, out var y);
      var biome = NearestCapitalTribe(i, x, y, biomeNoiseX, biomeNoiseY, size);
      var tile = grid[i];
      tile.Biome = biome;
      grid[i] = tile;

      if (tile.Kind != TileKind.Field) continue;

      var rates = tribeManager[biome]?.TerrainRate;
      var waterRate = effectiveWaterRate * (rates?.WaterRate ?? 1f);
      if (tile.Owner == 0 && _rng.NextSingle() < waterRate) {
        grid.ModifyTile(i, (ref Tile t) => t.Kind = TileKind.Water);
        continue;
      }

      fieldIndices.Add(i);
    }

    if (fieldIndices.Count > 0) {
      var fieldCount = fieldIndices.Count;
      var mountainScores = new float[fieldCount];
      var forestScores = new float[fieldCount];
      var mountainOrder = new int[fieldCount];
      var forestOrder = new int[fieldCount];

      for (var k = 0; k < fieldCount; k++) {
        grid.IndexToGridPosition(fieldIndices[k], out var x, out var y);
        var ridge = 1f - MathF.Abs((mountainRidge.Sample(x, y, size) * 2f) - 1f);
        var mCluster = mountainCluster.Sample(x, y, size);
        mountainScores[k] = (ridge * 0.55f) + (mCluster * 0.25f) + (_rng.NextSingle() * 0.20f);
        mountainOrder[k] = k;

        var fNoise = (forestMacro.Sample(x, y, size) * 0.55f) + (forestFine.Sample(x, y, size) * 0.25f);
        forestScores[k] = fNoise + (_rng.NextSingle() * 0.20f);
        forestOrder[k] = k;
      }

      Array.Sort(mountainOrder, (a, b) => mountainScores[b].CompareTo(mountainScores[a]));
      Array.Sort(forestOrder, (a, b) => forestScores[b].CompareTo(forestScores[a]));

      var mountainRank = new float[fieldCount];
      var forestRank = new float[fieldCount];
      var denom = Math.Max(1f, fieldCount - 1f);
      for (var rank = 0; rank < fieldCount; rank++) {
        mountainRank[mountainOrder[rank]] = rank / denom;
        forestRank[forestOrder[rank]] = rank / denom;
      }

      var capitalMountainCount = new int[_capitals.Count];
      for (var k = 0; k < fieldCount; k++) {
        var index = fieldIndices[k];
        var biome = grid[index].Biome;
        var rates = tribeManager[biome]?.TerrainRate;
        var mountainRate = BASE_MOUNTAIN_RATE * (rates?.MountainRate ?? 1f);
        var forestRate = BASE_FOREST_RATE * (rates?.ForestRate ?? 1f);

        var capOwner = FindOwningCapitalIndex(index);
        var canPlaceMountain = capOwner < 0 || capitalMountainCount[capOwner] < MAX_CAPITAL_MOUNTAINS;

        if (canPlaceMountain && mountainRank[k] < mountainRate) {
          grid.ModifyTile(index, (ref Tile t) => t.Kind = TileKind.Mountain);
          if (capOwner >= 0) capitalMountainCount[capOwner]++;
        }
        else if (forestRank[k] < forestRate) {
          grid.ModifyTile(index, (ref Tile t) => t.Kind = TileKind.Forest);
        }
      }
    }

    var snapshot = new TileKind[cells];
    for (var i = 0u; i < cells; i++) snapshot[i] = grid[i].Kind;

    for (var y = 0; y < size; y++) {
      for (var x = 0; x < size; x++) {
        if (snapshot[(y * size) + x] != TileKind.Ocean) continue;
        if (!HasAdjacentLand8(snapshot, size, x, y)) continue;
        var index = grid.GridPositionToIndex(x, y);
        var tile = grid[index];
        tile.Kind = TileKind.Water;
        grid[index] = tile;
      }
    }
  }

  /// <summary>
  /// Fills the land with villages. Each has a territory of its own, so two of them are never closer than three tiles,
  /// and there are as many as fit: no land is left too far from all of them.
  /// </summary>
  private async Task GenerateCitiesAsync() {
    // Everybody finds the first ones close to home, one at a time so that nobody takes the place of somebody else's.
    for (var round = 0; round < SUBURBS; round++) {
      foreach (var capital in _capitals) {
        var near = SuburbSpots(capital, round == 0);
        if (near.Count > 0 && _citiesCount < MAX_CITIES) await PlaceVillageAsync(near[_rng.Next(near.Count)]);
      }
    }

    while (_citiesCount < MAX_CITIES) {
      var spots = VillageSpots();
      if (spots.Count == 0) break;
      await PlaceVillageAsync(spots[_rng.Next(spots.Count)]);
    }
  }

  /// <summary>Around a capital. The first village is one that can be reached on foot, if there is room for it anywhere.</summary>
  private List<uint> SuburbSpots(uint capital, bool isFirst) {
    var near = VillageSpots().Where(spot => Distance(spot, capital) <= SUBURB_DISTANCE).ToList();
    if (!isFirst) return near;
    var home = LandAround(capital).ToHashSet();
    var onFoot = near.Where(home.Contains).ToList();
    if (onFoot.Count > 0) return onFoot;
    // Somewhere farther then, or where the mountains have taken all the room there was.
    var anywhere = VillageSpots().Where(home.Contains).ToList();
    if (anywhere.Count == 0) anywhere = [.. home.Where(spot => grid[spot].Kind == TileKind.Mountain && IsRoomForVillage(spot))];
    return anywhere.Count > 0 ? anywhere : near;
  }

  /// <summary>Dry land away from the edge of the map and out of reach of the cities that are already there.</summary>
  private List<uint> VillageSpots() {
    var spots = new List<uint>();
    for (var i = 0u; i < grid.Size * grid.Size; i++) {
      if (grid[i].Kind is TileKind.Field or TileKind.Forest && IsRoomForVillage(i)) spots.Add(i);
    }
    return spots;
  }

  private bool IsRoomForVillage(uint index) {
    grid.IndexToGridPosition(index, out var x, out var y);
    return _zoneMap[index] == ZONE_FREE && x > 0 && y > 0 && x < grid.Size - 1 && y < grid.Size - 1;
  }

  private async Task PlaceVillageAsync(uint index) {
    await Task.Yield();
    cityManager.RegisterCity(index);
    _citiesCount++;
    grid.ModifyTile(index, (ref Tile tile) => {
      tile.Kind = TileKind.Village;
      tile.Modifier = (int)VillageTileModifier.Village;
    });
    MarkCityZone(index);
  }

  private async Task GenerateResourcesAsync() {
    var cells = grid.Size * grid.Size;
    for (var i = 0u; i < cells; i++) {
      if (i % grid.Size == 0) await Task.Yield();

      var zone = _zoneMap[i];
      if (zone is not ZONE_TERRITORY and not ZONE_BORDER || IsLighthouse(i)) continue;

      var mult = zone == ZONE_TERRITORY ? 1f : BORDER_EXPANSION_RATE;
      var tile = grid[i];
      var rates = tribeManager[tile.Biome]?.SpawnRate;

      switch (tile.Kind) {
        case TileKind.Field: {
          var fruitRate = BASE_FRUIT_RATE * (rates?.FruitRate ?? 1f) * mult;
          var cropRate = BASE_CROP_RATE * (rates?.CropRate ?? 1f) * mult;
          // Two tribes love both: neither may take the place of the other.
          var crowd = Math.Max(1f, (fruitRate + cropRate) / MAX_FIELD_RATE);
          (fruitRate, cropRate) = (fruitRate / crowd, cropRate / crowd);
          var roll = _rng.NextSingle();
          if (roll < fruitRate) grid.ModifyTile(i, (ref Tile t) => t.SetTileModifier(FieldTileModifier.Fruit));
          else if (roll < fruitRate + cropRate) grid.ModifyTile(i, (ref Tile t) => t.SetTileModifier(FieldTileModifier.Crop));
          break;
        }
        case TileKind.Forest:
          if (_rng.NextSingle() < BASE_ANIMAL_RATE * (rates?.AnimalRate ?? 1f) * mult)
            grid.ModifyTile(i, (ref Tile t) => t.SetTileModifier(ForestTileModifier.Animal));
          break;
        case TileKind.Mountain:
          if (_rng.NextSingle() < BASE_MINERAL_RATE * (rates?.MineralRate ?? 1f) * mult)
            grid.ModifyTile(i, (ref Tile t) => t.SetTileModifier(MountainTileModifier.Ore));
          break;
        case TileKind.Water:
          if (_rng.NextSingle() < BASE_FISH_RATE * (rates?.FishRate ?? 1f) * mult)
            grid.ModifyTile(i, (ref Tile t) => t.SetTileModifier(WaterTileModifier.Fish));
          break;
      }
    }

    EnsureStartingResources();
  }

  private void EnsureStartingResources() {
    for (var p = 0; p < _capitals.Count; p++) {
      var capital = _capitals[p];
      var tribe = tribeManager[players[p].Tribe];
      var neighbors = new List<uint>(8);
      // Nobody could collect what is below a lighthouse.
      ForEachInRadius(capital, 1, n => {
        if (!IsLighthouse(n)) neighbors.Add(n);
      });
      // Whoever knows nothing yet learns what there is more of.
      var branch = tribe?.StartingBranch ?? new[] { BranchType.Organization, BranchType.Hunting, BranchType.Fishing }.MaxBy(b => neighbors.Count(n => IsBranchResource(grid[n], b)));

      // The sea follows those who were born in it, even into the desert.
      if (players[p].Tribe == TribeType.Aquarion) {
        var fish = neighbors.Count(n => grid[n] is { Kind: TileKind.Water, Modifier: (int)WaterTileModifier.Fish });
        while (fish++ < MIN_CAPITAL_RESOURCES && PlaceFish(neighbors)) { }
        continue;
      }

      // Whoever starts as a farmer needs something to farm; for Cymanti these are the spores.
      if (tribe?.StartingTech == TechIds.FARMING) {
        var crops = neighbors.Count(n => IsCrop(grid[n]));
        while (crops++ < MIN_CAPITAL_RESOURCES && PlantCrop(neighbors)) { }
        continue;
      }

      var count = neighbors.Count(n => IsBranchResource(grid[n], branch));
      while (count < MIN_CAPITAL_RESOURCES) {
        if (!TryPlaceBranchResource(neighbors, branch)) break;
        count++;
      }
    }
  }

  /// <summary>Puts fish in empty water, or digs a pond for them.</summary>
  private bool PlaceFish(List<uint> neighbors) {
    if (PlaceOnRandom(neighbors, TileKind.Water, (ref Tile t) => t.SetTileModifier(WaterTileModifier.Fish))) return true;
    var land = neighbors.Where(n => grid[n].Kind is TileKind.Field or TileKind.Forest or TileKind.Mountain && !grid[n].Ruin).ToList();
    if (land.Count == 0) return false;
    // Better where there is nothing else to lose.
    var empty = land.Where(n => grid[n].Modifier == 0).ToList();
    var spots = empty.Count > 0 ? empty : land;
    grid.ModifyTile(spots[_rng.Next(spots.Count)], (ref Tile t) => {
      t.Kind = TileKind.Water;
      t.SetTileModifier(WaterTileModifier.Fish);
    });
    return true;
  }

  private static bool IsCrop(Tile tile) =>
    tile.Kind == TileKind.Field && tile.GetTileModifier<FieldTileModifier>() == FieldTileModifier.Crop;

  /// <summary>Puts a crop on an empty field, or makes one out of whatever else is there.</summary>
  private bool PlantCrop(List<uint> neighbors) {
    if (PlaceOnRandom(neighbors, TileKind.Field, (ref Tile t) => t.SetTileModifier(FieldTileModifier.Crop))) return true;
    var others = neighbors.Where(n => IsLand(grid[n].Kind) && grid[n].Kind != TileKind.Village && !grid[n].Ruin && !IsCrop(grid[n])).ToList();
    if (others.Count == 0) return false;
    grid.ModifyTile(others[_rng.Next(others.Count)], (ref Tile t) => {
      t.Kind = TileKind.Field;
      t.SetTileModifier(FieldTileModifier.Crop);
    });
    return true;
  }

  private bool TryPlaceBranchResource(List<uint> neighbors, BranchType branch) {
    return branch switch {
      BranchType.Organization =>
        PlaceOnRandom(neighbors, TileKind.Field, (ref Tile t) => t.SetTileModifier(FieldTileModifier.Fruit)) ||
        ConvertAndPlaceFruit(neighbors),
      BranchType.Hunting =>
        PlaceOnRandom(neighbors, TileKind.Forest, (ref Tile t) => t.SetTileModifier(ForestTileModifier.Animal)) ||
        PlaceOnRandom(neighbors, TileKind.Field, (ref Tile t) => t.SetTileModifier(FieldTileModifier.Fruit)) ||
        ConvertAndPlaceFruit(neighbors),
      BranchType.Fishing =>
        PlaceOnRandom(neighbors, TileKind.Water, (ref Tile t) => t.SetTileModifier(WaterTileModifier.Fish)) ||
        PlaceOnRandom(neighbors, TileKind.Field, (ref Tile t) => t.SetTileModifier(FieldTileModifier.Fruit)) ||
        ConvertAndPlaceFruit(neighbors),
      BranchType.Climbing =>
        PlaceOnRandom(neighbors, TileKind.Mountain, (ref Tile t) => t.SetTileModifier(MountainTileModifier.Ore)) ||
        PlaceOnRandom(neighbors, TileKind.Field, (ref Tile t) => t.SetTileModifier(FieldTileModifier.Fruit)) ||
        ConvertAndPlaceFruit(neighbors),
      BranchType.Riding =>
        PlaceOnRandom(neighbors, TileKind.Field, (ref Tile t) => {
          var mod = _rng.Next(2) == 0 ? FieldTileModifier.Fruit : FieldTileModifier.Crop;
          t.SetTileModifier(mod);
        }) ||
        ConvertAndPlaceFruit(neighbors),
      _ =>
        PlaceOnRandom(neighbors, TileKind.Field, (ref Tile t) => t.SetTileModifier(FieldTileModifier.Fruit)) ||
        ConvertAndPlaceFruit(neighbors),
    };
  }

  private bool PlaceOnRandom(List<uint> neighbors, TileKind kind, ActionRef<Tile> apply) {
    var eligible = neighbors.Where(n => {
      var t = grid[n];
      return t.Kind == kind && t.Modifier == 0 && !t.Ruin;
    }).ToList();
    if (eligible.Count == 0) return false;
    var index = eligible[_rng.Next(eligible.Count)];
    grid.ModifyTile(index, apply);
    return true;
  }

  private bool ConvertAndPlaceFruit(List<uint> neighbors) {
    var eligible = neighbors.Where(n => {
      var t = grid[n];
      return t.Kind is TileKind.Forest or TileKind.Mountain && t.Modifier == 0 && !t.Ruin;
    }).ToList();
    if (eligible.Count == 0) return false;
    var index = eligible[_rng.Next(eligible.Count)];
    grid.ModifyTile(index, (ref Tile t) => {
      t.Kind = TileKind.Field;
      t.SetTileModifier(FieldTileModifier.Fruit);
    });
    return true;
  }

  private static bool IsBranchResource(Tile tile, BranchType branch) {
    if (tile.Modifier == 0 || tile.Kind == TileKind.Village) return false;
    return branch switch {
      BranchType.Organization =>
        tile.Kind == TileKind.Field && tile.GetTileModifier<FieldTileModifier>() == FieldTileModifier.Fruit,
      BranchType.Hunting =>
        (tile.Kind == TileKind.Forest && tile.GetTileModifier<ForestTileModifier>() == ForestTileModifier.Animal) ||
        (tile.Kind == TileKind.Field && tile.GetTileModifier<FieldTileModifier>() == FieldTileModifier.Fruit),
      BranchType.Fishing =>
        (tile.Kind == TileKind.Water && tile.GetTileModifier<WaterTileModifier>() == WaterTileModifier.Fish) ||
        (tile.Kind == TileKind.Field && tile.GetTileModifier<FieldTileModifier>() == FieldTileModifier.Fruit),
      BranchType.Climbing =>
        (tile.Kind == TileKind.Mountain && tile.GetTileModifier<MountainTileModifier>() == MountainTileModifier.Ore) ||
        (tile.Kind == TileKind.Field && tile.GetTileModifier<FieldTileModifier>() == FieldTileModifier.Fruit),
      BranchType.Riding =>
        tile.Kind == TileKind.Field &&
        tile.GetTileModifier<FieldTileModifier>() is FieldTileModifier.Fruit or FieldTileModifier.Crop,
      _ => tile.Modifier != 0,
    };
  }

  private async Task GenerateRuinsAsync() {
    await Task.Yield();
    var cells = (int)(grid.Size * grid.Size);
    var total = cells / RUINS_DIVISOR * Treasures;
    var maxOnWater = total / 3;

    int placed = 0, placedOnWater = 0, attempts = total * 30;
    while (placed < total && attempts-- > 0) {
      var index = (uint)_rng.Next(0, cells);
      var tile = grid[index];
      if (tile.Ruin || tile.Modifier != 0 || tile.Kind == TileKind.Village || _zoneMap[index] >= ZONE_TERRITORY || IsLighthouse(index))
        continue;

      var onWater = tile.Kind is TileKind.Water or TileKind.Ocean;
      if (onWater && placedOnWater >= maxOnWater) continue;

      var nearRuin = false;
      ForEachInRadius(index, 1, neighbor => nearRuin |= grid[neighbor].Ruin);
      if (nearRuin) continue;

      grid.ModifyTile(index, (ref Tile t) => t.Ruin = true);
      placed++;
      if (onWater) placedOnWater++;
    }
  }

  /// <summary>Scatters starfish over the sea, away from land that somebody starts on, from the lighthouses and from each other.</summary>
  private async Task GenerateStarfishAsync() {
    await Task.Yield();
    var cells = grid.Size * grid.Size;
    var sea = Enumerable.Range(0, (int)cells).Select(i => (uint)i)
      .Where(i => grid[i].Kind is TileKind.Water or TileKind.Ocean)
      .ToList();
    var left = sea.Count / STARFISH_DIVISOR;
    var free = sea.Where(i => grid[i].Modifier == 0 && !grid[i].Ruin && _zoneMap[i] < ZONE_TERRITORY).ToList();
    while (left > 0 && free.Count > 0) {
      var pick = _rng.Next(free.Count);
      var index = free[pick];
      free.RemoveAt(pick);
      var isCrowded = IsLighthouse(index);
      ForEachInRadius(index, 1, neighbor => isCrowded |= IsLighthouse(neighbor));
      ForEachInRadius(index, STARFISH_SPACING, neighbor => isCrowded |=
        grid[neighbor].Kind is TileKind.Water or TileKind.Ocean &&
        grid[neighbor].Modifier == (int)WaterTileModifier.Star);
      if (isCrowded) continue;
      grid.ModifyTile(index, (ref Tile t) => t.Modifier = (int)WaterTileModifier.Star);
      left--;
    }
  }

  /// <summary>
  /// Kelp is only there for Aquarion, so it doesn't grow on other maps. It comes after everything else, and nothing else
  /// changes because of it.
  /// </summary>
  private void GrowKelp() {
    if (!Array.Exists(players, player => player.Tribe == TribeType.Aquarion)) return;
    for (var i = 0u; i < grid.Size * grid.Size; i++) {
      if (_zoneMap[i] is not ZONE_TERRITORY and not ZONE_BORDER || IsLighthouse(i) || grid[i] is not { Kind: TileKind.Ocean, Modifier: 0, Ruin: false }) continue;
      if (_rng.NextSingle() < KELP_RATE) grid.ModifyTile(i, (ref Tile t) => t.SetTileModifier(OceanTileModifier.Kelp));
    }
  }

  /// <summary>The lighthouses stand in the corners, and nothing else does: neither trees nor mountains, nothing to collect and nothing to find.</summary>
  private void PlaceLighthouses() {
    for (var i = 0u; i < grid.Size * grid.Size; i++) {
      if (IsLighthouse(i)) grid.ModifyTile(i, Construction.PlaceLighthouse);
    }
  }

  private bool IsLighthouse(uint index) => Lighthouses && IsCorner(index);

  private bool IsCorner(uint index) {
    grid.IndexToGridPosition(index, out var x, out var y);
    return (x == 0 || x == grid.Size - 1) && (y == 0 || y == grid.Size - 1);
  }

  private void MarkCityZone(uint index) {
    _zoneMap[index] = ZONE_CITY;
    ForEachInRadius(index, 2, n => _zoneMap[n] = Math.Max(_zoneMap[n], ZONE_BORDER));
    ForEachInRadius(index, 1, n => _zoneMap[n] = Math.Max(_zoneMap[n], ZONE_TERRITORY));
  }

  private int FindOwningCapitalIndex(uint index) {
    for (var i = 0; i < _capitals.Count; i++) {
      if (Distance(index, _capitals[i]) <= 1) return i;
    }
    return -1;
  }

  private TribeType NearestCapitalTribe(
    uint index,
    uint x,
    uint y,
    NoiseLayer noiseX,
    NoiseLayer noiseY,
    int size) {
    var owning = FindOwningCapitalIndex(index);
    if (owning >= 0) return players[owning].Tribe;

    var px = x + ((noiseX.Sample(x, y, size) - 0.5f) * 2.6f);
    var py = y + ((noiseY.Sample(x, y, size) - 0.5f) * 2.6f);

    // Polaris have no land of their own, and only freeze what is around them: the rest looks like that of whoever is closest, or of
    // Imperius if there is nobody else.
    var tribe = TribeType.Imperius;
    var bestDistanceSq = float.MaxValue;
    for (var i = 0; i < _capitals.Count; i++) {
      if (players[i].Tribe == TribeType.Polaris) continue;
      grid.IndexToGridPosition(_capitals[i], out var cx, out var cy);
      var dx = px - cx;
      var dy = py - cy;
      var distSq = (dx * dx) + (dy * dy);
      if (distSq < bestDistanceSq) {
        bestDistanceSq = distSq;
        tribe = players[i].Tribe;
      }
    }
    return tribe;
  }

  private int CountLandInRadius(uint index, int radius) {
    var count = IsLand(grid[index].Kind) ? 1 : 0;
    ForEachInRadius(index, radius, neighbor => {
      if (IsLand(grid[neighbor].Kind)) count++;
    });
    return count;
  }

  private void ForEachInRadius(uint index, int radius, Action<uint> action) {
    var size = (int)grid.Size;
    grid.IndexToGridPosition(index, out var cx, out var cy);
    for (var dy = -radius; dy <= radius; dy++) {
      for (var dx = -radius; dx <= radius; dx++) {
        if (dx == 0 && dy == 0) continue;
        int x = (int)cx + dx, y = (int)cy + dy;
        if (x >= 0 && y >= 0 && x < size && y < size) action(grid.GridPositionToIndex(x, y));
      }
    }
  }

  private NoiseLayer CreateNoiseLayer(float frequency) {
    var latticeCells = Math.Max(2, (int)MathF.Ceiling(frequency));
    var lattice = new float[latticeCells + 1, latticeCells + 1];
    for (var y = 0; y <= latticeCells; y++) {
      for (var x = 0; x <= latticeCells; x++) lattice[x, y] = _rng.NextSingle();
    }
    return new NoiseLayer(lattice, frequency);
  }

  private readonly struct NoiseLayer(float[,] lattice, float frequency) {
    public float Sample(float x, float y, int size) {
      var span = Math.Max(1, size - 1);
      var gx = x / span * frequency;
      var gy = y / span * frequency;
      var maxCell = lattice.GetLength(0) - 2;
      var x0 = Math.Clamp((int)MathF.Floor(gx), 0, maxCell);
      var y0 = Math.Clamp((int)MathF.Floor(gy), 0, maxCell);
      var fx = Math.Clamp(gx - x0, 0f, 1f);
      var fy = Math.Clamp(gy - y0, 0f, 1f);
      var u = fx * fx * (3f - (2f * fx));
      var v = fy * fy * (3f - (2f * fy));
      var n00 = lattice[x0, y0];
      var n10 = lattice[x0 + 1, y0];
      var n01 = lattice[x0, y0 + 1];
      var n11 = lattice[x0 + 1, y0 + 1];
      var nx0 = n00 + ((n10 - n00) * u);
      var nx1 = n01 + ((n11 - n01) * u);
      return nx0 + ((nx1 - nx0) * v);
    }
  }

  private static bool HasAdjacentLand8(TileKind[] snapshot, int size, int x, int y) {
    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        if (dx == 0 && dy == 0) continue;
        int nx = x + dx, ny = y + dy;
        if (nx >= 0 && ny >= 0 && nx < size && ny < size && IsLand(snapshot[(ny * size) + nx])) return true;
      }
    }
    return false;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private int Distance(uint a, uint b) {
    grid.IndexToGridPosition(a, out var ax, out var ay);
    grid.IndexToGridPosition(b, out var bx, out var by);
    return Math.Max(Math.Abs((int)ax - (int)bx), Math.Abs((int)ay - (int)by));
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static bool IsLand(TileKind kind) => kind is not TileKind.Water and not TileKind.Ocean;
}