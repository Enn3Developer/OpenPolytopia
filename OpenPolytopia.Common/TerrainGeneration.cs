namespace OpenPolytopia.Common;

using System.Runtime.CompilerServices;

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

    var target = (int)(cells * Math.Clamp(InitialLand, 0f, 1f));
    for (var landCount = 0; landCount < target;) {
      var index = (uint)_rng.Next(0, cells);
      if (grid[index].Kind != TileKind.Ocean) continue;
      grid.ModifyTile(index, (ref Tile tile) => tile.Kind = TileKind.Field);
      landCount++;
    }

    var relief = Math.Clamp(Relief, 0, 8);
    var snapshot = new TileKind[cells];
    for (var pass = 0; pass < Smoothing; pass++) {
      await Task.Yield();
      for (var i = 0u; i < cells; i++) snapshot[i] = grid[i].Kind;

      for (var y = 0; y < size; y++) {
        for (var x = 0; x < size; x++) {
          var waterCount = 0;
          for (var dy = -1; dy <= 1; dy++) {
            for (var dx = -1; dx <= 1; dx++) {
              int nx = x + dx, ny = y + dy;
              if (nx < 0 || ny < 0 || nx >= size || ny >= size || snapshot[(ny * size) + nx] == TileKind.Ocean)
                waterCount++;
            }
          }
          var index = grid.GridPositionToIndex(x, y);
          var tile = grid[index];
          tile.Kind = waterCount <= relief ? TileKind.Field : TileKind.Ocean;
          grid[index] = tile;
        }
      }
    }
  }

  private async Task GenerateInitialCitiesAsync() {
    foreach (var player in players) {
      await Task.Yield();
      var candidates = CollectCapitalCandidates();

      var best = new List<uint>();
      var bestScore = -1;
      foreach (var candidate in candidates) {
        var score = int.MaxValue;
        foreach (var capital in _capitals) score = Math.Min(score, Distance(candidate, capital));
        if (score > bestScore) {
          bestScore = score;
          best.Clear();
          best.Add(candidate);
        }
        else if (score == bestScore) {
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
      ForEachInRadius(index, 1, neighbor => grid.ModifyTile(neighbor, (ref Tile tile) => {
        if (tile.Owner != 0 || tile.Kind == TileKind.Village) return;
        tile.Owner = player.Id;
        tile.City = (int)cityId;
      }));
      MarkCityZone(index);
    }
  }

  private List<uint> CollectCapitalCandidates() {
    var cells = grid.Size * grid.Size;
    var candidates = new List<uint>();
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

    for (var i = 0u; i < cells; i++) {
      if (i % grid.Size == 0) await Task.Yield();

      var biome = NearestCapitalTribe(i);
      var tile = grid[i];
      tile.Biome = biome;
      grid[i] = tile;

      if (tile.Kind != TileKind.Field) continue;

      var rates = tribeManager[biome]?.TerrainRate;
      var waterRate = WaterRate * (rates?.WaterRate ?? 1f);
      var mountainRate = BASE_MOUNTAIN_RATE * (rates?.MountainRate ?? 1f);
      var forestRate = BASE_FOREST_RATE * (rates?.ForestRate ?? 1f);

      if (tile.Owner == 0 && _rng.NextSingle() < waterRate) {
        grid.ModifyTile(i, (ref Tile t) => t.Kind = TileKind.Water);
        continue;
      }

      var roll = _rng.NextSingle();
      if (roll < mountainRate) grid.ModifyTile(i, (ref Tile t) => t.Kind = TileKind.Mountain);
      else if (roll < mountainRate + forestRate) grid.ModifyTile(i, (ref Tile t) => t.Kind = TileKind.Forest);
    }

    var snapshot = new TileKind[cells];
    for (var i = 0u; i < cells; i++) snapshot[i] = grid[i].Kind;

    for (var y = 0; y < size; y++) {
      for (var x = 0; x < size; x++) {
        if (snapshot[(y * size) + x] != TileKind.Ocean) continue;
        var nearLand = (x > 0 && IsLand(snapshot[(y * size) + x - 1])) ||
                       (x < size - 1 && IsLand(snapshot[(y * size) + x + 1])) ||
                       (y > 0 && IsLand(snapshot[((y - 1) * size) + x])) ||
                       (y < size - 1 && IsLand(snapshot[((y + 1) * size) + x]));
        if (nearLand) {
          var index = grid.GridPositionToIndex(x, y);
          var tile = grid[index];
          tile.Kind = TileKind.Water;
          grid[index] = tile;
        }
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
    while (placed < target && candidates.Count > 0 && _citiesCount < MAX_CITIES) {
      var position = _rng.Next(candidates.Count);
      var index = candidates[position];
      candidates.RemoveAt(position);
      if (_zoneMap[index] > ZONE_BORDER) continue;

      await Task.Yield();
      cityManager.RegisterCity(index);
      _citiesCount++;
      grid.ModifyTile(index, (ref Tile tile) => {
        tile.Kind = TileKind.Village;
        tile.Modifier = (int)VillageTileModifier.Village;
      });
      MarkCityZone(index);
      placed++;
    }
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

  private TribeType NearestCapitalTribe(uint index) {
    var tribe = players[0].Tribe;
    var bestDistance = int.MaxValue;
    for (var i = 0; i < _capitals.Count; i++) {
      var distance = Distance(index, _capitals[i]);
      if (distance < bestDistance) {
        bestDistance = distance;
        tribe = players[i].Tribe;
      }
    }
    return tribe;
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

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private int Distance(uint a, uint b) {
    grid.IndexToGridPosition(a, out var ax, out var ay);
    grid.IndexToGridPosition(b, out var bx, out var by);
    return Math.Max(Math.Abs((int)ax - (int)bx), Math.Abs((int)ay - (int)by));
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  private static bool IsLand(TileKind kind) => kind is not TileKind.Water and not TileKind.Ocean;
}
