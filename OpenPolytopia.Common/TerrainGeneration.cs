namespace OpenPolytopia.Common;

using System.Runtime.CompilerServices;
using OpenPolytopia.Common.Gameplay;

/// <summary>Polytopia map generator: land, capitals, terrain/biomes, villages, resources, and ruins.</summary>
public class TerrainGeneration(
  Grid grid,
  CityManager cityManager,
  TribeManager tribeManager,
  IPlayer[] players,
  int? seed = null) {
  private const float BASE_FOREST_RATE = 0.38f;
  private const float BASE_MOUNTAIN_RATE = 0.14f;
  private const float BASE_FRUIT_RATE = 0.18f;
  private const float BASE_CROP_RATE = 0.18f;
  private const float BASE_ANIMAL_RATE = 0.19f;
  private const float BASE_FISH_RATE = 0.5f;
  private const float BASE_MINERAL_RATE = 0.11f;
  private const float BASE_STAR_RATE = 0.4f;
  private const float BORDER_EXPANSION_RATE = 1f / 3f;

  private const int CAPITAL_EDGE_MARGIN = 2;
  private const int MIN_CAPITAL_LAND_TILES = 5;
  private const int MAX_CAPITAL_MOUNTAINS = 2;
  private const int MIN_CAPITAL_RESOURCES = 2;
  private const int RUINS_DIVISOR = 40;
  private const int VILLAGE_DIVISOR = 9;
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
  public float WaterRate { get; init; } = 0.05f;
  public MapType MapType { get; init; } = MapType.Continents;

  private (float InitialLand, float WaterRate, float ContinentalBias, int Smoothing) EffectiveMapParameters() =>
    MapType switch {
      MapType.Dryland => (0.90f, 0.01f, 0.14f, Smoothing),
      MapType.Lakes => (0.72f, 0.08f, 0.16f, Smoothing),
      MapType.Archipelago => (0.38f, 0.06f, 0.06f, Math.Min(Smoothing, 1)),
      _ => (InitialLand, WaterRate, 0.22f, Smoothing),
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
    await GenerateLandAsync();
    await GenerateInitialCitiesAsync();
    await GenerateTerrainAsync();
    await GenerateCitiesAsync();
    await GenerateResourcesAsync();
    await GenerateRuinsAsync();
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

    foreach (var player in players) {
      await Task.Yield();
      var candidates = CollectCapitalCandidates(components, largestComponent, componentSizes, minPreferredComponentSize);

      var best = new List<uint>();
      var bestMinDist = -1;
      var bestSumDist = -1;
      var bestLocalLand = -1;

      foreach (var candidate in candidates) {
        var minDist = int.MaxValue;
        var sumDist = 0;
        foreach (var capital in _capitals) {
          var d = Distance(candidate, capital);
          if (d < minDist) minDist = d;
          sumDist += d;
        }

        var localLand = Math.Min(7, CountLandInRadius(candidate, 1));
        var better = _capitals.Count == 0
          ? localLand > bestLocalLand
          : minDist > bestMinDist ||
            (minDist == bestMinDist && sumDist > bestSumDist) ||
            (minDist == bestMinDist && sumDist == bestSumDist && localLand > bestLocalLand);

        var tied = _capitals.Count == 0
          ? localLand == bestLocalLand
          : minDist == bestMinDist && sumDist == bestSumDist && localLand == bestLocalLand;

        if (better) {
          bestMinDist = minDist;
          bestSumDist = sumDist;
          bestLocalLand = localLand;
          best.Clear();
          best.Add(candidate);
        }
        else if (tied) {
          best.Add(candidate);
        }
      }

      var index = best[_rng.Next(best.Count)];
      _capitals.Add(index);
      _citiesCount++;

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
      grid.ModifyTile(neighbor, (ref Tile tile) => tile.Kind = TileKind.Field);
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
        if (grid[i].Kind == TileKind.Field && grid[i].Owner == 0 && _zoneMap[i] <= maxZone &&
            x >= margin && y >= margin && x < grid.Size - margin && y < grid.Size - margin) {
          candidates.Add(i);
        }
      }
      if (candidates.Count > 0) return candidates;
    }

    List<uint> free = [], unclaimed = [];
    for (var i = 0u; i < cells; i++) {
      if (grid[i].Kind == TileKind.Village || grid[i].Owner != 0) continue;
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

  private async Task GenerateCitiesAsync() {
    var size = (int)grid.Size;
    var cells = (uint)(size * size);
    var candidates = new List<uint>();

    for (var i = 0u; i < cells; i++) {
      grid.IndexToGridPosition(i, out var x, out var y);
      if (_zoneMap[i] <= ZONE_BORDER && grid[i].Kind is TileKind.Field or TileKind.Forest &&
          x > 0 && y > 0 && x < size - 1 && y < size - 1) {
        candidates.Add(i);
      }
    }

    var target = Math.Max(1, candidates.Count / VILLAGE_DIVISOR);
    var placed = 0;

    // First give each capital a fair nearby expansion village when available.
    for (var i = 0; i < _capitals.Count && placed < target && _citiesCount < MAX_CITIES; i++) {
      var capital = _capitals[i];
      var near = candidates
        .Where(c => _zoneMap[c] <= ZONE_BORDER && Distance(c, capital) is >= 2 and <= 4)
        .ToList();
      if (near.Count == 0) continue;

      var bestDist = near.Min(c => Distance(c, capital));
      var closest = near.Where(c => Distance(c, capital) == bestDist).ToList();
      var chosen = closest[_rng.Next(closest.Count)];
      candidates.Remove(chosen);

      await PlaceVillageAsync(chosen);
      placed++;
    }

    while (placed < target && candidates.Count > 0 && _citiesCount < MAX_CITIES) {
      var spacious = candidates.Where(c => _zoneMap[c] == ZONE_FREE).ToList();
      var pool = spacious.Count > 0 ? spacious : candidates;
      var index = pool[_rng.Next(pool.Count)];
      candidates.Remove(index);
      if (_zoneMap[index] > ZONE_BORDER) continue;

      await PlaceVillageAsync(index);
      placed++;
    }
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
      if (zone is not ZONE_TERRITORY and not ZONE_BORDER) continue;

      var mult = zone == ZONE_TERRITORY ? 1f : BORDER_EXPANSION_RATE;
      var tile = grid[i];
      var rates = tribeManager[tile.Biome]?.SpawnRate;

      switch (tile.Kind) {
        case TileKind.Field: {
          var fruitRate = BASE_FRUIT_RATE * (rates?.FruitRate ?? 1f) * mult;
          var cropRate = BASE_CROP_RATE * (rates?.CropRate ?? 1f) * mult;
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
        case TileKind.Ocean:
          if (_rng.NextSingle() < BASE_STAR_RATE * mult)
            grid.ModifyTile(i, (ref Tile t) => t.SetTileModifier(OceanTileModifier.Star));
          break;
      }
    }

    EnsureStartingResources();
  }

  private void EnsureStartingResources() {
    for (var p = 0; p < _capitals.Count; p++) {
      var capital = _capitals[p];
      var branch = tribeManager[players[p].Tribe]?.StartingBranch ?? BranchType.Organization;
      var neighbors = new List<uint>(8);
      ForEachInRadius(capital, 1, n => neighbors.Add(n));

      var count = neighbors.Count(n => IsBranchResource(grid[n], branch));
      while (count < MIN_CAPITAL_RESOURCES) {
        if (!TryPlaceBranchResource(neighbors, branch)) break;
        count++;
      }
    }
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
    var total = cells / RUINS_DIVISOR;
    var maxOnWater = total / 3;

    int placed = 0, placedOnWater = 0, attempts = total * 30;
    while (placed < total && attempts-- > 0) {
      var index = (uint)_rng.Next(0, cells);
      var tile = grid[index];
      if (tile.Ruin || tile.Modifier != 0 || tile.Kind == TileKind.Village || _zoneMap[index] >= ZONE_TERRITORY)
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

    var tribe = players[0].Tribe;
    var bestDistanceSq = float.MaxValue;
    for (var i = 0; i < _capitals.Count; i++) {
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