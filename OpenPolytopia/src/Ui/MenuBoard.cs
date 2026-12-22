namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Lays out a match nobody is playing, for the table behind the menus: another map every time, some turns into the game.</summary>
internal static class MenuBoard {
  private const uint SIZE = 14;
  private const int PLAYERS = 4;
  private const int PIECES = 5;

  private static readonly TroopType[] _army = [TroopType.Warrior, TroopType.Archer, TroopType.Rider, TroopType.Defender, TroopType.Swordsman, TroopType.Catapult, TroopType.Knight, TroopType.MindBender, TroopType.Giant];
  private static readonly TroopType[] _fleet = [TroopType.Scout, TroopType.Rammer, TroopType.Bomber, TroopType.Raft];
  private static readonly FieldTileBuilding[] _works = [FieldTileBuilding.Windmill, FieldTileBuilding.Sawmill, FieldTileBuilding.Forge, FieldTileBuilding.Market, FieldTileBuilding.Temple];

  public static async Task<ClientGameState> LayAsync() {
    var random = new Random();
    var grid = new Grid(SIZE);
    var cities = new CityManager(grid);
    var troops = new TroopManager(SIZE);
    var tribes = new TribeManager();
    if (EmbeddedResources.LoadTroops() is { } troopsData) troops.RegisterTroops(troopsData);
    if (EmbeddedResources.LoadTribes() is { } tribesData) tribes.RegisterTribes(tribesData);
    var drawn = Enum.GetValues<TribeType>();
    random.Shuffle(drawn);
    var players = drawn.Take(PLAYERS).Select((tribe, i) => new Player(tribe, i + 1)).ToArray();
    await new TerrainGeneration(grid, cities, tribes, players) { MapType = MapType.Lakes }.GenerateMapAsync();

    Settle(grid, cities, random);
    Build(grid, random);
    foreach (var player in players) Deploy(grid, troops, player.Id, random);
    return Show(grid, troops, players);
  }

  /// <summary>Capitals have grown and most of the villages belong to the nearest one.</summary>
  private static void Settle(Grid grid, CityManager cities, Random random) {
    var places = Enumerable.Range(1, cities.Cities.Count).Select(id => (Id: (uint)id, Pos: grid.IndexToGridPosition(cities.GetIndex((uint)id)))).ToList();
    var capitals = places.Where(c => cities[c.Id].Owner != 0).Select(c => (c.Pos, cities[c.Id].Owner)).ToList();
    foreach (var (id, pos) in places) {
      var capital = cities[id].Owner != 0;
      if (!capital && (capitals.Count == 0 || random.NextDouble() < 0.2)) continue;
      var owner = capital ? cities[id].Owner : capitals.MinBy(c => c.Pos.DistanceSquaredTo(pos)).Owner;
      var level = capital ? random.Next(3, 6) : random.Next(1, 4);
      cities.ModifyCity(id, (ref CityData city) => (city.Owner, city.Level, city.Wall) = (owner, level, level > 3));
      for (var dy = -1; dy <= 1; dy++) {
        for (var dx = -1; dx <= 1; dx++) {
          var near = pos + new Vector2I(dx, dy);
          if (near.X < 0 || near.Y < 0 || near.X >= grid.Size || near.Y >= grid.Size) continue;
          var tile = grid[near];
          if (tile.Owner != 0 && near != pos) continue;
          (tile.Owner, tile.City) = (owner, (int)id);
          if (near == pos) tile.Modifier = (int)VillageTileModifier.City;
          grid[near] = tile;
        }
      }
    }
  }

  private static void Build(Grid grid, Random random) {
    for (var i = 0u; i < grid.Size * grid.Size; i++) {
      var tile = grid[i];
      if (tile.Owner == 0) continue;
      var luck = random.NextDouble();
      tile.Building = tile.Kind switch {
        TileKind.Field when tile.Modifier == (int)FieldTileModifier.Crop && luck < 0.75 => (int)FieldTileBuilding.Farm,
        TileKind.Field when tile.Modifier == (int)FieldTileModifier.Normal && luck < 0.16 => (int)_works[random.Next(_works.Length)],
        TileKind.Forest when tile.Modifier == (int)ForestTileModifier.Normal && luck < 0.35 => (int)ForestTileBuilding.LumberHut,
        TileKind.Mountain when tile.Modifier == (int)MountainTileModifier.Ore && luck < 0.8 => (int)MountainTileBuilding.Mine,
        TileKind.Water when luck < 0.16 => (int)WaterTileBuilding.Port,
        _ => tile.Building,
      };
      grid[i] = tile;
    }
  }

  private static void Deploy(Grid grid, TroopManager troops, int player, Random random) {
    var free = new List<uint>();
    for (var i = 0u; i < grid.Size * grid.Size; i++) {
      if (grid[i] is { Kind: TileKind.Field or TileKind.Forest or TileKind.Water, Building: 0 } tile && tile.Owner == player) free.Add(i);
    }
    for (var n = 0; n < PIECES && free.Count > 0; n++) {
      var pick = random.Next(free.Count);
      var spot = grid.IndexToGridPosition(free[pick]);
      free.RemoveAt(pick);
      var choice = grid[spot].Kind == TileKind.Water ? _fleet : _army;
      var type = choice[random.Next(choice.Length)];
      if (!troops.IsRegistered(type)) continue;
      troops.SpawnTroop(spot, (uint)player, (uint)grid[spot].City, type);
      troops.ModifyTroop(spot, (ref TroopData troop) => (troop.Moved, troop.Attacked) = (false, false));
    }
  }

  private static ClientGameState Show(Grid grid, TroopManager troops, Player[] players) {
    var cells = grid.Size * grid.Size;
    var (tiles, pieces) = (new ulong[cells], new uint[cells]);
    for (var i = 0u; i < cells; i++) (tiles[i], pieces[i]) = (grid[i].Raw, troops[i].Raw);
    var state = new ClientGameState();
    state.LoadState(new GameStatePacket {
      Result = GameActionResult.Ok, WorldSize = grid.Size, Turn = 1, CurrentPlayer = 1, Tiles = tiles, Troops = pieces, FogEnabled = false,
      Players = [.. players.Select(p => new GamePlayerData { PlayerId = (uint)p.Id, AccountId = (uint)p.Id, Tribe = (uint)p.Tribe, Alive = true })],
    }, myAccountId: 0);
    return state;
  }
}
