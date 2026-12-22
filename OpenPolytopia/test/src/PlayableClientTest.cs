namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;

public class PlayableClientTest(Node testScene) : TestClass(testScene) {
  private static async Task<GameStatePacket> BuildRealMatchStateAsync() {
    var grid = new Grid(11);
    var cities = new CityManager(grid);
    var troops = new TroopManager(11);
    var tribes = new TribeManager();
    var buildings = new BuildingManager();

    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    tribes.RegisterTribes(EmbeddedResources.LoadTribes()!);
    buildings.RegisterBuildings(EmbeddedResources.LoadBuildings()!);
    var techDef = TechTreeDefinition.FromSerializedData(EmbeddedResources.LoadTechTree()!);

    var players = new[] { new Player(TribeType.Imperius, 1), new Player(TribeType.Bardur, 2) };
    await new TerrainGeneration(grid, cities, tribes, players, seed: 42).GenerateMapAsync();
    var game = new Common.Gameplay.Game(grid, cities, troops, tribes, buildings, techDef, players);
    game.Start();

    var cells = (int)(grid.Size * grid.Size);
    var tileRaw = new ulong[cells];
    var troopRaw = new uint[cells];
    for (var i = 0u; i < cells; i++) {
      tileRaw[i] = grid[i].Raw;
      troopRaw[i] = troops[i].Raw;
    }

    return new GameStatePacket {
      Result = GameActionResult.Ok,
      GameId = 99,
      WorldSize = grid.Size,
      Turn = game.Turn,
      CurrentPlayer = (uint)game.CurrentPlayer,
      MaxTurns = game.Settings.MaxTurns,
      Over = game.Over,
      Winner = (uint)game.Winner,
      Players = [.. game.Players.Select(p => new GamePlayerData {
        PlayerId = (uint)p.Id,
        AccountId = (uint)(100 + p.Id),
        Name = p.Id == 1 ? "Alice" : "Bob",
        Tribe = (uint)p.Tribe,
        Stars = p.Stars,
        Score = p.Score.ScoreValue,
        Alive = p.Alive,
        ResearchedTechs = [.. p.TechTree.ResearchedIds()],
      })],
      Tiles = tileRaw,
      Troops = troopRaw,
    };
  }

  [Test]
  public async Task TestClientGameStateQueriesAndUpdates() {
    var packet = await BuildRealMatchStateAsync();
    var state = new ClientGameState();
    state.LoadState(packet, myAccountId: 101);

    state.GameId.ShouldBe(99ul);
    state.MyPlayerId.ShouldBe(1u);
    state.IsMyTurn.ShouldBeTrue();
    state.OwnedCities(1).ShouldBe(1u);
    state.Income(1).ShouldBeGreaterThan(0);

    var capital = state.FindMyCapital();
    capital.ShouldNotBeNull();
    state.Troops[capital.Value].IsValid().ShouldBeTrue();

    var reachable = state.GetReachableTiles(capital.Value);
    reachable.ShouldNotBeEmpty();
    state.HasUnactedUnits().ShouldBeTrue();

    var techs = state.GetTechTreeForMe();
    techs.Count.ShouldBe(25);
    techs.Count(t => t.Researched).ShouldBe(1);
    techs.Any(t => t.CanResearch && t.CanAfford).ShouldBeTrue();

    var trainOpts = state.GetTrainOptions(capital.Value);
    trainOpts.ShouldNotBeEmpty();
    // Capital currently has the starting Warrior on it, so training should be disabled (tile occupied).
    trainOpts.All(t => !t.Available).ShouldBeTrue();

    state.ApplyTurnStarted(new TurnStartedPacket {
      GameId = 99,
      Turn = 1,
      PlayerId = 2,
      Update = new GameUpdate { Players = packet.Players },
    });
    state.IsMyTurn.ShouldBeFalse();
    state.CurrentPlayerId.ShouldBe(2u);

    state.ApplyGameOver(new GameOverPacket {
      GameId = 99,
      Winner = 1,
      Players = packet.Players,
    });
    state.Over.ShouldBeTrue();
    state.Winner.ShouldBe(1u);
  }

  [Test]
  public async Task TestBoardCameraAndHudRuntimeSmoke() {
    var packet = await BuildRealMatchStateAsync();
    var state = new ClientGameState();
    state.LoadState(packet, myAccountId: 101);
    var capital = state.FindMyCapital()!.Value;

    var host = new Node3D();
    TestScene.AddChild(host);
    try {
      var board = new BoardRenderer();
      var camera = new IsometricCamera();
      var hud = new GameHud();
      host.AddChild(board);
      host.AddChild(camera);
      host.AddChild(hud);

      camera.ConfigureBounds(state.WorldSize, BoardRenderer.TILE_SIZE);
      camera.FocusOnTile(capital, instant: true);

      board.RenderFull(state);
      board.UpdateHighlights(state, capital, state.GetReachableTiles(capital), state.GetAttackableTargets(capital));
      board.SetHoveredTile(capital);
      board.SpawnFloatingText(capital, "+1 Pop", Colors.Gold);

      hud.RefreshState(state, capital, capital, null);
      hud.UpdateClock(0, 1, 55_000, true, false);
      hud.ShowToast("Match ready!", Colors.Green);
      hud.ToggleTechTree(state);
      hud.IsModalOpen.ShouldBeTrue();
      hud.ToggleTechTree(state);
      hud.IsModalOpen.ShouldBeFalse();

      state.ApplyGameOver(new GameOverPacket { GameId = 99, Winner = 1, Players = packet.Players });
      hud.ShowGameOver(state);
      hud.IsModalOpen.ShouldBeTrue();
    }
    finally {
      host.QueueFree();
    }
  }

  private static void SetTile(
    Grid grid,
    int x,
    int y,
    TileKind kind,
    int owner = 0,
    TribeType biome = TribeType.Elyrion,
    int modifier = 0,
    int building = 0,
    int city = 0,
    bool roads = false,
    bool ruin = false) {
    grid[new Vector2I(x, y)] = new Tile(kind) {
      Owner = owner,
      Biome = biome,
      Modifier = modifier,
      Building = building,
      City = city,
      Roads = roads,
      Ruin = ruin,
    };
  }

  private static void SetCity(
    Grid grid,
    int x,
    int y,
    int cityId,
    int owner,
    int level,
    int population = 0,
    bool wall = false,
    bool capital = false,
    bool connected = false,
    bool forge = false,
    int parks = 0,
    int troops = 0) {
    var tile = new Tile(TileKind.Village) {
      City = cityId,
      Owner = owner,
      Biome = owner == 2 ? TribeType.Imperius : TribeType.Elyrion,
      Modifier = (int)(level > 0 ? VillageTileModifier.City : VillageTileModifier.Village),
    };
    tile.SetCustomData(new CityData {
      Owner = owner,
      Level = level,
      Population = population,
      Wall = wall,
      Capital = capital,
      Connected = connected,
      Forge = forge,
      Parks = parks,
      Troops = troops,
    });
    grid[new Vector2I(x, y)] = tile;
  }

  private static void SetTroop(
    TroopManager troops,
    int x,
    int y,
    uint player,
    uint city,
    TroopType type,
    uint? hp = null,
    bool veteran = false,
    bool moved = false,
    bool attacked = false) {
    var position = new Vector2I(x, y);
    troops.SpawnTroop(position, player, city, type);
    troops.ModifyTroop(position, (ref TroopData data) => {
      if (hp is { } customHp) data.Hp = customHp;
      data.Veteran = veteran;
      data.Moved = moved;
      data.Attacked = attacked;
    });
  }

  private static GameStatePacket PackState(
    ulong gameId,
    Grid grid,
    TroopManager troops,
    List<GamePlayerData> players,
    uint currentPlayer = 1) {
    var cells = (int)(grid.Size * grid.Size);
    var tileRaw = new ulong[cells];
    var troopRaw = new uint[cells];
    for (var i = 0u; i < cells; i++) {
      tileRaw[i] = grid[i].Raw;
      troopRaw[i] = troops[i].Raw;
    }

    return new GameStatePacket {
      Result = GameActionResult.Ok,
      GameId = gameId,
      WorldSize = grid.Size,
      Turn = 3,
      CurrentPlayer = currentPlayer,
      MaxTurns = 30,
      Over = false,
      Winner = 0,
      Players = players,
      Tiles = tileRaw,
      Troops = troopRaw,
    };
  }

  private static TroopManager CreateInitializedTroopManager(uint size) {
    var troops = new TroopManager(size);
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    return troops;
  }

  private static void CollectNodes<T>(Node root, List<T> results) where T : Node {
    if (root is T match) results.Add(match);
    foreach (var child in root.GetChildren()) {
      CollectNodes(child, results);
    }
  }

  [Test]
  public void TestDenseStressBoardRenderingElevationsAndAllEntities() {
    const uint worldSize = 11;
    var grid = new Grid(worldSize);
    var troops = CreateInitializedTroopManager(worldSize);

    // Base fill with alternating biome Field tiles
    for (var y = 0; y < worldSize; y++) {
      for (var x = 0; x < worldSize; x++) {
        var biome = ((x + y) & 1) == 0 ? TribeType.Elyrion : TribeType.Imperius;
        SetTile(grid, x, y, TileKind.Field, owner: 0, biome: biome);
      }
    }

    // Row 0: Water & Ocean terrain, resources, Port, WaterTemple, Ocean Temple, Bridge, Ruins
    SetTile(grid, 0, 0, TileKind.Water, owner: 1, city: 1);
    SetTile(grid, 1, 0, TileKind.Water, owner: 1, modifier: (int)WaterTileModifier.Fish, city: 1);
    SetTile(grid, 2, 0, TileKind.Water, owner: 1, modifier: (int)WaterTileModifier.Star, city: 1);
    SetTile(grid, 3, 0, TileKind.Water, owner: 1, building: (int)WaterTileBuilding.Port, city: 1);
    SetTile(grid, 4, 0, TileKind.Water, owner: 1, building: (int)WaterTileBuilding.Temple, city: 1);
    SetTile(grid, 5, 0, TileKind.Water, owner: 0, ruin: true);
    var bridgeTile = new Tile(TileKind.Water) { Owner = 1, Roads = true };
    bridgeTile.SetCustomData(new BridgeData { Direction = BridgeDirection.Horizontal });
    grid[new Vector2I(6, 0)] = bridgeTile;
    SetTile(grid, 7, 0, TileKind.Ocean, owner: 0);
    SetTile(grid, 8, 0, TileKind.Ocean, owner: 0, modifier: (int)OceanTileModifier.Star);
    SetTile(grid, 9, 0, TileKind.Ocean, owner: 1, building: (int)OceanTileBuilding.Temple, city: 1);
    SetTile(grid, 10, 0, TileKind.Ocean, owner: 0, modifier: (int)OceanTileModifier.Fish, ruin: true);

    // Row 1: Cities & Villages (walled capital, normal city, connected city, neutral village, enemy walled city)
    SetCity(grid, 1, 1, cityId: 1, owner: 1, level: 3, population: 2, wall: true, capital: true, forge: true, parks: 1, troops: 3);
    SetTile(grid, 2, 1, TileKind.Field, owner: 1, city: 1, roads: true);
    SetCity(grid, 3, 1, cityId: 2, owner: 1, level: 2, population: 1, wall: false, capital: false, connected: false, troops: 1);
    SetCity(grid, 5, 1, cityId: 3, owner: 1, level: 2, population: 1, wall: false, capital: false, connected: true, troops: 1);
    SetTile(grid, 6, 1, TileKind.Water, owner: 1, building: (int)WaterTileBuilding.Port, city: 3);
    SetCity(grid, 7, 1, cityId: 4, owner: 0, level: 0);
    SetCity(grid, 9, 1, cityId: 5, owner: 2, level: 3, population: 0, wall: true, capital: true, troops: 2);

    // Row 2: Field resources, buildings, Market, Temple, Farm+Road, Ruin
    SetTile(grid, 0, 2, TileKind.Field, owner: 1, modifier: (int)FieldTileModifier.Fruit, city: 1);
    SetTile(grid, 1, 2, TileKind.Field, owner: 1, modifier: (int)FieldTileModifier.Crop, city: 1);
    SetTile(grid, 2, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Farm, city: 1, roads: true);
    SetTile(grid, 3, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Windmill, city: 1);
    SetTile(grid, 4, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Sawmill, city: 1, roads: true);
    SetTile(grid, 5, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Forge, city: 1);
    SetTile(grid, 6, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Market, city: 1);
    SetTile(grid, 7, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Temple, city: 1);
    SetTile(grid, 8, 2, TileKind.Field, owner: 0, ruin: true);
    SetTile(grid, 9, 2, TileKind.Field, owner: 2, biome: TribeType.Imperius, building: (int)FieldTileBuilding.Farm, city: 5);

    // Row 3: Forest resources, Sanctuary (Building = 3), LumberHut, ForestTemple, Roads through Forest, Ruin
    SetTile(grid, 0, 3, TileKind.Forest, owner: 1, modifier: (int)ForestTileModifier.Animal, city: 1);
    SetTile(grid, 1, 3, TileKind.Forest, owner: 1, building: 3, city: 1);
    SetTile(grid, 2, 3, TileKind.Forest, owner: 1, building: (int)ForestTileBuilding.LumberHut, city: 1);
    SetTile(grid, 3, 3, TileKind.Forest, owner: 1, building: (int)ForestTileBuilding.Temple, city: 1);
    SetTile(grid, 4, 3, TileKind.Forest, owner: 1, city: 1, roads: true);
    SetTile(grid, 5, 3, TileKind.Forest, owner: 1, city: 1, roads: true);
    SetTile(grid, 6, 3, TileKind.Forest, owner: 0, modifier: (int)ForestTileModifier.Animal, ruin: true);
    SetTile(grid, 7, 3, TileKind.Forest, owner: 2, biome: TribeType.Imperius, building: 3, city: 5);
    SetTile(grid, 8, 3, TileKind.Forest, owner: 1, building: (int)ForestTileBuilding.LumberHut, city: 2, roads: true);

    // Row 4: Mountain resources, Mine, MountainTemple, Ruin, diagonal road hub
    SetTile(grid, 0, 4, TileKind.Mountain, owner: 1, modifier: (int)MountainTileModifier.Ore, city: 1);
    SetTile(grid, 1, 4, TileKind.Mountain, owner: 1, building: (int)MountainTileBuilding.Mine, city: 1);
    SetTile(grid, 2, 4, TileKind.Mountain, owner: 1, building: (int)MountainTileBuilding.Temple, city: 1);
    SetTile(grid, 3, 4, TileKind.Mountain, owner: 1, modifier: (int)MountainTileModifier.Ore, city: 1);
    SetTile(grid, 4, 4, TileKind.Field, owner: 1, city: 1, roads: true);
    SetTile(grid, 5, 4, TileKind.Mountain, owner: 2, biome: TribeType.Imperius, building: (int)MountainTileBuilding.Mine, city: 5);
    SetTile(grid, 6, 4, TileKind.Mountain, owner: 2, biome: TribeType.Imperius, building: (int)MountainTileBuilding.Temple, city: 5);
    SetTile(grid, 7, 4, TileKind.Mountain, owner: 0, ruin: true);

    // Row 5: Cardinal & diagonal road links + extra biome variations
    SetTile(grid, 3, 5, TileKind.Field, owner: 1, city: 1, roads: true);
    SetTile(grid, 4, 5, TileKind.Field, owner: 1, city: 1, roads: true);
    SetTile(grid, 5, 5, TileKind.Forest, owner: 1, city: 1, roads: true);
    SetTile(grid, 6, 5, TileKind.Field, owner: 1, city: 1, roads: true);
    SetTile(grid, 7, 5, TileKind.Field, owner: 1, biome: TribeType.Bardur, city: 1);
    SetTile(grid, 8, 5, TileKind.Forest, owner: 1, biome: TribeType.Bardur, city: 1);
    SetTile(grid, 9, 5, TileKind.Forest, owner: 1, biome: TribeType.Kickoo, city: 1);
    SetTile(grid, 10, 5, TileKind.Field, owner: 1, biome: TribeType.Oumaji, city: 1);

    // Troops: healthy, damaged, and veteran across both players on every key terrain/building
    SetTroop(troops, 3, 0, player: 1, city: 1, TroopType.Scout);                                   // Port (healthy)
    SetTroop(troops, 4, 0, player: 1, city: 1, TroopType.Rammer, hp: 5);                           // WaterTemple (damaged)
    SetTroop(troops, 5, 0, player: 2, city: 5, TroopType.Scout, veteran: true);                    // Water Ruin (veteran)
    SetTroop(troops, 9, 0, player: 1, city: 1, TroopType.Rammer, veteran: true);                   // Ocean Temple (veteran)
    SetTroop(troops, 1, 1, player: 1, city: 1, TroopType.Warrior, veteran: true);                  // Walled capital (veteran)
    SetTroop(troops, 3, 1, player: 1, city: 2, TroopType.Knight);                                  // Normal city without walls (healthy)
    SetTroop(troops, 5, 1, player: 1, city: 3, TroopType.MindBender, hp: 6);                       // Connected city (damaged)
    SetTroop(troops, 7, 1, player: 1, city: 1, TroopType.Rider);                                   // Neutral village (healthy)
    SetTroop(troops, 9, 1, player: 2, city: 5, TroopType.Warrior, hp: 4);                          // Enemy walled city (damaged)
    SetTroop(troops, 2, 2, player: 1, city: 1, TroopType.Catapult, hp: 4);                         // Farm + Road (damaged)
    SetTroop(troops, 6, 2, player: 1, city: 1, TroopType.Giant);                                   // Market (healthy)
    SetTroop(troops, 9, 2, player: 2, city: 5, TroopType.Knight, hp: 12, veteran: true);           // Enemy Farm (veteran)
    SetTroop(troops, 1, 3, player: 1, city: 1, TroopType.Rider, hp: 12, veteran: true);            // Forest Sanctuary (veteran)
    SetTroop(troops, 2, 3, player: 2, city: 5, TroopType.Warrior);                                 // Forest LumberHut (healthy enemy)
    SetTroop(troops, 1, 4, player: 1, city: 1, TroopType.Giant, hp: 38, veteran: true);            // Mountain Mine (veteran)
    SetTroop(troops, 2, 4, player: 2, city: 5, TroopType.Catapult);                                // Mountain Temple (healthy enemy)
    SetTroop(troops, 3, 4, player: 2, city: 5, TroopType.MindBender);                              // Mountain Ore (healthy enemy)
    SetTroop(troops, 6, 5, player: 2, city: 5, TroopType.Rider, hp: 5);                            // Road (damaged enemy)

    var players = new List<GamePlayerData> {
      new() {
        PlayerId = 1,
        AccountId = 101,
        Name = "Alice",
        Tribe = (uint)TribeType.Elyrion,
        Stars = 50,
        Score = 500,
        Alive = true,
        ResearchedTechs = ["forest_magic", "climbing", "navigation", "roads", "aquatism"],
      },
      new() {
        PlayerId = 2,
        AccountId = 102,
        Name = "Bob",
        Tribe = (uint)TribeType.Imperius,
        Stars = 20,
        Score = 400,
        Alive = true,
        ResearchedTechs = ["organization"],
      },
    };

    var packet = PackState(gameId: 201, grid, troops, players, currentPlayer: 1);
    var state = new ClientGameState();
    state.LoadState(packet, myAccountId: 101);

    var host = new Node3D();
    TestScene.AddChild(host);
    try {
      var board = new BoardRenderer();
      var camera = new IsometricCamera();
      var hud = new GameHud();
      host.AddChild(board);
      host.AddChild(camera);
      host.AddChild(hud);

      // Verify exact elevation constants
      BoardRenderer.LAND_TOP_Y.ShouldBe(0.25f);
      BoardRenderer.WATER_TOP_Y.ShouldBe(0.09f);
      BoardRenderer.OCEAN_TOP_Y.ShouldBe(0.02f);

      board.RenderFull(state);
      board.RefreshTiles(state, [
        grid.GridPositionToIndex(1, 1),
        grid.GridPositionToIndex(1, 3),
        grid.GridPositionToIndex(3, 0),
        grid.GridPositionToIndex(9, 0),
        grid.GridPositionToIndex(4, 3),
      ]);

      // Verify TryGetTileSurfaceY across all terrain kinds and out-of-bounds positions
      board.TryGetTileSurfaceY(new Vector2I(0, 2), out var fieldY).ShouldBeTrue();
      fieldY.ShouldBe(BoardRenderer.LAND_TOP_Y);
      board.TryGetTileSurfaceY(new Vector2I(1, 3), out var forestY).ShouldBeTrue();
      forestY.ShouldBe(BoardRenderer.LAND_TOP_Y);
      board.TryGetTileSurfaceY(new Vector2I(1, 4), out var mountainY).ShouldBeTrue();
      mountainY.ShouldBe(BoardRenderer.LAND_TOP_Y);
      board.TryGetTileSurfaceY(new Vector2I(1, 1), out var villageY).ShouldBeTrue();
      villageY.ShouldBe(BoardRenderer.LAND_TOP_Y);
      board.TryGetTileSurfaceY(new Vector2I(3, 0), out var waterY).ShouldBeTrue();
      waterY.ShouldBe(BoardRenderer.WATER_TOP_Y);
      board.TryGetTileSurfaceY(new Vector2I(9, 0), out var oceanY).ShouldBeTrue();
      oceanY.ShouldBe(BoardRenderer.OCEAN_TOP_Y);
      board.TryGetTileSurfaceY(new Vector2I(-1, 0), out _).ShouldBeFalse();
      board.TryGetTileSurfaceY(new Vector2I(11, 11), out _).ShouldBeFalse();

      // Highlights (attack pulsing markers, Mind Bender convert reticle, naval embark/disembark)
      var riderPosition = new Vector2I(1, 3);
      var attackTargets = state.GetAttackableTargets(riderPosition);
      attackTargets.ShouldNotBeEmpty();
      board.UpdateHighlights(state, riderPosition, state.GetReachableTiles(riderPosition), attackTargets);
      board.SetHoveredTile(new Vector2I(2, 3));

      var mindBenderPosition = new Vector2I(5, 1);
      board.UpdateHighlights(state, mindBenderPosition, state.GetReachableTiles(mindBenderPosition), state.GetAttackableTargets(mindBenderPosition));

      var scoutPosition = new Vector2I(3, 0);
      board.UpdateHighlights(state, scoutPosition, state.GetReachableTiles(scoutPosition), state.GetAttackableTargets(scoutPosition));

      // Re-apply Rider highlights so pulsing attack markers are active during _Process
      board.UpdateHighlights(state, riderPosition, state.GetReachableTiles(riderPosition), attackTargets);
      board.AnimateTroopMove(new Vector2I(3, 1), new Vector2I(4, 1));
      board.AnimateCombat(riderPosition, new Vector2I(2, 3), damageToDefender: 6, damageToAttacker: 2, defenderKilled: false);
      board.SpawnFloatingText(riderPosition, "+1 Star", Colors.Gold);
      board._Process(0.016);

      // Camera bounds and focusing across land, mountain, water, and ocean tiles
      camera.ConfigureBounds(state.WorldSize, BoardRenderer.TILE_SIZE);
      camera.FocusOnTile(new Vector2I(0, 2), instant: true);
      camera.FocusOnTile(new Vector2I(1, 4), instant: true);
      camera.FocusOnTile(new Vector2I(3, 0), instant: true);
      camera.FocusOnTile(new Vector2I(9, 0), instant: true);

      // HUD refresh across dense tile types
      hud.RefreshState(state, new Vector2I(1, 1), new Vector2I(1, 3), null);
      hud.RefreshState(state, new Vector2I(6, 2), new Vector2I(3, 0), null);
      hud.RefreshState(state, new Vector2I(9, 0), new Vector2I(4, 0), null);
    }
    finally {
      host.QueueFree();
    }
  }

  [Test]
  public void TestElyrionTechTreeOverlayAndHudNextUnit() {
    const uint worldSize = 11;
    var grid = new Grid(worldSize);
    var troops = CreateInitializedTroopManager(worldSize);

    for (var y = 0; y < worldSize; y++) {
      for (var x = 0; x < worldSize; x++) {
        SetTile(grid, x, y, TileKind.Field, owner: 0, biome: TribeType.Elyrion);
      }
    }

    // Elyrion unoccupied capital (city 1), owned Forest+Animal, empty owned Forest, Market, Port
    SetCity(grid, 3, 3, cityId: 1, owner: 1, level: 3, population: 1, wall: false, capital: true, troops: 0);
    SetTile(grid, 2, 3, TileKind.Forest, owner: 1, modifier: (int)ForestTileModifier.Animal, city: 1);
    SetTile(grid, 4, 3, TileKind.Forest, owner: 1, city: 1);
    SetTile(grid, 3, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Market, city: 1);
    SetTile(grid, 4, 2, TileKind.Water, owner: 1, building: (int)WaterTileBuilding.Port, city: 1);

    // Walled city (city 3) owns a separate Sanctuary forest so city 1's empty forest can still build Sanctuary
    SetCity(grid, 3, 5, cityId: 3, owner: 1, level: 3, population: 0, wall: true, capital: false, troops: 1);
    SetTile(grid, 2, 5, TileKind.Forest, owner: 1, building: 3, city: 3);

    // Imperius opponent capital
    SetCity(grid, 8, 8, cityId: 2, owner: 2, level: 1, capital: true, troops: 0);

    // Three unacted Elyrion units in row-major grid order (leaving capital unoccupied)
    var unitOne = new Vector2I(1, 1);    // index 12
    var unitTwo = new Vector2I(6, 3);    // index 39
    var unitThree = new Vector2I(3, 5);  // index 58
    SetTroop(troops, unitOne.X, unitOne.Y, player: 1, city: 1, TroopType.Warrior);
    SetTroop(troops, unitTwo.X, unitTwo.Y, player: 1, city: 1, TroopType.Warrior);
    SetTroop(troops, unitThree.X, unitThree.Y, player: 1, city: 3, TroopType.Rider);

    var elyrionPlayer = new GamePlayerData {
      PlayerId = 1,
      AccountId = 101,
      Name = "Alice",
      Tribe = (uint)TribeType.Elyrion,
      Stars = 50,
      Score = 250,
      Alive = true,
      ResearchedTechs = ["forest_magic"],
    };
    var imperiusPlayer = new GamePlayerData {
      PlayerId = 2,
      AccountId = 102,
      Name = "Bob",
      Tribe = (uint)TribeType.Imperius,
      Stars = 5,
      Score = 100,
      Alive = true,
      ResearchedTechs = ["organization"],
    };

    var packet = PackState(gameId: 202, grid, troops, [elyrionPlayer, imperiusPlayer], currentPlayer: 1);
    var state = new ClientGameState();
    state.LoadState(packet, myAccountId: 101);

    // Verify Elyrion tech tree overrides in ClientGameState
    var techs = state.GetTechTreeForMe();
    techs.Count.ShouldBe(25);
    var forestMagic = techs.Single(t => t.Id == "forest_magic");
    forestMagic.Name.ShouldBe("Forest Magic");
    forestMagic.Researched.ShouldBeTrue();
    var sanctuary = techs.Single(t => t.Id == "sanctuary");
    sanctuary.Name.ShouldBe("Sanctuary");
    sanctuary.CanResearch.ShouldBeTrue();
    sanctuary.CanAfford.ShouldBeTrue();
    techs.Single(t => t.Id == "dragon_taming").Name.ShouldBe("Dragon Taming");
    techs.Any(t => t.Id == "hunting").ShouldBeFalse();
    techs.Any(t => t.Id == "forestry").ShouldBeFalse();
    techs.Any(t => t.Id == "chivalry").ShouldBeFalse();

    // Verify Next Unit deterministic cycling across all unacted units
    state.HasUnactedUnits().ShouldBeTrue();
    var first = state.FindNextUnactedUnit(null);
    first.ShouldBe(unitOne);
    var second = state.FindNextUnactedUnit(first);
    second.ShouldBe(unitTwo);
    var third = state.FindNextUnactedUnit(second);
    third.ShouldBe(unitThree);
    state.FindNextUnactedUnit(third).ShouldBe(unitOne);

    var host = new Node3D();
    TestScene.AddChild(host);
    try {
      // Mount TechTreeOverlay directly and validate rendered labels & Sanctuary button press
      var overlay = new TechTreeOverlay();
      host.AddChild(overlay);
      string? requestedTech = null;
      overlay.OnResearchRequested += techId => requestedTech = techId;
      overlay.Open(state);

      var overlayLabels = new List<Label>();
      CollectNodes(overlay, overlayLabels);
      overlayLabels.Any(label => label.Text.Contains("Forest Magic")).ShouldBeTrue();
      overlayLabels.Any(label => label.Text.Contains("Sanctuary")).ShouldBeTrue();
      overlayLabels.Any(label => label.Text.Contains("Dragon Taming")).ShouldBeTrue();
      overlayLabels.Any(label => label.Text.Contains("Hunting", StringComparison.OrdinalIgnoreCase)).ShouldBeFalse();
      overlayLabels.Any(label => label.Text.Contains("Forestry", StringComparison.OrdinalIgnoreCase)).ShouldBeFalse();
      overlayLabels.Any(label => label.Text.Contains("Chivalry", StringComparison.OrdinalIgnoreCase)).ShouldBeFalse();

      var overlayButtons = new List<Button>();
      CollectNodes(overlay, overlayButtons);
      var sanctuaryButton = overlayButtons.Single(button => {
        var childLabels = new List<Label>();
        CollectNodes(button, childLabels);
        return childLabels.Any(label => label.Text.Contains("Sanctuary"));
      });
      sanctuaryButton.Disabled.ShouldBeFalse();
      sanctuaryButton.EmitSignal(BaseButton.SignalName.Pressed);
      requestedTech.ShouldBe("sanctuary");

      // Mount GameHud, verify Tech Tree toggle & labels, inspect tile types, and press Next Unit
      var hud = new GameHud();
      host.AddChild(hud);
      hud.RefreshState(state, unitThree, new Vector2I(2, 5), null);
      hud.RefreshState(state, new Vector2I(2, 5), new Vector2I(3, 2), null);
      hud.RefreshState(state, new Vector2I(3, 2), new Vector2I(4, 2), null);
      hud.RefreshState(state, new Vector2I(4, 2), unitOne, null);
      hud.RefreshState(state, unitOne, new Vector2I(3, 3), null);

      hud.ToggleTechTree(state);
      hud.IsModalOpen.ShouldBeTrue();
      var hudLabels = new List<Label>();
      CollectNodes(hud, hudLabels);
      hudLabels.Any(label => label.Text.Contains("Forest Magic")).ShouldBeTrue();
      hudLabels.Any(label => label.Text.Contains("Sanctuary")).ShouldBeTrue();
      hudLabels.Any(label => label.Text.Contains("Dragon Taming")).ShouldBeTrue();
      hudLabels.Any(label => label.Text.Contains("Hunting", StringComparison.OrdinalIgnoreCase)).ShouldBeFalse();
      hudLabels.Any(label => label.Text.Contains("Forestry", StringComparison.OrdinalIgnoreCase)).ShouldBeFalse();
      hudLabels.Any(label => label.Text.Contains("Chivalry", StringComparison.OrdinalIgnoreCase)).ShouldBeFalse();
      hud.ToggleTechTree(state);
      hud.IsModalOpen.ShouldBeFalse();

      var hudButtons = new List<Button>();
      CollectNodes(hud, hudButtons);
      var nextUnitButton = hudButtons.Single(button => button.Text.StartsWith("Next Unit", StringComparison.Ordinal));
      nextUnitButton.Disabled.ShouldBeFalse();
      nextUnitButton.Text.ShouldContain("(3)");
      var nextUnitPressed = false;
      hud.OnNextUnitPressed += () => nextUnitPressed = true;
      nextUnitButton.EmitSignal(BaseButton.SignalName.Pressed);
      nextUnitPressed.ShouldBeTrue();
    }
    finally {
      host.QueueFree();
    }

    // Audit Elyrion build and train options across tech progression
    var animalForestOptions = state.GetBuildOptions(new Vector2I(2, 3));
    animalForestOptions.Single(option => option.Type == BuildingType.Hunting).Available.ShouldBeTrue();

    state.ApplyUpdate(new GameUpdate {
      Players = [
        new GamePlayerData {
          PlayerId = 1,
          AccountId = 101,
          Name = "Alice",
          Tribe = (uint)TribeType.Elyrion,
          Stars = 50,
          Score = 250,
          Alive = true,
          ResearchedTechs = ["forest_magic", "sanctuary"],
        },
      ],
    });
    var emptyForestOptions = state.GetBuildOptions(new Vector2I(4, 3));
    emptyForestOptions.Single(option => option.Type == BuildingType.Sanctuary).Available.ShouldBeTrue();
    emptyForestOptions.Single(option => option.Type == BuildingType.LumberHut).Available.ShouldBeTrue();

    state.ApplyUpdate(new GameUpdate {
      Players = [
        new GamePlayerData {
          PlayerId = 1,
          AccountId = 101,
          Name = "Alice",
          Tribe = (uint)TribeType.Elyrion,
          Stars = 50,
          Score = 250,
          Alive = true,
          ResearchedTechs = ["forest_magic", "sanctuary", "dragon_taming"],
        },
      ],
    });
    var trainOptions = state.GetTrainOptions(new Vector2I(3, 3));
    trainOptions.Single(option => option.Type == TroopType.Knight).Available.ShouldBeTrue();
  }

  [Test]
  public void TestRegressionFixesSoundManagerAndPerformanceRuntime() {
    const uint worldSize = 11;
    var grid = new Grid(worldSize);
    var troops = CreateInitializedTroopManager(worldSize);

    for (var y = 0; y < worldSize; y++) {
      for (var x = 0; x < worldSize; x++) {
        SetTile(grid, x, y, TileKind.Field, owner: 0, biome: TribeType.Elyrion);
      }
    }

    // Elyrion capital (city 1) with Sanctuary forest, Ocean WaterTemple, and empty Ocean tile.
    SetCity(grid, 3, 3, cityId: 1, owner: 1, level: 3, population: 1, wall: true, capital: true, troops: 2);
    var sanctuaryPos = new Vector2I(2, 3);
    var oceanTemplePos = new Vector2I(4, 3);
    var emptyOceanPos = new Vector2I(3, 2);
    SetTile(grid, sanctuaryPos.X, sanctuaryPos.Y, TileKind.Forest, owner: 1,
      building: (int)ForestTileBuilding.Sanctuary, city: 1);
    SetTile(grid, oceanTemplePos.X, oceanTemplePos.Y, TileKind.Ocean, owner: 1,
      building: (int)OceanTileBuilding.Temple, city: 1);
    SetTile(grid, emptyOceanPos.X, emptyOceanPos.Y, TileKind.Ocean, owner: 1, city: 1);

    // Surround a unit at (0, 0) with impassable water so it has !Moved && !Attacked but 0 actions (trapped).
    var trappedPos = new Vector2I(0, 0);
    SetTile(grid, 1, 0, TileKind.Water);
    SetTile(grid, 0, 1, TileKind.Water);
    SetTile(grid, 1, 1, TileKind.Water);
    SetTroop(troops, trappedPos.X, trappedPos.Y, player: 1, city: 1, TroopType.Warrior);

    // One actionable Elyrion unit in open field at (6, 6).
    var freeUnitPos = new Vector2I(6, 6);
    SetTroop(troops, freeUnitPos.X, freeUnitPos.Y, player: 1, city: 1, TroopType.Warrior);

    // Imperius capital (city 2) with an empty owned forest to verify Sanctuary is hidden for non-Elyrion.
    SetCity(grid, 9, 9, cityId: 2, owner: 2, level: 2, capital: true, troops: 0);
    var imperiusForestPos = new Vector2I(8, 9);
    SetTile(grid, imperiusForestPos.X, imperiusForestPos.Y, TileKind.Forest, owner: 2,
      biome: TribeType.Imperius, city: 2);

    var players = new List<GamePlayerData> {
      new() {
        PlayerId = 1,
        AccountId = 101,
        Name = "Alice",
        Tribe = (uint)TribeType.Elyrion,
        Stars = 50,
        Score = 300,
        Alive = true,
        ResearchedTechs = ["forest_magic", "sanctuary", "fishing", "sailing", "aquatism"],
      },
      new() {
        PlayerId = 2,
        AccountId = 102,
        Name = "Bob",
        Tribe = (uint)TribeType.Imperius,
        Stars = 50,
        Score = 200,
        Alive = true,
        ResearchedTechs = ["organization", "hunting", "forestry"],
      },
    };

    // 1. ClientGameState regression checks for Elyrion (CanUnitAct, UnactedUnitCount, Ocean Port rejected).
    var elyrionState = new ClientGameState();
    elyrionState.LoadState(PackState(gameId: 301, grid, troops, players, currentPlayer: 1), myAccountId: 101);
    elyrionState.CanUnitAct(trappedPos).ShouldBeFalse();
    elyrionState.CanUnitAct(freeUnitPos).ShouldBeTrue();
    elyrionState.UnactedUnitCount.ShouldBe(1);
    elyrionState.HasUnactedUnits().ShouldBeTrue();
    elyrionState.FindNextUnactedUnit(null).ShouldBe(freeUnitPos);

    var oceanOptions = elyrionState.GetBuildOptions(emptyOceanPos);
    oceanOptions.Any(option => option.Type == BuildingType.Port).ShouldBeFalse();
    oceanOptions.Single(option => option.Type == BuildingType.WaterTemple).Available.ShouldBeTrue();

    // 2. ClientGameState regression check for non-Elyrion (Sanctuary hidden for Imperius even with forestry).
    var imperiusState = new ClientGameState();
    imperiusState.LoadState(PackState(gameId: 301, grid, troops, players, currentPlayer: 2), myAccountId: 102);
    var imperiusForestOptions = imperiusState.GetBuildOptions(imperiusForestPos);
    imperiusForestOptions.Any(option => option.Type == BuildingType.Sanctuary).ShouldBeFalse();
    imperiusForestOptions.Single(option => option.Type == BuildingType.LumberHut).Available.ShouldBeTrue();

    // 3. Runtime checks for SoundManager, BoardRenderer (MultiMesh + Label3D pool + _ExitTree), and GameHud.
    var host = new Node3D();
    TestScene.AddChild(host);
    SoundManager? sound = null;
    var originalMuted = false;
    var originalVolume = -4.0f;
    try {
      sound = new SoundManager();
      host.AddChild(sound);
      SoundManager.Instance.ShouldBe(sound);
      originalMuted = sound.Muted;
      originalVolume = sound.VolumeDb;

      var muteEvents = new List<bool>();
      sound.OnMuteChanged += muted => muteEvents.Add(muted);
      sound.Muted = false;
      sound.VolumeDb = -100f;
      sound.VolumeDb.ShouldBe(-60f);
      sound.VolumeDb = 20f;
      sound.VolumeDb.ShouldBe(6f);
      sound.VolumeDb = -4f;

      // All 17 procedural sound clips must play cleanly without throwing in headless mode.
      sound.PlayClick();
      sound.PlaySelect();
      sound.PlayMove();
      sound.PlaySplash();
      sound.PlayAttack();
      sound.PlayKill();
      sound.PlayConvert();
      sound.PlayBuild();
      sound.PlayTrain();
      sound.PlayTech();
      sound.PlayCapture();
      sound.PlayLevelUp();
      sound.PlayRuin();
      sound.PlayYourTurn();
      sound.PlayError();
      sound.PlayVictory();
      sound.PlayDefeat();

      sound.Muted = true;
      muteEvents.ShouldContain(true);
      sound.PlayClick();
      sound.Muted = false;
      muteEvents.ShouldContain(false);

      // BoardRenderer MultiMesh batching, Label3D pooling across refreshes, and _ExitTree cleanup.
      var board = new BoardRenderer();
      host.AddChild(board);
      board.RenderFull(elyrionState);

      var multiMeshes = new List<MultiMeshInstance3D>();
      CollectNodes(board, multiMeshes);
      multiMeshes.ShouldNotBeEmpty();

      var labels = new List<Label3D>();
      CollectNodes(board, labels);
      labels.ShouldNotBeEmpty();

      board.RefreshTiles(elyrionState, [
        grid.GridPositionToIndex(3, 3),
        grid.GridPositionToIndex(sanctuaryPos.X, sanctuaryPos.Y),
        grid.GridPositionToIndex(oceanTemplePos.X, oceanTemplePos.Y),
      ]);
      board.RenderFull(elyrionState);
      board.TryGetTileSurfaceY(oceanTemplePos, out var oceanY).ShouldBeTrue();
      oceanY.ShouldBe(BoardRenderer.OCEAN_TOP_Y);

      // Trigger _ExitTree() explicitly and confirm state cleanup.
      host.RemoveChild(board);
      board.TryGetTileSurfaceY(oceanTemplePos, out _).ShouldBeFalse();
      board.QueueFree();

      // GameHud RefreshHover (Sanctuary + Ocean WaterTemple) and SFX mute toggle wiring.
      var hud = new GameHud();
      host.AddChild(hud);
      hud.RefreshState(elyrionState, selectedTile: null, hoveredTile: null, hoveredAttack: null);

      hud.RefreshHover(elyrionState, selectedTile: null, hoveredTile: sanctuaryPos, hoveredAttack: null);
      var hudLabels = new List<Label>();
      CollectNodes(hud, hudLabels);
      hudLabels.Any(label => label.Text.Contains("Sanctuary", StringComparison.Ordinal)).ShouldBeTrue();

      hud.RefreshHover(elyrionState, selectedTile: null, hoveredTile: oceanTemplePos, hoveredAttack: null);
      hudLabels.Any(label => label.Text.Contains("Water Temple", StringComparison.Ordinal)).ShouldBeTrue();

      hud.RefreshHover(elyrionState, selectedTile: null, hoveredTile: null, hoveredAttack: null);

      var hudButtons = new List<Button>();
      CollectNodes(hud, hudButtons);
      var sfxButton = hudButtons.Single(button => button.Text.StartsWith("SFX:", StringComparison.Ordinal));
      sfxButton.Text.ShouldBe("SFX: On");
      sfxButton.ButtonPressed = true;
      sound.Muted.ShouldBeTrue();
      sfxButton.Text.ShouldBe("SFX: Off");
      sfxButton.ButtonPressed = false;
      sound.Muted.ShouldBeFalse();
      sfxButton.Text.ShouldBe("SFX: On");

      // Restore original persisted audio settings and verify SoundManager _ExitTree cleanup.
      sound.Muted = originalMuted;
      sound.VolumeDb = originalVolume;
      host.RemoveChild(sound);
      SoundManager.Instance.ShouldBeNull();
      sound.QueueFree();
      sound = null;
    }
    finally {
      if (sound != null) {
        sound.Muted = originalMuted;
        sound.VolumeDb = originalVolume;
      }
      host.QueueFree();
    }
  }

  [Test]
  public async Task TestVisualQaScreenshotCapture() {
    var outputDir = System.Environment.GetEnvironmentVariable("OPENPOLYTOPIA_VISUAL_QA_DIR");
    if (string.IsNullOrWhiteSpace(outputDir)) return;

    System.IO.Directory.CreateDirectory(outputDir);

    const uint worldSize = 11;
    var grid = new Grid(worldSize);
    var troops = CreateInitializedTroopManager(worldSize);

    for (var y = 0; y < worldSize; y++) {
      for (var x = 0; x < worldSize; x++) {
        var biome = ((x + y) & 1) == 0 ? TribeType.Elyrion : TribeType.Imperius;
        SetTile(grid, x, y, TileKind.Field, owner: 0, biome: biome);
      }
    }

    // Row 0: Water, Fish, Starfish, Port, WaterTemple, Water Ruin, Bridge, Ocean, Ocean Temple
    SetTile(grid, 0, 0, TileKind.Water, owner: 1, city: 1);
    SetTile(grid, 1, 0, TileKind.Water, owner: 1, modifier: (int)WaterTileModifier.Fish, city: 1);
    SetTile(grid, 2, 0, TileKind.Water, owner: 1, modifier: (int)WaterTileModifier.Star, city: 1);
    SetTile(grid, 3, 0, TileKind.Water, owner: 1, building: (int)WaterTileBuilding.Port, city: 1);
    SetTile(grid, 4, 0, TileKind.Water, owner: 1, building: (int)WaterTileBuilding.Temple, city: 1);
    SetTile(grid, 5, 0, TileKind.Water, owner: 0, ruin: true);
    var bridgeTile = new Tile(TileKind.Water) { Owner = 1, Roads = true };
    bridgeTile.SetCustomData(new BridgeData { Direction = BridgeDirection.Horizontal });
    grid[new Vector2I(6, 0)] = bridgeTile;
    SetTile(grid, 7, 0, TileKind.Ocean, owner: 0);
    SetTile(grid, 8, 0, TileKind.Ocean, owner: 0, modifier: (int)OceanTileModifier.Star);
    SetTile(grid, 9, 0, TileKind.Ocean, owner: 1, building: (int)OceanTileBuilding.Temple, city: 1);
    SetTile(grid, 10, 0, TileKind.Ocean, owner: 0, modifier: (int)OceanTileModifier.Fish, ruin: true);

    // Row 1: Cities & Villages
    SetCity(grid, 1, 1, cityId: 1, owner: 1, level: 4, population: 2, wall: true, capital: true, forge: true, parks: 2, troops: 3);
    SetTile(grid, 2, 1, TileKind.Field, owner: 1, city: 1, roads: true);
    SetCity(grid, 3, 1, cityId: 2, owner: 1, level: 2, population: 1, wall: false, capital: false, connected: true, troops: 1);
    SetCity(grid, 5, 1, cityId: 3, owner: 1, level: 2, population: 1, wall: false, capital: false, connected: true, troops: 1);
    SetTile(grid, 6, 1, TileKind.Water, owner: 1, building: (int)WaterTileBuilding.Port, city: 3);
    SetCity(grid, 7, 1, cityId: 4, owner: 0, level: 0);
    SetCity(grid, 9, 1, cityId: 5, owner: 2, level: 3, population: 1, wall: true, capital: true, troops: 2);

    // Row 2: Field buildings & diagonal road connections
    SetTile(grid, 0, 2, TileKind.Field, owner: 1, modifier: (int)FieldTileModifier.Fruit, city: 1);
    SetTile(grid, 1, 2, TileKind.Field, owner: 1, modifier: (int)FieldTileModifier.Crop, city: 1);
    SetTile(grid, 2, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Farm, city: 1, roads: true);
    SetTile(grid, 3, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Windmill, city: 1);
    SetTile(grid, 4, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Sawmill, city: 1, roads: true);
    SetTile(grid, 5, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Forge, city: 1);
    SetTile(grid, 6, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Market, city: 1);
    SetTile(grid, 7, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Temple, city: 1);
    SetTile(grid, 8, 2, TileKind.Field, owner: 0, ruin: true);
    SetTile(grid, 9, 2, TileKind.Field, owner: 2, biome: TribeType.Imperius, building: (int)FieldTileBuilding.Farm, city: 5);

    // Row 3: Forests, Sanctuary, LumberHut, ForestTemple, Diagonal Forest Roads
    SetTile(grid, 0, 3, TileKind.Forest, owner: 1, modifier: (int)ForestTileModifier.Animal, city: 1);
    SetTile(grid, 1, 3, TileKind.Forest, owner: 1, building: (int)ForestTileBuilding.Sanctuary, city: 1);
    SetTile(grid, 2, 3, TileKind.Forest, owner: 1, building: (int)ForestTileBuilding.LumberHut, city: 1);
    SetTile(grid, 3, 3, TileKind.Forest, owner: 1, building: (int)ForestTileBuilding.Temple, city: 1, roads: true);
    SetTile(grid, 4, 3, TileKind.Forest, owner: 1, city: 1, roads: true);
    SetTile(grid, 5, 3, TileKind.Forest, owner: 1, city: 1, roads: true);
    SetTile(grid, 6, 3, TileKind.Forest, owner: 0, modifier: (int)ForestTileModifier.Animal, ruin: true);
    SetTile(grid, 8, 3, TileKind.Forest, owner: 1, building: (int)ForestTileBuilding.LumberHut, city: 2, roads: true);

    // Row 4: Mountains, Mine, MountainTemple, Diagonal Road Hub
    SetTile(grid, 0, 4, TileKind.Mountain, owner: 1, modifier: (int)MountainTileModifier.Ore, city: 1);
    SetTile(grid, 1, 4, TileKind.Mountain, owner: 1, building: (int)MountainTileBuilding.Mine, city: 1);
    SetTile(grid, 2, 4, TileKind.Mountain, owner: 1, building: (int)MountainTileBuilding.Temple, city: 1);
    SetTile(grid, 3, 4, TileKind.Mountain, owner: 1, modifier: (int)MountainTileModifier.Ore, city: 1);
    SetTile(grid, 4, 4, TileKind.Field, owner: 1, city: 1, roads: true);
    SetTile(grid, 5, 4, TileKind.Mountain, owner: 2, biome: TribeType.Imperius, building: (int)MountainTileBuilding.Mine, city: 5);
    SetTile(grid, 6, 4, TileKind.Mountain, owner: 2, biome: TribeType.Imperius, building: (int)MountainTileBuilding.Temple, city: 5);

    // Row 5: Diagonal roads & extra biomes
    SetTile(grid, 3, 5, TileKind.Field, owner: 1, city: 1, roads: true);
    SetTile(grid, 4, 5, TileKind.Field, owner: 1, city: 1, roads: true);
    SetTile(grid, 5, 5, TileKind.Forest, owner: 1, city: 1, roads: true);
    SetTile(grid, 6, 5, TileKind.Field, owner: 1, city: 1, roads: true);
    SetTile(grid, 7, 5, TileKind.Field, owner: 1, biome: TribeType.Bardur, city: 1);
    SetTile(grid, 8, 5, TileKind.Forest, owner: 1, biome: TribeType.Bardur, city: 1);
    SetTile(grid, 9, 5, TileKind.Forest, owner: 1, biome: TribeType.Kickoo, city: 1);
    SetTile(grid, 10, 5, TileKind.Field, owner: 1, biome: TribeType.Oumaji, city: 1);

    // Units placed across walled cities, normal cities, forests, mountains, ports, water temples, and roads
    SetTroop(troops, 3, 0, player: 1, city: 1, TroopType.Scout);
    SetTroop(troops, 4, 0, player: 1, city: 1, TroopType.Rammer, hp: 7);
    SetTroop(troops, 9, 0, player: 1, city: 1, TroopType.Rammer, veteran: true);
    SetTroop(troops, 1, 1, player: 1, city: 1, TroopType.Warrior, veteran: true);
    SetTroop(troops, 3, 1, player: 1, city: 2, TroopType.Knight);
    SetTroop(troops, 5, 1, player: 1, city: 3, TroopType.MindBender, hp: 7);
    SetTroop(troops, 9, 1, player: 2, city: 5, TroopType.Warrior, hp: 6);
    SetTroop(troops, 2, 2, player: 1, city: 1, TroopType.Catapult, hp: 8);
    SetTroop(troops, 6, 2, player: 1, city: 1, TroopType.Giant);
    SetTroop(troops, 1, 3, player: 1, city: 1, TroopType.Rider, hp: 12, veteran: true);
    SetTroop(troops, 2, 3, player: 2, city: 5, TroopType.Warrior);
    SetTroop(troops, 1, 4, player: 1, city: 1, TroopType.Giant, hp: 38, veteran: true);
    SetTroop(troops, 2, 4, player: 2, city: 5, TroopType.Catapult);
    SetTroop(troops, 4, 4, player: 1, city: 1, TroopType.Warrior);

    var players = new List<GamePlayerData> {
      new() {
        PlayerId = 1,
        AccountId = 101,
        Name = "Alice",
        Tribe = (uint)TribeType.Elyrion,
        Stars = 50,
        Score = 1250,
        Alive = true,
        ResearchedTechs = ["forest_magic"],
      },
      new() {
        PlayerId = 2,
        AccountId = 102,
        Name = "Bob",
        Tribe = (uint)TribeType.Imperius,
        Stars = 20,
        Score = 840,
        Alive = true,
        ResearchedTechs = ["organization"],
      },
    };

    var state = new ClientGameState();
    state.LoadState(PackState(gameId: 401, grid, troops, players, currentPlayer: 1), myAccountId: 101);

    var host = new Node3D();
    TestScene.AddChild(host);
    try {
      var board = new BoardRenderer();
      var camera = new IsometricCamera();
      var hud = new GameHud();
      host.AddChild(board);
      host.AddChild(camera);
      host.AddChild(hud);

      camera.ConfigureBounds(state.WorldSize, BoardRenderer.TILE_SIZE);
      camera.SetProcess(false);
      board.RenderFull(state);

      // Shot 1: Full 3D board overview + HUD
      var selected = new Vector2I(1, 3);
      var reachable = state.GetReachableTiles(selected);
      var targets = state.GetAttackableTargets(selected);
      board.UpdateHighlights(state, selected, reachable, targets);
      hud.RefreshState(state, selected, new Vector2I(2, 3), targets.Count > 0 ? targets[0] : null, reachable);
      hud.UpdateClock(1, 1, 86_000_000, true, false);
      camera.FocusOnTile(new Vector2I(4, 3), instant: true);
      camera.Camera.Size = 12.8f;

      DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
      await WaitFramesAsync(3);
      SaveViewportScreenshot(System.IO.Path.Combine(outputDir, "board_overview.png"));

      // Shot 2: Zoomed-in close-up of units on cities, forests, mountains, ports, and diagonal roads
      camera.FocusOnTile(new Vector2I(2, 2), instant: true);
      camera.Camera.Size = 4.8f;
      board.UpdateHighlights(state, null, [], []);
      hud.RefreshState(state, null, new Vector2I(1, 1), null);

      await WaitFramesAsync(3);
      SaveViewportScreenshot(System.IO.Path.Combine(outputDir, "board_closeup.png"));

      // Shot 3: Elyrion TechTreeOverlay open
      hud.ToggleTechTree(state);
      hud.IsModalOpen.ShouldBeTrue();

      await WaitFramesAsync(3);
      SaveViewportScreenshot(System.IO.Path.Combine(outputDir, "tech_tree.png"));

      // Shot 4: Live Fog of War board (5x5 explored clearing around capital + 3D clouds + Strategic 2D Minimap)
      hud.ToggleTechTree(state);
      hud.IsModalOpen.ShouldBeFalse();

      var fogGrid = new Grid(worldSize);
      var fogTroops = CreateInitializedTroopManager(worldSize);
      for (var y = 0; y < worldSize; y++) {
        for (var x = 0; x < worldSize; x++) {
          SetTile(fogGrid, x, y, TileKind.Field, owner: 0, biome: TribeType.Elyrion);
        }
      }
      var fogCapital = new Vector2I(3, 3);
      SetCity(fogGrid, fogCapital.X, fogCapital.Y, cityId: 1, owner: 1, level: 3, population: 2, wall: true, capital: true, troops: 2);
      SetTile(fogGrid, 2, 2, TileKind.Forest, owner: 1, building: (int)ForestTileBuilding.Sanctuary, city: 1);
      SetTile(fogGrid, 3, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Farm, city: 1, roads: true);
      SetTile(fogGrid, 4, 2, TileKind.Water, owner: 1, building: (int)WaterTileBuilding.Port, city: 1);
      SetTile(fogGrid, 5, 2, TileKind.Water, owner: 0, modifier: (int)WaterTileModifier.Fish);
      SetTile(fogGrid, 2, 3, TileKind.Forest, owner: 1, modifier: (int)ForestTileModifier.Animal, city: 1);
      SetTile(fogGrid, 4, 3, TileKind.Field, owner: 1, city: 1, roads: true);
      SetTile(fogGrid, 2, 4, TileKind.Mountain, owner: 1, modifier: (int)MountainTileModifier.Ore, city: 1);
      SetTile(fogGrid, 3, 4, TileKind.Forest, owner: 1, building: (int)ForestTileBuilding.LumberHut, city: 1);
      SetTile(fogGrid, 4, 4, TileKind.Field, owner: 1, modifier: (int)FieldTileModifier.Fruit, city: 1);
      SetTile(fogGrid, 5, 4, TileKind.Field, owner: 0, ruin: true);
      SetCity(fogGrid, 9, 9, cityId: 2, owner: 2, level: 1, capital: true, troops: 1);

      SetTroop(fogTroops, fogCapital.X, fogCapital.Y, player: 1, city: 1, TroopType.Warrior, veteran: true);
      SetTroop(fogTroops, 4, 3, player: 1, city: 1, TroopType.Rider);
      SetTroop(fogTroops, 4, 2, player: 1, city: 1, TroopType.Scout);
      SetTroop(fogTroops, 9, 9, player: 2, city: 2, TroopType.Archer);

      var fogMask = BuildSquareFogMask(worldSize, fogCapital, radius: 2);
      var fogPacket = PackState(gameId: 402, fogGrid, fogTroops, players, currentPlayer: 1);
      fogPacket.FogMask = fogMask;
      var fogState = new ClientGameState();
      fogState.LoadState(fogPacket, myAccountId: 101);

      board.RenderFull(fogState);
      var fogSelected = new Vector2I(4, 3);
      var fogReachable = fogState.GetReachableTiles(fogSelected);
      board.UpdateHighlights(fogState, fogSelected, fogReachable, fogState.GetAttackableTargets(fogSelected));
      hud.RefreshState(fogState, fogSelected, new Vector2I(7, 7), null, fogReachable);
      hud.ToggleMinimap();
      camera.FocusOnTile(new Vector2I(4, 4), instant: true);
      camera.Camera.Size = 11.2f;

      await WaitFramesAsync(3);
      SaveViewportScreenshot(System.IO.Path.Combine(outputDir, "board_fog_minimap.png"));

      // Shot 5: Wave 2.5 2-Card City Level-Up Reward Modal over the live 3D board
      hud.ToggleMinimap();
      board.RenderFull(state);
      camera.FocusOnTile(new Vector2I(2, 2), instant: true);
      camera.Camera.Size = 5.4f;
      hud.RefreshState(state, new Vector2I(1, 1), new Vector2I(1, 1), null);
      hud.ShowCityRewardModal(new Vector2I(1, 1), "Thalia", level: 2);
      hud.IsModalOpen.ShouldBeTrue();

      await WaitFramesAsync(3);
      SaveViewportScreenshot(System.IO.Path.Combine(outputDir, "wave25_city_reward.png"));

      // Shot 6: Wave 2.5 Map Ping 3D Beacons + In-Game Chat Panel + Tile Action buttons
      hud.CloseCityRewardModal();
      hud.IsModalOpen.ShouldBeFalse();
      var techPlayers = new List<GamePlayerData> {
        new() {
          PlayerId = 1,
          AccountId = 101,
          Name = "Alice",
          Tribe = (uint)TribeType.Imperius,
          Stars = 50,
          Score = 1250,
          Alive = true,
          ResearchedTechs = ["organization", "riding", "free_spirit", "chivalry", "climbing", "hunting", "forestry", "spiritualism", "farming", "construction"],
        },
        players[1],
      };
      var pingState = new ClientGameState();
      pingState.LoadState(PackState(gameId: 403, grid, troops, techPlayers, currentPlayer: 1), myAccountId: 101);
      board.RenderFull(pingState);
      camera.FocusOnTile(new Vector2I(3, 2), instant: true);
      camera.Camera.Size = 6.2f;
      board.SpawnMapPing(new Vector2I(2, 2), new Color(0.24f, 0.88f, 1.0f), 0);
      board.SpawnMapPing(new Vector2I(3, 1), new Color(1.0f, 0.42f, 0.24f), 1);
      hud.RefreshState(pingState, new Vector2I(2, 2), new Vector2I(2, 2), null);
      hud.AddChatMessage("Alice", "Watch the central bridge!", new Color(0.26f, 0.62f, 0.98f));
      hud.AddChatMessage("Bob", "Sending reinforcements north.", new Color(0.95f, 0.34f, 0.34f));
      hud.AddChatMessage("Alice", "Pinged the farm & city.", new Color(0.26f, 0.62f, 0.98f));

      var visualButtons = new List<Button>();
      CollectNodes(hud, visualButtons);
      var chatToggleButton = visualButtons.Single(b => b.Text.StartsWith("Chat", StringComparison.Ordinal));
      chatToggleButton.ButtonPressed = true;

      await WaitFramesAsync(3);
      SaveViewportScreenshot(System.IO.Path.Combine(outputDir, "wave25_ping_chat.png"));

      // Shot 7: Wave 3 Diplomacy & Teams drawer + Embassy pennant house + team rings/badges
      chatToggleButton.ButtonPressed = false;
      var w3Grid = new Grid(worldSize);
      var w3Troops = CreateInitializedTroopManager(worldSize);
      for (var y = 0; y < worldSize; y++) {
        for (var x = 0; x < worldSize; x++) {
          SetTile(w3Grid, x, y, TileKind.Field, owner: 0, biome: x < 5 ? TribeType.Elyrion : TribeType.Imperius);
        }
      }
      SetCity(w3Grid, 2, 2, cityId: 1, owner: 1, level: 3, population: 1, wall: true, capital: true, troops: 2);
      SetCity(w3Grid, 2, 5, cityId: 2, owner: 2, level: 2, population: 1, capital: true, troops: 1);
      SetCity(w3Grid, 5, 2, cityId: 3, owner: 3, level: 3, population: 1, wall: true, capital: true, troops: 1);
      SetCity(w3Grid, 6, 4, cityId: 4, owner: 4, level: 3, population: 2, wall: true, capital: true, troops: 1);
      SetTile(w3Grid, 3, 2, TileKind.Forest, owner: 1, building: (int)ForestTileBuilding.Sanctuary, city: 1);
      SetTile(w3Grid, 4, 2, TileKind.Field, owner: 1, city: 1, roads: true);
      SetTile(w3Grid, 5, 4, TileKind.Forest, owner: 0, biome: TribeType.Imperius);

      SetTroop(w3Troops, 2, 2, player: 1, city: 1, TroopType.Warrior, veteran: true);
      SetTroop(w3Troops, 5, 4, player: 1, city: 1, TroopType.Cloak);
      SetTroop(w3Troops, 2, 5, player: 2, city: 2, TroopType.Rider);
      SetTroop(w3Troops, 5, 2, player: 3, city: 3, TroopType.Defender);
      SetTroop(w3Troops, 6, 4, player: 4, city: 4, TroopType.Swordsman);

      var w3Players = new List<GamePlayerData> {
        new() {
          PlayerId = 1, AccountId = 101, Name = "Alice", Tribe = (uint)TribeType.Elyrion,
          Stars = 30, Score = 1420, Alive = true, TeamId = 1,
          ResearchedTechs = ["forest_magic", "organization", "strategy", "diplomacy"],
          Embassies = [3], PeaceAllies = [3],
        },
        new() {
          PlayerId = 2, AccountId = 102, Name = "Clara", Tribe = (uint)TribeType.Oumaji,
          Stars = 18, Score = 980, Alive = true, TeamId = 1,
          ResearchedTechs = ["riding"],
        },
        new() {
          PlayerId = 3, AccountId = 103, Name = "Bob", Tribe = (uint)TribeType.Quetzali,
          Stars = 22, Score = 1150, Alive = true, TeamId = 2,
          ResearchedTechs = ["organization", "strategy", "diplomacy"],
          Embassies = [1], PeaceAllies = [1],
        },
        new() {
          PlayerId = 4, AccountId = 104, Name = "Dave", Tribe = (uint)TribeType.Vengir,
          Stars = 15, Score = 890, Alive = true, TeamId = 2,
          ResearchedTechs = ["climbing", "mining", "smithery"],
        },
      };

      var w3State = new ClientGameState();
      w3State.LoadState(PackState(gameId: 404, w3Grid, w3Troops, w3Players, currentPlayer: 1), myAccountId: 101);
      board.RenderFull(w3State);
      camera.FocusOnTile(new Vector2I(4, 3), instant: true);
      camera.Camera.Size = 7.4f;
      hud.RefreshState(w3State, new Vector2I(2, 2), new Vector2I(5, 2), null);

      visualButtons.Clear();
      CollectNodes(hud, visualButtons);
      var playersToggleButton = visualButtons.Single(b => b.Text == "Players");
      playersToggleButton.ButtonPressed = true;

      await WaitFramesAsync(3);
      SaveViewportScreenshot(System.IO.Path.Combine(outputDir, "wave3_diplomacy_teams.png"));

      // Shot 8: Wave 3 Cloak stealth translucency + purple dagger Infiltrate reticle + violet banner
      playersToggleButton.ButtonPressed = false;
      var cloakPos = new Vector2I(5, 4);
      var enemyCityPos = new Vector2I(6, 4);
      var cloakReachable = w3State.GetReachableTiles(cloakPos);
      var cloakTargets = w3State.GetAttackableTargets(cloakPos);
      var infiltrateTarget = cloakTargets.Single(t => t.Position == enemyCityPos);
      board.UpdateHighlights(w3State, cloakPos, cloakReachable, cloakTargets);
      board.SetAttackPreview(w3State, infiltrateTarget);
      hud.RefreshState(w3State, cloakPos, enemyCityPos, infiltrateTarget, cloakReachable);
      camera.FocusOnTile(new Vector2I(5, 4), instant: true);
      camera.Camera.Size = 5.0f;

      await WaitFramesAsync(3);
      SaveViewportScreenshot(System.IO.Path.Combine(outputDir, "wave3_cloak_infiltrate.png"));

      // Shot 9: Wave 4 Special Tribes showcase (Polaris Ice/IceBank/Outpost/Gaami/Mooni/Frozen,
      // Aquarion Flooded/Tridention/Crab, Cymanti Algae/Fungi/Centipede/Segment/Poisoned/Boosted)
      var w4Grid = new Grid(worldSize);
      var w4Troops = CreateInitializedTroopManager(worldSize);
      var w4Overlays = new byte[worldSize * worldSize];
      var w4Statuses = new byte[worldSize * worldSize];
      for (var y = 0; y < worldSize; y++) {
        for (var x = 0; x < worldSize; x++) {
          var biome = x <= 3 ? TribeType.Polaris : x <= 6 ? TribeType.Aquarion : TribeType.Cymanti;
          SetTile(w4Grid, x, y, TileKind.Field, owner: 0, biome: biome);
        }
      }

      // Polaris territory (left)
      SetCity(w4Grid, 2, 2, cityId: 1, owner: 1, level: 3, population: 2, wall: true, capital: true, troops: 3);
      SetTile(w4Grid, 3, 2, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Altar, city: 1, biome: TribeType.Polaris); // IceBank
      SetTile(w4Grid, 1, 3, TileKind.Water, owner: 1, building: (int)WaterTileBuilding.Outpost, city: 1, biome: TribeType.Polaris);
      SetTile(w4Grid, 2, 3, TileKind.Water, owner: 1, city: 1, biome: TribeType.Polaris);
      SetTile(w4Grid, 3, 3, TileKind.Ocean, owner: 1, city: 1, biome: TribeType.Polaris);
      w4Overlays[w4Grid.GridPositionToIndex(1, 3)] = (byte)TileOverlay.Ice;
      w4Overlays[w4Grid.GridPositionToIndex(2, 3)] = (byte)TileOverlay.Ice;
      w4Overlays[w4Grid.GridPositionToIndex(3, 3)] = (byte)TileOverlay.Ice;
      w4Overlays[w4Grid.GridPositionToIndex(2, 2)] = (byte)TileOverlay.Ice;

      SetTroop(w4Troops, 2, 3, player: 1, city: 1, TroopType.Gaami);
      SetTroop(w4Troops, 3, 3, player: 1, city: 1, TroopType.Mooni);
      SetTroop(w4Troops, 1, 2, player: 1, city: 1, TroopType.IceFortress);
      // Frozen Aquarion enemy adjacent to Gaami
      SetTroop(w4Troops, 3, 4, player: 2, city: 2, TroopType.Amphibian);
      w4Statuses[w4Grid.GridPositionToIndex(3, 4)] = (byte)TroopStatusFlags.Frozen;

      // Aquarion territory (center)
      SetCity(w4Grid, 5, 2, cityId: 2, owner: 2, level: 3, population: 1, capital: true, troops: 3);
      SetTile(w4Grid, 4, 3, TileKind.Field, owner: 2, city: 2, biome: TribeType.Aquarion);
      SetTile(w4Grid, 5, 3, TileKind.Water, owner: 2, city: 2, biome: TribeType.Aquarion);
      SetTile(w4Grid, 4, 4, TileKind.Field, owner: 2, city: 2, biome: TribeType.Aquarion);
      w4Overlays[w4Grid.GridPositionToIndex(4, 3)] = (byte)TileOverlay.Flooded;
      w4Overlays[w4Grid.GridPositionToIndex(4, 4)] = (byte)TileOverlay.Flooded;

      SetTroop(w4Troops, 4, 3, player: 2, city: 2, TroopType.Tridention);
      SetTroop(w4Troops, 5, 3, player: 2, city: 2, TroopType.Crab);

      // Cymanti territory (right)
      SetCity(w4Grid, 7, 2, cityId: 3, owner: 3, level: 3, population: 2, capital: true, troops: 4);
      SetTile(w4Grid, 6, 2, TileKind.Field, owner: 3, building: (int)FieldTileBuilding.Farm, city: 3, biome: TribeType.Cymanti); // Fungi
      SetTile(w4Grid, 7, 3, TileKind.Water, owner: 3, building: (int)WaterTileBuilding.Algae, city: 3, biome: TribeType.Cymanti);
      SetTile(w4Grid, 6, 3, TileKind.Water, owner: 3, city: 3, biome: TribeType.Cymanti);
      SetTile(w4Grid, 6, 4, TileKind.Field, owner: 3, city: 3, biome: TribeType.Cymanti);
      w4Overlays[w4Grid.GridPositionToIndex(7, 3)] = (byte)TileOverlay.Algae;
      w4Overlays[w4Grid.GridPositionToIndex(6, 3)] = (byte)TileOverlay.Algae;
      w4Overlays[w4Grid.GridPositionToIndex(6, 4)] = (byte)TileOverlay.Spores;

      SetTroop(w4Troops, 6, 3, player: 3, city: 3, TroopType.Centipede);
      SetTroop(w4Troops, 7, 3, player: 3, city: 3, TroopType.Segment);
      SetTroop(w4Troops, 6, 4, player: 3, city: 3, TroopType.Shaman);
      SetTroop(w4Troops, 7, 4, player: 3, city: 3, TroopType.Doomux);
      // Poisoned Aquarion unit & Boosted Cymanti Centipede
      w4Statuses[w4Grid.GridPositionToIndex(5, 3)] = (byte)TroopStatusFlags.Poisoned;
      w4Statuses[w4Grid.GridPositionToIndex(6, 3)] = (byte)TroopStatusFlags.Boosted;

      var w4Players = new List<GamePlayerData> {
        new() {
          PlayerId = 1, AccountId = 101, Name = "PolarisBot", Tribe = (uint)TribeType.Polaris,
          Stars = 40, Score = 1580, Alive = true, IsBot = true, BotDifficulty = 3,
          ResearchedTechs = ["frostwork", "sledding", "polarism", "ice_fortress", "ice_bank"],
        },
        new() {
          PlayerId = 2, AccountId = 102, Name = "AquarionBot", Tribe = (uint)TribeType.Aquarion,
          Stars = 28, Score = 1340, Alive = true, IsBot = true, BotDifficulty = 2,
          ResearchedTechs = ["waterways", "tridentions"],
        },
        new() {
          PlayerId = 3, AccountId = 103, Name = "CymantiPlayer", Tribe = (uint)TribeType.Cymanti,
          Stars = 35, Score = 1710, Alive = true,
          ResearchedTechs = ["mycelium", "fungi", "hexapods", "raychi", "doomux"],
        },
      };

      var w4Packet = PackState(gameId: 405, w4Grid, w4Troops, w4Players, currentPlayer: 3);
      w4Packet.TileOverlays = w4Overlays;
      w4Packet.TroopStatuses = w4Statuses;
      var w4State = new ClientGameState();
      w4State.LoadState(w4Packet, myAccountId: 103);
      board.RenderFull(w4State);
      board.SetAttackPreview(w4State, null);
      var centipedePos = new Vector2I(6, 3);
      board.UpdateHighlights(w4State, centipedePos, w4State.GetReachableTiles(centipedePos), w4State.GetAttackableTargets(centipedePos));
      hud.RefreshState(w4State, centipedePos, centipedePos, null, w4State.GetReachableTiles(centipedePos));
      camera.FocusOnTile(new Vector2I(4, 3), instant: true);
      camera.Camera.Size = 7.2f;

      await WaitFramesAsync(3);
      SaveViewportScreenshot(System.IO.Path.Combine(outputDir, "wave4_special_tribes.png"));

      // Shot 10: Wave 4 ReplayOverlay modal with 2D territory map, city dots, live score bars, controls
      var replayLayer = new CanvasLayer { Layer = 30 };
      host.AddChild(replayLayer);
      var replayOverlay = new ReplayOverlay();
      replayLayer.AddChild(replayOverlay);
      replayOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
      replayOverlay.Open(BuildSyntheticReplayPacket());

      var replaySliders = new List<HSlider>();
      CollectNodes(replayOverlay, replaySliders);
      replaySliders.Single().Value = 4; // Show rich late-game territory expansion & score bars

      await WaitFramesAsync(3);
      SaveViewportScreenshot(System.IO.Path.Combine(outputDir, "wave4_replay_overlay.png"));
      replayOverlay.Close();
    }
    finally {
      host.QueueFree();
    }
  }

  private async Task WaitFramesAsync(int count) {
    var tree = TestScene.GetTree();
    // The pictures of the models in the interface take a few frames more.
    for (var i = 0; i < count || (i < 300 && PortraitStudio.Busy); i++) {
      await TestScene.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }
    RenderingServer.ForceDraw(false);
  }

  private void SaveViewportScreenshot(string path) {
    var image = TestScene.GetViewport().GetTexture().GetImage();
    image.ShouldNotBeNull();
    var error = image.SavePng(path);
    error.ShouldBe(Error.Ok);
    GD.Print($"Saved visual QA screenshot: {path} ({image.GetWidth()}x{image.GetHeight()})");
  }

  [Test]
  public void TestAudioQaAllSeventeenSynthesizedClips() {
    var host = new Node3D();
    TestScene.AddChild(host);
    SoundManager? sound = null;
    var originalMuted = false;
    var originalVolume = -4.0f;
    try {
      sound = new SoundManager();
      host.AddChild(sound);
      originalMuted = sound.Muted;
      originalVolume = sound.VolumeDb;
      sound.Muted = false;

      var players = new List<AudioStreamPlayer>();
      CollectNodes(sound, players);
      players.ShouldNotBeEmpty();

      (string Name, Action Play)[] clips = [
        ("Click", () => sound.PlayClick()),
        ("Select", () => sound.PlaySelect()),
        ("Move", () => sound.PlayMove()),
        ("Splash", () => sound.PlaySplash()),
        ("Attack", () => sound.PlayAttack()),
        ("Kill", () => sound.PlayKill()),
        ("Convert", () => sound.PlayConvert()),
        ("Build", () => sound.PlayBuild()),
        ("Train", () => sound.PlayTrain()),
        ("Tech", () => sound.PlayTech()),
        ("Capture", () => sound.PlayCapture()),
        ("LevelUp", () => sound.PlayLevelUp()),
        ("Ruin", () => sound.PlayRuin()),
        ("YourTurn", () => sound.PlayYourTurn()),
        ("Error", () => sound.PlayError()),
        ("Victory", () => sound.PlayVictory()),
        ("Defeat", () => sound.PlayDefeat()),
      ];
      clips.Length.ShouldBe(17);

      var seenStreams = new HashSet<AudioStreamWav>();
      foreach (var (name, play) in clips) {
        foreach (var player in players) {
          player.Stop();
          player.Stream = null;
        }

        play();

        var activePlayer = players.SingleOrDefault(player => player.Stream != null);
        activePlayer.ShouldNotBeNull($"SoundManager.Play{name}() did not assign a stream to any AudioStreamPlayer");
        var wav = activePlayer!.Stream.ShouldBeOfType<AudioStreamWav>($"SoundManager.Play{name}() must use AudioStreamWav");
        seenStreams.Add(wav).ShouldBeTrue($"SoundManager.Play{name}() reused another clip's AudioStreamWav");

        wav.MixRate.ShouldBe(22050, $"{name}: MixRate must be 22050 Hz");
        wav.Format.ShouldBe(AudioStreamWav.FormatEnum.Format16Bits, $"{name}: Format must be 16-bit PCM");
        wav.Stereo.ShouldBeFalse($"{name}: clip must be mono");

        var data = wav.Data;
        data.Length.ShouldBeGreaterThanOrEqualTo(400, $"{name}: PCM data length must be >= 400 bytes");
        (data.Length % 2).ShouldBe(0, $"{name}: 16-bit PCM byte length must be even");

        var sampleCount = data.Length / 2;
        double sumSquares = 0.0;
        var maxAbs = 0;
        short firstSample = 0;
        short lastSample = 0;
        for (var i = 0; i < sampleCount; i++) {
          var sample = BitConverter.ToInt16(data, i * 2);
          if (i == 0) firstSample = sample;
          if (i == sampleCount - 1) lastSample = sample;
          var abs = Math.Abs((int)sample);
          if (abs > maxAbs) maxAbs = abs;
          sumSquares += (double)sample * sample;
        }

        var rms = Math.Sqrt(sumSquares / sampleCount);
        rms.ShouldBeGreaterThan(50.0, $"{name}: RMS energy {rms:F2} must be > 50.0");
        maxAbs.ShouldBeLessThanOrEqualTo(32760, $"{name}: peak {maxAbs} exceeds clipping ceiling 32760");
        Math.Abs((int)firstSample).ShouldBeLessThan(1200, $"{name}: start sample {firstSample} indicates start click");
        Math.Abs((int)lastSample).ShouldBeLessThan(1200, $"{name}: end sample {lastSample} indicates end click");
      }

      seenStreams.Count.ShouldBe(17);
    }
    finally {
      if (sound != null) {
        sound.Muted = originalMuted;
        sound.VolumeDb = originalVolume;
      }
      host.QueueFree();
    }
  }

  [Test]
  public void TestWaveOneFeaturesBoardRendererCameraHudAndLobby() {
    const uint worldSize = 11;
    var grid = new Grid(worldSize);
    var troops = CreateInitializedTroopManager(worldSize);

    for (var y = 0; y < worldSize; y++) {
      for (var x = 0; x < worldSize; x++) {
        SetTile(grid, x, y, TileKind.Field, owner: 0, biome: TribeType.Elyrion);
      }
    }

    var capitalPos = new Vector2I(2, 2);
    var connectedCityPos = new Vector2I(5, 2);
    var villagePos = new Vector2I(8, 2);
    SetCity(grid, capitalPos.X, capitalPos.Y, cityId: 1, owner: 1, level: 3, population: 2, wall: true, capital: true, troops: 3);
    SetCity(grid, connectedCityPos.X, connectedCityPos.Y, cityId: 2, owner: 1, level: 2, population: 1, connected: true, troops: 0);
    SetCity(grid, villagePos.X, villagePos.Y, cityId: 3, owner: 0, level: 0);
    SetCity(grid, 9, 9, cityId: 4, owner: 2, level: 1, capital: true, troops: 1);

    var riderPos = new Vector2I(2, 4);
    var knightPos = new Vector2I(4, 4);
    var mindBenderPos = new Vector2I(6, 4);
    var enemyPos = new Vector2I(3, 4);
    SetTroop(troops, riderPos.X, riderPos.Y, player: 1, city: 1, TroopType.Rider, veteran: true);
    SetTroop(troops, knightPos.X, knightPos.Y, player: 1, city: 1, TroopType.Knight);
    SetTroop(troops, mindBenderPos.X, mindBenderPos.Y, player: 1, city: 1, TroopType.MindBender);
    SetTroop(troops, enemyPos.X, enemyPos.Y, player: 2, city: 4, TroopType.Warrior);

    var players = new List<GamePlayerData> {
      new() {
        PlayerId = 1,
        AccountId = 101,
        Name = "Alice",
        Tribe = (uint)TribeType.Elyrion,
        Stars = 40,
        Score = 600,
        Alive = true,
        ResearchedTechs = ["forest_magic"],
      },
      new() {
        PlayerId = 2,
        AccountId = 102,
        Name = "Bob",
        Tribe = (uint)TribeType.Imperius,
        Stars = 15,
        Score = 300,
        Alive = true,
        ResearchedTechs = ["organization"],
      },
    };

    var state = new ClientGameState();
    state.LoadState(PackState(gameId: 501, grid, troops, players, currentPlayer: 1), myAccountId: 101);
    state.UnactedUnitCount.ShouldBe(3);

    var host = new Node3D();
    TestScene.AddChild(host);
    try {
      // 1. BoardRenderer Wave 1 + Toaster-tier perf verification
      var board = new BoardRenderer();
      var camera = new IsometricCamera();
      var hud = new GameHud();
      host.AddChild(board);
      host.AddChild(camera);
      host.AddChild(hud);

      board.IsProcessing().ShouldBeFalse("BoardRenderer must disable _Process and animate clouds/reticles on GPU shaders");
      board.RenderFull(state);

      var multiMeshes = new List<MultiMeshInstance3D>();
      CollectNodes(board, multiMeshes);
      multiMeshes.ShouldNotBeEmpty();
      multiMeshes.Any(mmi => mmi.MaterialOverride is ShaderMaterial).ShouldBeTrue("Cloud MultiMeshes must use GPU ShaderMaterial");

      var expectedCapitalName = CityNames.NameFor(TribeType.Elyrion, 1, capitalPos);
      expectedCapitalName.ShouldNotBeNullOrWhiteSpace();
      var boardLabels = new List<Label3D>();
      CollectNodes(board, boardLabels);
      boardLabels.Any(label => label.Text.Contains(expectedCapitalName, StringComparison.Ordinal)).ShouldBeTrue();

      var reachable = state.GetReachableTiles(riderPos);
      var targets = state.GetAttackableTargets(riderPos);
      targets.ShouldNotBeEmpty();
      board.UpdateHighlights(state, riderPos, reachable, targets);

      var highlightMeshes = new List<MeshInstance3D>();
      CollectNodes(board, highlightMeshes);
      highlightMeshes.Any(mesh => mesh.MaterialOverride is ShaderMaterial).ShouldBeTrue("Attack reticles must use GPU ShaderMaterial");

      board.UpdateShadowFrustum(10.0f);
      board.SetAttackPreview(state, targets[0]);
      board.SetAttackPreview(state, null);
      board.SpawnBurst(riderPos, Colors.Gold, 8);
      board.IsProcessing().ShouldBeFalse();

      // 2. IsometricCamera.Shake verification
      camera.ConfigureBounds(state.WorldSize, BoardRenderer.TILE_SIZE);
      camera.FocusOnTile(capitalPos, instant: true);
      camera.Shake(0.10f, 0.16f);
      camera._Process(0.05);
      camera._Process(0.20);

      // 3. GameHud Wave 1: Turn Banner, Skill Pills, End-Turn Misclick Guard, Follow Toggle, Rematch Button
      hud.ShowTurnBanner("YOUR TURN", "Turn 3 • Alice", Colors.Green);
      hud.RefreshState(state, riderPos, enemyPos, targets[0], reachable);

      var hudLabels = new List<Label>();
      CollectNodes(hud, hudLabels);
      hudLabels.Any(label => label.Text.Contains("YOUR TURN", StringComparison.Ordinal)).ShouldBeTrue();
      hudLabels.Any(label => label.Text == "Dash").ShouldBeTrue();
      hudLabels.Any(label => label.Text == "Escape").ShouldBeTrue();
      hudLabels.Any(label => label.Text == "Fortify").ShouldBeTrue();

      hud.RefreshState(state, knightPos, null, null);
      hudLabels.Clear();
      CollectNodes(hud, hudLabels);
      hudLabels.Any(label => label.Text == "Persist").ShouldBeTrue();

      hud.RefreshState(state, mindBenderPos, null, null);
      hudLabels.Clear();
      CollectNodes(hud, hudLabels);
      hudLabels.Any(label => label.Text == "Convert").ShouldBeTrue();
      hudLabels.Any(label => label.Text == "Heal").ShouldBeTrue();

      // End-Turn Misclick Guard: double-click required when UnactedUnitCount > 0
      var hudButtons = new List<Button>();
      CollectNodes(hud, hudButtons);
      var endTurnButton = hudButtons.Single(button => button.Text == "End Turn");
      var endTurnCount = 0;
      hud.OnEndTurnPressed += () => endTurnCount++;

      endTurnButton.EmitSignal(BaseButton.SignalName.Pressed);
      endTurnCount.ShouldBe(0, "First click on End Turn must arm misclick guard when unacted units remain");
      endTurnButton.Text.ShouldContain("Confirm End?");
      endTurnButton.EmitSignal(BaseButton.SignalName.Pressed);
      endTurnCount.ShouldBe(1, "Second click on End Turn must confirm and fire OnEndTurnPressed");

      // End-Turn Misclick Guard: 1-click when UnactedUnitCount == 0
      troops.ModifyTroop(riderPos, (ref TroopData d) => { d.Moved = true; d.Attacked = true; });
      troops.ModifyTroop(knightPos, (ref TroopData d) => { d.Moved = true; d.Attacked = true; });
      troops.ModifyTroop(mindBenderPos, (ref TroopData d) => { d.Moved = true; d.Attacked = true; });
      var exhaustedState = new ClientGameState();
      exhaustedState.LoadState(PackState(gameId: 501, grid, troops, players, currentPlayer: 1), myAccountId: 101);
      exhaustedState.UnactedUnitCount.ShouldBe(0);
      hud.RefreshState(exhaustedState, null, null, null);

      endTurnButton.EmitSignal(BaseButton.SignalName.Pressed);
      endTurnCount.ShouldBe(2, "End Turn must fire on single click when UnactedUnitCount == 0");

      // Follow toggle button
      var followButton = hudButtons.Single(button => button.Text.StartsWith("Follow:", StringComparison.Ordinal));
      followButton.Text.ShouldBe("Follow: On");
      bool? lastFollowState = null;
      hud.OnFollowToggled += enabled => lastFollowState = enabled;
      followButton.ButtonPressed = false;
      followButton.Text.ShouldBe("Follow: Off");
      lastFollowState.ShouldBe(false);
      followButton.ButtonPressed = true;
      followButton.Text.ShouldBe("Follow: On");
      lastFollowState.ShouldBe(true);

      // Rematch button in Game Over overlay
      exhaustedState.ApplyGameOver(new GameOverPacket { GameId = 501, Winner = 1, Players = players });
      hud.ShowGameOver(exhaustedState);
      hudButtons.Clear();
      CollectNodes(hud, hudButtons);
      var rematchButton = hudButtons.Single(button => button.Text == "Rematch");
      var rematchPressed = false;
      hud.OnRematchPressed += () => rematchPressed = true;
      rematchButton.EmitSignal(BaseButton.SignalName.Pressed);
      rematchPressed.ShouldBeTrue();

      // 4. Lobby Mode & Map selectors
      var network = new NetworkNode();
      host.AddChild(network);
      var lobby = new Lobby();
      host.AddChild(lobby);

      var optionButtons = new List<OptionButton>();
      CollectNodes(lobby, optionButtons);
      var allOptionTexts = optionButtons
        .SelectMany(ob => Enumerable.Range(0, ob.ItemCount).Select(i => ob.GetItemText(i)))
        .ToHashSet(StringComparer.Ordinal);

      allOptionTexts.ShouldContain("Might");
      allOptionTexts.ShouldContain("Perfection (30T)");
      allOptionTexts.ShouldContain("Glory (10k)");
      allOptionTexts.ShouldContain("Continents");
      allOptionTexts.ShouldContain("Dryland");
      allOptionTexts.ShouldContain("Lakes");
      allOptionTexts.ShouldContain("Archipelago");
    }
    finally {
      host.QueueFree();
    }
  }

  private static byte[] BuildSquareFogMask(uint worldSize, Vector2I center, int radius) {
    var cells = (int)(worldSize * worldSize);
    var mask = new byte[(cells + 7) / 8];
    for (var dy = -radius; dy <= radius; dy++) {
      for (var dx = -radius; dx <= radius; dx++) {
        var x = center.X + dx;
        var y = center.Y + dy;
        if (x < 0 || y < 0 || x >= (int)worldSize || y >= (int)worldSize) continue;
        var idx = (uint)((y * (int)worldSize) + x);
        mask[idx >> 3] |= (byte)(1 << (int)(idx & 7));
      }
    }
    return mask;
  }

  [Test]
  public void TestWaveTwoTwelveTribesFogOfWarCloudPartingAndMinimap() {
    // 1. All 15 Tribes (12 Classic + 3 Special) in EmbeddedResources + expected StartingUnit overrides.
    var tribesData = EmbeddedResources.LoadTribes();
    tribesData.ShouldNotBeNull();
    tribesData!.Tribes.Count.ShouldBe(15);
    var tribes = new TribeManager();
    tribes.RegisterTribes(tribesData);
    foreach (var tribeType in Enum.GetValues<TribeType>()) {
      tribes[tribeType].ShouldNotBeNull($"Tribe {tribeType} must exist in embedded tribes.json");
    }
    tribes[TribeType.Oumaji]!.StartingUnit.ShouldBe(TroopType.Rider);
    tribes[TribeType.Vengir]!.StartingUnit.ShouldBe(TroopType.Swordsman);
    tribes[TribeType.Hoodrick]!.StartingUnit.ShouldBe(TroopType.Archer);
    tribes[TribeType.Quetzali]!.StartingUnit.ShouldBe(TroopType.Defender);
    tribes[TribeType.Polaris]!.StartingUnit.ShouldBe(TroopType.Mooni);
    tribes[TribeType.Aquarion]!.StartingUnit.ShouldBe(TroopType.Amphibian);
    tribes[TribeType.Cymanti]!.StartingUnit.ShouldBe(TroopType.Shaman);

    // 2. Build 11x11 Fog-of-War state (5x5 explored around capital at (3,3), far corner (10,10) unexplored).
    const uint worldSize = 11;
    var grid = new Grid(worldSize);
    var troops = CreateInitializedTroopManager(worldSize);
    for (var y = 0; y < worldSize; y++) {
      for (var x = 0; x < worldSize; x++) {
        SetTile(grid, x, y, TileKind.Field, owner: 0, biome: TribeType.Elyrion);
      }
    }

    var capital = new Vector2I(3, 3);
    var farCorner = new Vector2I(10, 10);
    var revealPos = new Vector2I(6, 3);
    SetCity(grid, capital.X, capital.Y, cityId: 1, owner: 1, level: 2, population: 1, capital: true, troops: 1);
    SetTroop(troops, capital.X, capital.Y, player: 1, city: 1, TroopType.Warrior);
    SetCity(grid, 9, 9, cityId: 2, owner: 2, level: 1, capital: true, troops: 1);
    SetTroop(troops, 9, 9, player: 2, city: 2, TroopType.Archer);

    var players = new List<GamePlayerData> {
      new() {
        PlayerId = 1,
        AccountId = 101,
        Name = "Alice",
        Tribe = (uint)TribeType.Elyrion,
        Stars = 30,
        Score = 400,
        Alive = true,
        ResearchedTechs = ["forest_magic", "riding", "roads"],
      },
      new() {
        PlayerId = 2,
        AccountId = 102,
        Name = "Bob",
        Tribe = (uint)TribeType.Hoodrick,
        Stars = 10,
        Score = 200,
        Alive = true,
        ResearchedTechs = ["hunting", "archery"],
      },
    };

    var packet = PackState(gameId: 601, grid, troops, players, currentPlayer: 1);
    packet.FogMask = BuildSquareFogMask(worldSize, capital, radius: 2);
    var state = new ClientGameState();
    state.LoadState(packet, myAccountId: 101);

    state.IsTileExplored(capital).ShouldBeTrue();
    state.IsTileExplored(farCorner).ShouldBeFalse();
    state.IsTileExplored(revealPos).ShouldBeFalse();
    state.GetBuildOptions(farCorner).ShouldBeEmpty("Unexplored tile must not leak Road or any other build options");

    var host = new Node3D();
    TestScene.AddChild(host);
    try {
      // Verify Lobby lists all 15 Tribes.
      var network = new NetworkNode();
      host.AddChild(network);
      var lobby = new Lobby();
      host.AddChild(lobby);

      var optionButtons = new List<OptionButton>();
      CollectNodes(lobby, optionButtons);
      var tribeSelector = optionButtons.Single(ob => ob.ItemCount == 15);
      var tribeIds = Enumerable.Range(0, tribeSelector.ItemCount).Select(i => tribeSelector.GetItemId(i)).ToHashSet();
      foreach (var tribeType in Enum.GetValues<TribeType>()) {
        tribeIds.ShouldContain((int)tribeType);
      }

      // Mount BoardRenderer, GameHud, and MinimapOverlay with fog state.
      var board = new BoardRenderer();
      var hud = new GameHud();
      var minimap = new MinimapOverlay();
      host.AddChild(board);
      host.AddChild(hud);
      host.AddChild(minimap);

      board.RenderFull(state);
      hud.RefreshState(state, selectedTile: farCorner, hoveredTile: farCorner, hoveredAttack: null);

      var hudLabels = new List<Label>();
      CollectNodes(hud, hudLabels);
      hudLabels.Any(label => label.Text.Contains("Unexplored Territory", StringComparison.Ordinal)).ShouldBeTrue();

      // Minimap renders cleanly and emits OnTileSelected on click.
      hud.ToggleMinimap();
      minimap.Refresh(state, capital);
      Vector2I? jumpedTile = null;
      minimap.OnTileSelected += tile => jumpedTile = tile;
      minimap._GuiInput(new InputEventMouseButton {
        ButtonIndex = MouseButton.Left,
        Pressed = true,
        Position = new Vector2(100f, 100f),
      });
      jumpedTile.ShouldNotBeNull();
      state.IsInside(jumpedTile!.Value).ShouldBeTrue();

      // Reveal an unexplored tile via ApplyUpdate + RefreshTiles -> triggers SpawnCloudParting cleanly.
      var revealIndex = grid.GridPositionToIndex(revealPos);
      var revealedTile = new Tile(TileKind.Forest) { Biome = TribeType.Elyrion };
      state.ApplyUpdate(new GameUpdate {
        Tiles = [new TileUpdate { Index = revealIndex, Tile = revealedTile.Raw, Troop = 0 }],
        Players = players,
      });
      state.IsTileExplored(revealPos).ShouldBeTrue();
      board.RefreshTiles(state, [revealIndex]);
    }
    finally {
      host.QueueFree();
    }
  }

  [Test]
  public void TestWaveTwoPointFiveCityRewardsTileActionsChatAndPings() {
    const uint worldSize = 11;
    var grid = new Grid(worldSize);
    var troops = CreateInitializedTroopManager(worldSize);
    for (var y = 0; y < worldSize; y++) {
      for (var x = 0; x < worldSize; x++) {
        SetTile(grid, x, y, TileKind.Field, owner: 0, biome: TribeType.Imperius);
      }
    }

    var cityPos = new Vector2I(3, 3);
    var emptyFieldPos = new Vector2I(2, 3);
    var forestPos = new Vector2I(4, 3);
    var farmPos = new Vector2I(3, 2);
    var farUnexploredPos = new Vector2I(10, 10);

    SetCity(grid, cityPos.X, cityPos.Y, cityId: 1, owner: 1, level: 2, population: 0, capital: true, troops: 2);
    SetTile(grid, emptyFieldPos.X, emptyFieldPos.Y, TileKind.Field, owner: 1, city: 1);
    SetTile(grid, forestPos.X, forestPos.Y, TileKind.Forest, owner: 1, city: 1);
    SetTile(grid, farmPos.X, farmPos.Y, TileKind.Field, owner: 1, building: (int)FieldTileBuilding.Farm, city: 1);
    SetCity(grid, 9, 9, cityId: 2, owner: 2, level: 1, capital: true, troops: 1);

    // Unacted warrior on emptyFieldPos (eligible for Disband + GrowForest) and acted warrior on forestPos.
    SetTroop(troops, emptyFieldPos.X, emptyFieldPos.Y, player: 1, city: 1, TroopType.Warrior);
    SetTroop(troops, forestPos.X, forestPos.Y, player: 1, city: 1, TroopType.Warrior, moved: true);

    var players = new List<GamePlayerData> {
      new() {
        PlayerId = 1,
        AccountId = 101,
        Name = "Alice",
        Tribe = (uint)TribeType.Imperius,
        Stars = 30,
        Score = 500,
        Alive = true,
        ResearchedTechs = ["organization", "riding", "free_spirit", "chivalry", "hunting", "forestry", "spiritualism", "farming", "construction"],
      },
      new() {
        PlayerId = 2,
        AccountId = 102,
        Name = "Bob",
        Tribe = (uint)TribeType.Elyrion,
        Stars = 30,
        Score = 400,
        Alive = true,
        ResearchedTechs = ["forest_magic", "sanctuary", "riding", "free_spirit", "dragon_taming"],
      },
    };

    var packet = PackState(gameId: 701, grid, troops, players, currentPlayer: 1);
    packet.FogMask = BuildSquareFogMask(worldSize, cityPos, radius: 2);
    var state = new ClientGameState();
    state.LoadState(packet, myAccountId: 101);

    // 1. Tile Action option queries for Imperius.
    var fieldActions = state.GetTileActionOptions(emptyFieldPos);
    fieldActions.Single(a => a.Action == TileActionKind.Disband).Available.ShouldBeTrue();
    fieldActions.Single(a => a.Action == TileActionKind.GrowForest).Available.ShouldBeTrue();

    var forestActions = state.GetTileActionOptions(forestPos);
    forestActions.Any(a => a.Action == TileActionKind.Disband).ShouldBeFalse("Moved unit cannot be disbanded");
    forestActions.Single(a => a.Action == TileActionKind.BurnForest).Available.ShouldBeTrue();

    var farmActions = state.GetTileActionOptions(farmPos);
    farmActions.Single(a => a.Action == TileActionKind.DestroyBuilding).Available.ShouldBeTrue();

    state.GetTileActionOptions(farUnexploredPos).ShouldBeEmpty("Unexplored tiles must not expose tile actions");

    // Verify Elyrion with dragon_taming does NOT get BurnForest (chivalry-only).
    var elyrionGrid = new Grid(worldSize);
    var elyrionTroops = CreateInitializedTroopManager(worldSize);
    SetTile(elyrionGrid, 9, 8, TileKind.Forest, owner: 2, biome: TribeType.Elyrion, city: 2);
    SetCity(elyrionGrid, 9, 9, cityId: 2, owner: 2, level: 1, capital: true, troops: 0);
    var elyrionState = new ClientGameState();
    elyrionState.LoadState(PackState(gameId: 702, elyrionGrid, elyrionTroops, players, currentPlayer: 2), myAccountId: 102);
    elyrionState.GetTileActionOptions(new Vector2I(9, 8)).Any(a => a.Action == TileActionKind.BurnForest).ShouldBeFalse();

    // 2. GameHud City Reward Modal (Lv.2-5), Chat Panel & unread counter, BoardRenderer Map Ping, and Lobby Chat.
    var host = new Node3D();
    TestScene.AddChild(host);
    try {
      var board = new BoardRenderer();
      var hud = new GameHud();
      host.AddChild(board);
      host.AddChild(hud);

      board.RenderFull(state);
      board.SpawnMapPing(cityPos, Colors.Cyan, 0);
      board.SpawnMapPing(forestPos, Colors.OrangeRed, 1);

      // City Reward Modal levels 2..5 + choice event firing.
      (Vector2I Pos, uint Choice)? chosenReward = null;
      hud.OnCityRewardChosen += (pos, choice) => chosenReward = (pos, choice);

      hud.ShowCityRewardModal(cityPos, "Thalia", level: 2);
      hud.IsModalOpen.ShouldBeTrue();
      var labels = new List<Label>();
      CollectNodes(hud, labels);
      labels.Any(l => l.Text == "Workshop").ShouldBeTrue();
      labels.Any(l => l.Text == "Explorer").ShouldBeTrue();

      var buttons = new List<Button>();
      CollectNodes(hud, buttons);
      var explorerCard = buttons.Single(b => {
        var childLabels = new List<Label>();
        CollectNodes(b, childLabels);
        return childLabels.Any(l => l.Text == "Explorer");
      });
      explorerCard.EmitSignal(BaseButton.SignalName.Pressed);
      chosenReward.ShouldBe((cityPos, 1u));
      hud.IsModalOpen.ShouldBeFalse();

      foreach (var (lvl, expectedA, expectedB) in new[] {
        (3, "City Wall", "Resources"),
        (4, "Border Growth", "Population"),
        (5, "Super Unit", "Park"),
      }) {
        hud.ShowCityRewardModal(cityPos, "Thalia", level: lvl);
        labels.Clear();
        CollectNodes(hud, labels);
        labels.Any(l => l.Text == expectedA).ShouldBeTrue();
        labels.Any(l => l.Text == expectedB).ShouldBeTrue();
        hud.CloseCityRewardModal();
      }

      // Chat Panel unread counter, toggle, and submission event.
      hud.AddChatMessage("Bob", "Ready to play!", Colors.Coral);
      buttons.Clear();
      CollectNodes(hud, buttons);
      var chatButton = buttons.Single(b => b.Text.StartsWith("Chat", StringComparison.Ordinal));
      chatButton.Text.ShouldBe("Chat (1)");
      chatButton.ButtonPressed = true;
      chatButton.Text.ShouldBe("Chat");

      labels.Clear();
      CollectNodes(hud, labels);
      labels.Any(l => l.Text == "Ready to play!").ShouldBeTrue();

      string? submittedChat = null;
      hud.OnChatSubmitted += text => submittedChat = text;
      var lineEdits = new List<LineEdit>();
      CollectNodes(hud, lineEdits);
      var chatInput = lineEdits.Single();
      chatInput.Text = "GL HF!";
      chatInput.EmitSignal(LineEdit.SignalName.TextSubmitted, "GL HF!");
      submittedChat.ShouldBe("GL HF!");

      // Verify Lobby mounts cleanly with Global Chat controls.
      var network = new NetworkNode();
      host.AddChild(network);
      var lobby = new Lobby();
      host.AddChild(lobby);
      var lobbyEdits = new List<LineEdit>();
      CollectNodes(lobby, lobbyEdits);
      lobbyEdits.ShouldNotBeEmpty();
    }
    finally {
      host.QueueFree();
    }
  }

  [Test]
  public void TestWaveThreeDiplomacyTeamsCloakSpectatorAndCustomLobby() {
    const uint worldSize = 11;
    var grid = new Grid(worldSize);
    var troops = CreateInitializedTroopManager(worldSize);
    for (var y = 0; y < worldSize; y++) {
      for (var x = 0; x < worldSize; x++) {
        SetTile(grid, x, y, TileKind.Field, owner: 0, biome: TribeType.Imperius);
      }
    }

    var cap1 = new Vector2I(2, 2);
    var cap2 = new Vector2I(2, 5);
    var cap3 = new Vector2I(5, 2);
    var cap4 = new Vector2I(6, 4);
    var cloakPos = new Vector2I(5, 4);
    SetCity(grid, cap1.X, cap1.Y, cityId: 1, owner: 1, level: 3, population: 1, capital: true, troops: 2);
    SetCity(grid, cap2.X, cap2.Y, cityId: 2, owner: 2, level: 2, population: 0, capital: true, troops: 1);
    SetCity(grid, cap3.X, cap3.Y, cityId: 3, owner: 3, level: 3, population: 1, capital: true, troops: 1);
    SetCity(grid, cap4.X, cap4.Y, cityId: 4, owner: 4, level: 3, population: 2, capital: true, troops: 1);

    SetTroop(troops, cap1.X, cap1.Y, player: 1, city: 1, TroopType.Warrior);
    SetTroop(troops, cloakPos.X, cloakPos.Y, player: 1, city: 1, TroopType.Cloak);
    SetTroop(troops, cap2.X, cap2.Y, player: 2, city: 2, TroopType.Rider);
    SetTroop(troops, cap3.X, cap3.Y, player: 3, city: 3, TroopType.Defender);
    SetTroop(troops, cap4.X, cap4.Y, player: 4, city: 4, TroopType.Swordsman);

    var players = new List<GamePlayerData> {
      new() {
        PlayerId = 1, AccountId = 101, Name = "Alice", Tribe = (uint)TribeType.Elyrion,
        Stars = 30, Score = 1400, Alive = true, TeamId = 1,
        ResearchedTechs = ["forest_magic", "organization", "strategy", "diplomacy"],
        Embassies = [3], PeaceAllies = [3],
      },
      new() {
        PlayerId = 2, AccountId = 102, Name = "Clara", Tribe = (uint)TribeType.Oumaji,
        Stars = 15, Score = 900, Alive = true, TeamId = 1,
        ResearchedTechs = ["riding"],
      },
      new() {
        PlayerId = 3, AccountId = 103, Name = "Bob", Tribe = (uint)TribeType.Quetzali,
        Stars = 20, Score = 1100, Alive = true, TeamId = 2,
        ResearchedTechs = ["organization", "strategy", "diplomacy"],
        Embassies = [1], PeaceAllies = [1],
      },
      new() {
        PlayerId = 4, AccountId = 104, Name = "Dave", Tribe = (uint)TribeType.Vengir,
        Stars = 12, Score = 800, Alive = true, TeamId = 2,
        ResearchedTechs = ["climbing", "mining", "smithery"],
      },
    };

    // 1. ClientGameState Teams, Diplomacy, Income, and Cloak Infiltrate queries.
    var state = new ClientGameState();
    state.LoadState(PackState(gameId: 801, grid, troops, players, currentPlayer: 1), myAccountId: 101);

    state.AreTeammates(1, 2).ShouldBeTrue();
    state.AreTeammates(1, 3).ShouldBeFalse();
    state.AreAllies(1, 2).ShouldBeTrue();
    state.AreAllies(1, 3).ShouldBeTrue();
    state.AreAllies(1, 4).ShouldBeFalse();
    state.HasEmbassy(1, 3).ShouldBeTrue();
    state.DiplomacyIncome(1).ShouldBeGreaterThan(0);

    state.CanEstablishEmbassy(4).ShouldBeTrue();
    state.CanEstablishEmbassy(2).ShouldBeFalse();
    state.CanEstablishEmbassy(3).ShouldBeFalse();
    state.CanOfferPeace(4).ShouldBeTrue();
    state.CanOfferPeace(3).ShouldBeFalse();
    state.CanBreakPeace(3).ShouldBeTrue();
    state.CanBreakPeace(2).ShouldBeFalse();

    var infiltratePreview = state.GetInfiltratePreview(cloakPos, cap4);
    infiltratePreview.ShouldNotBeNull();
    infiltratePreview!.Value.StealStars.ShouldBeGreaterThan(0);
    infiltratePreview!.Value.RebelCount.ShouldBeGreaterThan(0);
    state.GetInfiltratePreview(cloakPos, cap3).ShouldBeNull("Cannot infiltrate peace ally city");

    // 2. Spectator mode blocks all actions.
    var spectatorPacket = PackState(gameId: 801, grid, troops, players, currentPlayer: 1);
    spectatorPacket.IsSpectator = true;
    var spectatorState = new ClientGameState();
    spectatorState.LoadState(spectatorPacket, myAccountId: 999);
    spectatorState.IsSpectator.ShouldBeTrue();
    spectatorState.IsMyTurn.ShouldBeFalse();
    spectatorState.GetReachableTiles(cloakPos).ShouldBeEmpty();
    spectatorState.GetAttackableTargets(cloakPos).ShouldBeEmpty();
    spectatorState.GetBuildOptions(cap1).ShouldBeEmpty();
    spectatorState.GetTileActionOptions(cap1).ShouldBeEmpty();
    spectatorState.CanEstablishEmbassy(4).ShouldBeFalse();

    var host = new Node3D();
    TestScene.AddChild(host);
    try {
      var board = new BoardRenderer();
      var hud = new GameHud();
      host.AddChild(board);
      host.AddChild(hud);

      board.RenderFull(state);
      var targets = state.GetAttackableTargets(cloakPos);
      var target = targets.Single(t => t.Position == cap4);
      board.UpdateHighlights(state, cloakPos, state.GetReachableTiles(cloakPos), targets);
      board.SetAttackPreview(state, target);

      // 3. GameHud Diplomacy drawer, [T1]/[T2] pills, Diplomacy buttons, and Infiltrate banner.
      hud.RefreshState(state, cloakPos, cap4, target, state.GetReachableTiles(cloakPos));
      var labels = new List<Label>();
      CollectNodes(hud, labels);
      labels.Any(l => l.Text.Contains("Infiltrate — steal", StringComparison.Ordinal)).ShouldBeTrue();

      var buttons = new List<Button>();
      CollectNodes(hud, buttons);
      var playersToggle = buttons.Single(b => b.Text == "Players");
      playersToggle.ButtonPressed = true;

      labels.Clear();
      CollectNodes(hud, labels);
      labels.Any(l => l.Text.Contains("[T1]", StringComparison.Ordinal)).ShouldBeTrue();
      labels.Any(l => l.Text.Contains("[T2]", StringComparison.Ordinal)).ShouldBeTrue();

      buttons.Clear();
      CollectNodes(hud, buttons);
      var embassyBtn = buttons.Single(b => b.Text == "Embassy (5★)");
      buttons.Any(b => b.Text == "Offer Peace").ShouldBeTrue();
      buttons.Any(b => b.Text == "Break Peace").ShouldBeTrue();

      (uint TargetId, DiplomacyAction Action)? sentDiplomacy = null;
      hud.OnDiplomacyActionPressed += (targetId, action) => sentDiplomacy = (targetId, action);
      embassyBtn.EmitSignal(BaseButton.SignalName.Pressed);
      sentDiplomacy.ShouldBe((4u, DiplomacyAction.EstablishEmbassy));

      // 4. GameHud Spectator Mode badge & hidden End Turn button.
      hud.RefreshState(spectatorState, null, null, null);
      labels.Clear();
      CollectNodes(hud, labels);
      labels.Any(l => l.Text.Contains("SPECTATING", StringComparison.Ordinal)).ShouldBeTrue();
      buttons.Clear();
      CollectNodes(hud, buttons);
      var endTurnBtn = buttons.Single(b => b.Text == "End Turn");
      endTurnBtn.Visible.ShouldBeFalse();

      // 5. Lobby Custom Lobby controls (Draft, Team, Fog, Spec, Seed) & Active Games (Spectate).
      var network = new NetworkNode();
      host.AddChild(network);
      var lobby = new Lobby();
      host.AddChild(lobby);

      var lobbyLabels = new List<Label>();
      CollectNodes(lobby, lobbyLabels);
      lobbyLabels.Any(l => l.Text == "Draft:").ShouldBeTrue();
      lobbyLabels.Any(l => l.Text == "Team:").ShouldBeTrue();
      lobbyLabels.Any(l => l.Text == "Seed:").ShouldBeTrue();
      lobbyLabels.Any(l => l.Text == "Active Games (Spectate)").ShouldBeTrue();

      var lobbyButtons = new List<Button>();
      CollectNodes(lobby, lobbyButtons);
      lobbyButtons.Any(b => b.Text == "Fog").ShouldBeTrue();
      lobbyButtons.Any(b => b.Text == "Spec").ShouldBeTrue();
      lobbyButtons.Any(b => b.Text == "Spectate").ShouldBeTrue();
    }
    finally {
      host.QueueFree();
    }
  }

  private static MatchReplayPacket BuildSyntheticReplayPacket() {
    const uint gridSize = 11;
    var cells = (int)(gridSize * gridSize);
    var terrain = new byte[cells];
    for (var y = 0; y < gridSize; y++) {
      for (var x = 0; x < gridSize; x++) {
        var idx = (y * (int)gridSize) + x;
        if (x == 5 || y == 5) terrain[idx] = (byte)((x == 5 && y == 5) ? TileKind.Ocean : TileKind.Water);
        else if ((x + y) % 5 == 0) terrain[idx] = (byte)TileKind.Mountain;
        else if ((x + y) % 3 == 0) terrain[idx] = (byte)TileKind.Forest;
        else terrain[idx] = (byte)TileKind.Field;
      }
    }

    var players = new List<ReplayPlayerMeta> {
      new() { PlayerId = 1, Name = "PolarisBot", Tribe = (uint)TribeType.Polaris, TeamId = 1 },
      new() { PlayerId = 2, Name = "Aquarion", Tribe = (uint)TribeType.Aquarion, TeamId = 1 },
      new() { PlayerId = 3, Name = "Cymanti", Tribe = (uint)TribeType.Cymanti, TeamId = 2 },
      new() { PlayerId = 4, Name = "Elyrion", Tribe = (uint)TribeType.Elyrion, TeamId = 2 },
    };

    var capitals = new (int X, int Y, byte Owner)[] {
      (2, 2, 1), (8, 2, 2), (2, 8, 3), (8, 8, 4),
    };
    foreach (var (cx, cy, _) in capitals)
      terrain[(cy * (int)gridSize) + cx] = (byte)TileKind.Village;

    using var rawStream = new MemoryStream();
    using (var writer = new BinaryWriter(rawStream, System.Text.Encoding.UTF8, leaveOpen: true)) {
      const uint frameCount = 6;
      writer.Write(frameCount);
      for (var f = 0u; f < frameCount; f++) {
        var turn = (f * 3) + 1;
        writer.Write(turn);

        var packed = new byte[cells];
        var radius = (int)Math.Min(4, f + 1);
        foreach (var (cx, cy, owner) in capitals) {
          for (var dy = -radius; dy <= radius; dy++) {
            for (var dx = -radius; dx <= radius; dx++) {
              var tx = cx + dx;
              var ty = cy + dy;
              if (tx < 0 || ty < 0 || tx >= gridSize || ty >= gridSize) continue;
              if (Math.Abs(dx) + Math.Abs(dy) > radius + 1) continue;
              var cityLevel = (dx == 0 && dy == 0) ? Math.Min(5, (int)f + 1) : 0;
              packed[(ty * (int)gridSize) + tx] = (byte)((owner & 0x1F) | ((cityLevel & 0x07) << 5));
            }
          }
        }
        // Secondary conquered towns on later frames
        if (f >= 3) {
          packed[(4 * (int)gridSize) + 2] = (byte)(1 | (2 << 5));
          packed[(7 * (int)gridSize) + 4] = (byte)(3 | (3 << 5));
        }

        writer.Write(packed);
        writer.Write(450 + ((int)f * 340));
        writer.Write(420 + ((int)f * 260));
        writer.Write(480 + ((int)f * 410));
        writer.Write(400 + ((int)f * 290));
      }
    }

    using var compressedStream = new MemoryStream();
    using (var gzip = new GZipStream(compressedStream, CompressionLevel.Fastest, leaveOpen: true)) {
      var raw = rawStream.ToArray();
      gzip.Write(raw, 0, raw.Length);
    }

    return new MatchReplayPacket {
      Result = GameActionResult.Ok,
      GameId = 9042,
      GridSize = gridSize,
      StaticTerrain = terrain,
      Players = players,
      CompressedFrames = compressedStream.ToArray(),
    };
  }

  [Test]
  public void TestWaveFourSpecialTribesBotsReplayLobbyAndSrvParsing() {
    // 1. ClientGameState: Overlays, Frozen action blocking, BreakIce & Explode, Special Tribe trees/builds/trains.
    const uint worldSize = 11;
    var grid = new Grid(worldSize);
    var troops = CreateInitializedTroopManager(worldSize);
    var overlays = new byte[worldSize * worldSize];
    var statuses = new byte[worldSize * worldSize];
    for (var y = 0; y < worldSize; y++) {
      for (var x = 0; x < worldSize; x++) {
        SetTile(grid, x, y, TileKind.Field, owner: 0, biome: TribeType.Cymanti);
      }
    }

    var cymantiCap = new Vector2I(2, 2);
    var fungiField = new Vector2I(2, 3);
    var algaeWater = new Vector2I(3, 2);
    var iceTile = new Vector2I(4, 2);
    var doomuxPos = new Vector2I(3, 3);
    var frozenUnitPos = new Vector2I(2, 1);

    SetCity(grid, cymantiCap.X, cymantiCap.Y, cityId: 1, owner: 1, level: 3, population: 1, capital: true, troops: 1);
    SetTile(grid, fungiField.X, fungiField.Y, TileKind.Field, owner: 1, city: 1, biome: TribeType.Cymanti);
    overlays[grid.GridPositionToIndex(fungiField)] = (byte)TileOverlay.Spores;
    SetTile(grid, algaeWater.X, algaeWater.Y, TileKind.Water, owner: 1, city: 1, biome: TribeType.Cymanti);
    SetTile(grid, iceTile.X, iceTile.Y, TileKind.Water, owner: 0, biome: TribeType.Polaris);
    overlays[grid.GridPositionToIndex(iceTile)] = (byte)TileOverlay.Ice;

    SetTroop(troops, doomuxPos.X, doomuxPos.Y, player: 1, city: 1, TroopType.Doomux);
    SetTroop(troops, frozenUnitPos.X, frozenUnitPos.Y, player: 1, city: 1, TroopType.Hexapod);
    statuses[grid.GridPositionToIndex(frozenUnitPos)] = (byte)TroopStatusFlags.Frozen;

    var polarisCap = new Vector2I(8, 2);
    var polarisIceWater = new Vector2I(8, 3);
    var polarisField = new Vector2I(7, 2);
    SetCity(grid, polarisCap.X, polarisCap.Y, cityId: 2, owner: 2, level: 2, population: 1, capital: true, troops: 0);
    SetTile(grid, polarisIceWater.X, polarisIceWater.Y, TileKind.Water, owner: 2, city: 2, biome: TribeType.Polaris);
    overlays[grid.GridPositionToIndex(polarisIceWater)] = (byte)TileOverlay.Ice;
    SetTile(grid, polarisField.X, polarisField.Y, TileKind.Field, owner: 2, city: 2, biome: TribeType.Polaris);

    var aquarionCap = new Vector2I(8, 8);
    SetCity(grid, aquarionCap.X, aquarionCap.Y, cityId: 3, owner: 3, level: 2, population: 1, capital: true, troops: 0);

    var players = new List<GamePlayerData> {
      new() {
        PlayerId = 1, AccountId = 101, Name = "CymantiLead", Tribe = (uint)TribeType.Cymanti,
        Stars = 40, Score = 900, Alive = true,
        ResearchedTechs = ["mycelium", "fungi", "hexapods", "raychi", "doomux"],
      },
      new() {
        PlayerId = 2, AccountId = 102, Name = "PolarisBot", Tribe = (uint)TribeType.Polaris,
        Stars = 40, Score = 850, Alive = true, IsBot = true, BotDifficulty = 3,
        ResearchedTechs = ["frostwork", "sledding", "polarism", "ice_fortress", "ice_bank", "hunting", "archery"],
      },
      new() {
        PlayerId = 3, AccountId = 103, Name = "AquarionBot", Tribe = (uint)TribeType.Aquarion,
        Stars = 40, Score = 800, Alive = true, IsBot = true, BotDifficulty = 2,
        ResearchedTechs = ["waterways", "tridentions"],
      },
    };

    var cymantiPacket = PackState(gameId: 901, grid, troops, players, currentPlayer: 1);
    cymantiPacket.TileOverlays = overlays;
    cymantiPacket.TroopStatuses = statuses;
    var cymantiState = new ClientGameState();
    cymantiState.LoadState(cymantiPacket, myAccountId: 101);

    cymantiState.GetOverlay(iceTile).ShouldBe(TileOverlay.Ice);
    cymantiState.GetOverlay(fungiField).ShouldBe(TileOverlay.Spores);
    cymantiState.GetTroopStatus(frozenUnitPos).ShouldBe(TroopStatusFlags.Frozen);
    // Frozen unit is blocked from moving & attacking, while Doomux can act -> UnactedUnitCount == 1
    cymantiState.GetReachableTiles(frozenUnitPos).ShouldBeEmpty();
    cymantiState.GetAttackableTargets(frozenUnitPos).ShouldBeEmpty();
    cymantiState.UnactedUnitCount.ShouldBe(1);

    // BreakIce on adjacent ice tile for non-Polaris ready unit (Doomux at (3,3) is adjacent to (4,2))
    var iceActions = cymantiState.GetTileActionOptions(iceTile);
    iceActions.Any(a => a.Action == TileActionKind.BreakIce && a.Available).ShouldBeTrue();

    // Explode on Doomux (available when unfrozen, blocked when frozen)
    var doomuxActions = cymantiState.GetTileActionOptions(doomuxPos);
    doomuxActions.Any(a => a.Action == TileActionKind.Explode && a.Available).ShouldBeTrue();

    // Cymanti build/train/tech options
    cymantiState.GetBuildOptions(fungiField).Any(o => o.Type == BuildingType.Fungi && o.Available).ShouldBeTrue();
    cymantiState.GetBuildOptions(algaeWater).Any(o => o.Type == BuildingType.Algae && o.Available).ShouldBeTrue();
    cymantiState.GetTrainOptions(cymantiCap).Any(o => o.Type == TroopType.Doomux && o.Available).ShouldBeTrue();
    cymantiState.GetTechTreeForMe().Any(n => n.Id == "mycelium" && n.Researched).ShouldBeTrue();

    // Polaris build/train/tech options (Outpost on frozen water, IceBank on field, IceArcher trainable)
    var polarisPacket = PackState(gameId: 901, grid, troops, players, currentPlayer: 2);
    polarisPacket.TileOverlays = overlays;
    polarisPacket.TroopStatuses = statuses;
    var polarisState = new ClientGameState();
    polarisState.LoadState(polarisPacket, myAccountId: 102);
    polarisState.GetBuildOptions(polarisIceWater).Any(o => o.Type == BuildingType.Outpost && o.Available).ShouldBeTrue();
    polarisState.GetBuildOptions(polarisField).Any(o => o.Type == BuildingType.IceBank && o.Available).ShouldBeTrue();
    polarisState.GetTrainOptions(polarisCap).Any(o => o.Type == TroopType.IceArcher && o.Available).ShouldBeTrue();
    polarisState.GetTechTreeForMe().Any(n => n.Id == "frostwork" && n.Researched).ShouldBeTrue();

    // Aquarion train/tech options
    var aquarionPacket = PackState(gameId: 901, grid, troops, players, currentPlayer: 3);
    aquarionPacket.TileOverlays = overlays;
    aquarionPacket.TroopStatuses = statuses;
    var aquarionState = new ClientGameState();
    aquarionState.LoadState(aquarionPacket, myAccountId: 103);
    aquarionState.GetTrainOptions(aquarionCap).Any(o => o.Type == TroopType.Tridention && o.Available).ShouldBeTrue();
    aquarionState.GetTechTreeForMe().Any(n => n.Id == "tridentions" && n.Researched).ShouldBeTrue();

    // 2. GameHud: Skill.Creep -> "Creep" (NOT "Unknown"!), Wave 4 skills, status/overlay pills, [BOT], Watch Timelapse.
    var hudGrid = new Grid(worldSize);
    var hudTroops = CreateInitializedTroopManager(worldSize);
    var hudOverlays = new byte[worldSize * worldSize];
    var hudStatuses = new byte[worldSize * worldSize];
    for (var y = 0; y < worldSize; y++) {
      for (var x = 0; x < worldSize; x++)
        SetTile(hudGrid, x, y, TileKind.Field, owner: 1);
    }
    SetCity(hudGrid, 1, 1, cityId: 1, owner: 1, level: 2, population: 1, capital: true, troops: 7);
    var posGaami = new Vector2I(2, 2);      // AutoFreeze
    var posMooni = new Vector2I(3, 2);      // AutoFreeze, Skate
    var posIceArcher = new Vector2I(3, 3);  // Freeze
    var posShaman = new Vector2I(4, 2);     // Boost
    var posDoomux = new Vector2I(5, 2);     // Explode, Creep
    var posCentipede = new Vector2I(6, 2);  // Eat, Creep
    var posRaychi = new Vector2I(7, 2);
    SetTroop(hudTroops, posGaami.X, posGaami.Y, player: 1, city: 1, TroopType.Gaami);
    SetTroop(hudTroops, posMooni.X, posMooni.Y, player: 1, city: 1, TroopType.Mooni);
    SetTroop(hudTroops, posIceArcher.X, posIceArcher.Y, player: 1, city: 1, TroopType.IceArcher);
    SetTroop(hudTroops, posShaman.X, posShaman.Y, player: 1, city: 1, TroopType.Shaman);
    SetTroop(hudTroops, posDoomux.X, posDoomux.Y, player: 1, city: 1, TroopType.Doomux);
    SetTroop(hudTroops, posCentipede.X, posCentipede.Y, player: 1, city: 1, TroopType.Centipede);
    SetTroop(hudTroops, posRaychi.X, posRaychi.Y, player: 1, city: 1, TroopType.Raychi);

    hudStatuses[hudGrid.GridPositionToIndex(posGaami)] = (byte)(TroopStatusFlags.Frozen | TroopStatusFlags.Poisoned | TroopStatusFlags.Boosted);
    hudOverlays[hudGrid.GridPositionToIndex(posGaami)] = (byte)TileOverlay.Ice;
    hudOverlays[hudGrid.GridPositionToIndex(posMooni)] = (byte)TileOverlay.Algae;
    hudOverlays[hudGrid.GridPositionToIndex(posShaman)] = (byte)TileOverlay.Flooded;
    hudOverlays[hudGrid.GridPositionToIndex(posDoomux)] = (byte)TileOverlay.Spores;

    var hudPacket = PackState(gameId: 902, hudGrid, hudTroops, players, currentPlayer: 1);
    hudPacket.TileOverlays = hudOverlays;
    hudPacket.TroopStatuses = hudStatuses;
    var hudState = new ClientGameState();
    hudState.LoadState(hudPacket, myAccountId: 101);

    var host = new Node3D();
    TestScene.AddChild(host);
    try {
      var hud = new GameHud();
      host.AddChild(hud);

      var labels = new List<Label>();
      void RefreshAndCollect(Vector2I pos) {
        hud.RefreshState(hudState, pos, pos, null);
        labels.Clear();
        CollectNodes(hud, labels);
      }

      // Gaami: Auto-Freeze + Frozen/Poisoned/Boosted status pills + Ice overlay
      RefreshAndCollect(posGaami);
      labels.Any(l => l.Text == "Auto-Freeze").ShouldBeTrue();
      labels.Any(l => l.Text == "❄ Frozen").ShouldBeTrue();
      labels.Any(l => l.Text == "☣ Poisoned").ShouldBeTrue();
      labels.Any(l => l.Text == "⚡ Boosted").ShouldBeTrue();
      labels.Any(l => l.Text == "Ice").ShouldBeTrue();

      // Mooni: Auto-Freeze, Skate + Algae overlay; IceArcher: Freeze
      RefreshAndCollect(posMooni);
      labels.Any(l => l.Text == "Auto-Freeze").ShouldBeTrue();
      labels.Any(l => l.Text == "Skate").ShouldBeTrue();
      labels.Any(l => l.Text == "Algae").ShouldBeTrue();

      RefreshAndCollect(posIceArcher);
      labels.Any(l => l.Text == "Freeze").ShouldBeTrue();

      // Shaman: Boost, Poison + Flooded overlay
      RefreshAndCollect(posShaman);
      labels.Any(l => l.Text == "Boost").ShouldBeTrue();
      labels.Any(l => l.Text == "Flooded").ShouldBeTrue();

      // Doomux: Explode, Creep (MUST NOT be "Unknown"!) + Spores overlay
      RefreshAndCollect(posDoomux);
      labels.Any(l => l.Text == "Explode").ShouldBeTrue();
      labels.Any(l => l.Text == "Creep").ShouldBeTrue();
      labels.Any(l => l.Text == "Unknown").ShouldBeFalse("Skill.Creep must render as 'Creep', never 'Unknown'");
      labels.Any(l => l.Text == "Spores").ShouldBeTrue();

      // Centipede: Eat, Creep
      RefreshAndCollect(posCentipede);
      labels.Any(l => l.Text == "Eat").ShouldBeTrue();
      labels.Any(l => l.Text == "Creep").ShouldBeTrue();

      // Verify GameHud.SkillName maps every Skill enum cleanly (including Poison & Creep, never "Unknown")
      var skillDisplayMethod = typeof(GameHud).GetMethod("SkillName", BindingFlags.NonPublic | BindingFlags.Static);
      skillDisplayMethod.ShouldNotBeNull();
      ((string)skillDisplayMethod!.Invoke(null, [Skill.Poison])!).ShouldBe("Poison");
      ((string)skillDisplayMethod.Invoke(null, [Skill.Creep])!).ShouldBe("Creep");
      foreach (var skill in Enum.GetValues<Skill>()) {
        ((string)skillDisplayMethod.Invoke(null, [skill])!).ShouldNotBe("Unknown", $"Skill.{skill} must not map to 'Unknown'");
      }

      // Players drawer shows [BOT] pill
      var buttons = new List<Button>();
      CollectNodes(hud, buttons);
      buttons.Single(b => b.Text == "Players").ButtonPressed = true;
      labels.Clear();
      CollectNodes(hud, labels);
      labels.Any(l => l.Text == "[BOT]").ShouldBeTrue();

      // Game Over modal shows Watch Timelapse button and fires OnWatchReplayPressed
      hudState.ApplyGameOver(new GameOverPacket { GameId = 902, Winner = 1, Players = players });
      hud.RefreshState(hudState, null, null, null);
      buttons.Clear();
      CollectNodes(hud, buttons);
      var watchBtn = buttons.Single(b => b.Text == "Watch Timelapse");
      watchBtn.Visible.ShouldBeTrue();
      var watchClicked = false;
      hud.OnWatchTimelapsePressed += () => watchClicked = true;
      watchBtn.EmitSignal(BaseButton.SignalName.Pressed);
      watchClicked.ShouldBeTrue();

      // 3. ReplayOverlay: GZip decoding, playback controls, scrubber, corrupted fallback.
      var replay = new ReplayOverlay();
      host.AddChild(replay);
      var replayPacket = BuildSyntheticReplayPacket();
      replay.Open(replayPacket);
      replay.Visible.ShouldBeTrue();

      var replayLabels = new List<Label>();
      var replayButtons = new List<Button>();
      var replaySliders = new List<HSlider>();
      CollectNodes(replay, replayLabels);
      CollectNodes(replay, replayButtons);
      CollectNodes(replay, replaySliders);

      replayLabels.Any(l => l.Text.Contains("Game 9042", StringComparison.Ordinal)).ShouldBeTrue();
      replayLabels.Any(l => l.Text.Contains("11×11 Map", StringComparison.Ordinal) && l.Text.Contains("6 Frames", StringComparison.Ordinal)).ShouldBeTrue();
      replayLabels.Any(l => l.Text == "Turn 1 / 16").ShouldBeTrue();

      var playPauseBtn = replayButtons.Single(b => b.Text == "Pause");
      var speedBtn = replayButtons.Single(b => b.Text == "1x");
      var closeBtn = replayButtons.Single(b => b.Text == "Close");
      var scrubber = replaySliders.Single();
      scrubber.MaxValue.ShouldBe(5.0);

      playPauseBtn.EmitSignal(BaseButton.SignalName.Pressed);
      playPauseBtn.Text.ShouldBe("Play");
      speedBtn.EmitSignal(BaseButton.SignalName.Pressed);
      speedBtn.Text.ShouldBe("2x");
      speedBtn.EmitSignal(BaseButton.SignalName.Pressed);
      speedBtn.Text.ShouldBe("4x");
      speedBtn.EmitSignal(BaseButton.SignalName.Pressed);
      speedBtn.Text.ShouldBe("1x");

      scrubber.Value = 3;
      replayLabels.Any(l => l.Text == "Turn 10 / 16").ShouldBeTrue();

      closeBtn.EmitSignal(BaseButton.SignalName.Pressed);
      replay.Visible.ShouldBeFalse();

      // Invalid compressed payload gracefully shows unavailable message without throwing.
      replay.Open(new MatchReplayPacket {
        GameId = 9043,
        GridSize = 11,
        StaticTerrain = new byte[121],
        Players = replayPacket.Players,
        CompressedFrames = [0x00, 0x01, 0x02],
      });
      replayLabels.Any(l => l.Text == "No replay frames available").ShouldBeTrue();
      replay.Close();

      // 4. Lobby: 15 tribes, + Add Bot / Remove Bot, Play / Leaderboard / Profile & History tabs.
      var network = new NetworkNode();
      host.AddChild(network);
      var lobby = new Lobby();
      host.AddChild(lobby);

      var lobbyOptions = new List<OptionButton>();
      CollectNodes(lobby, lobbyOptions);
      lobbyOptions.Any(ob => ob.ItemCount == 15).ShouldBeTrue("Lobby tribe selector must contain all 15 tribes");
      lobbyOptions.Any(ob => ob.ItemCount == 16).ShouldBeTrue("Bot tribe selector must contain Random + all 15 tribes");

      var lobbyButtons = new List<Button>();
      CollectNodes(lobby, lobbyButtons);
      lobbyButtons.Any(b => b.Text == "+ Add Bot").ShouldBeTrue();
      lobbyButtons.Any(b => b.Text == "Remove Bot").ShouldBeTrue();
      var playTabBtn = lobbyButtons.Single(b => b.Text == "Play");
      var lbTabBtn = lobbyButtons.Single(b => b.Text == "Leaderboard");
      var histTabBtn = lobbyButtons.Single(b => b.Text == "Profile & History");
      lbTabBtn.EmitSignal(BaseButton.SignalName.Pressed);
      histTabBtn.EmitSignal(BaseButton.SignalName.Pressed);
      playTabBtn.EmitSignal(BaseButton.SignalName.Pressed);
    }
    finally {
      host.QueueFree();
    }

    // 5. Game.TryParseServerAddress: bare hostname triggers SRV (hasExplicitPort == false), explicit port sets true.
    var parseMethod = typeof(Game).GetMethod("TryParseServerAddress", BindingFlags.NonPublic | BindingFlags.Static);
    parseMethod.ShouldNotBeNull("Game.TryParseServerAddress must exist");

    object?[] srvArgs = ["poly.enn3.ovh", 6969, null, 0, false];
    ((bool)parseMethod!.Invoke(null, srvArgs)!).ShouldBeTrue();
    ((string)srvArgs[2]!).ShouldBe("poly.enn3.ovh");
    ((int)srvArgs[3]!).ShouldBe(6969);
    ((bool)srvArgs[4]!).ShouldBeFalse("Bare hostname must leave hasExplicitPort false so SRV lookup runs");

    object?[] explicitArgs = ["enn3.ovh:6969", 6969, null, 0, false];
    ((bool)parseMethod.Invoke(null, explicitArgs)!).ShouldBeTrue();
    ((string)explicitArgs[2]!).ShouldBe("enn3.ovh");
    ((int)explicitArgs[3]!).ShouldBe(6969);
    ((bool)explicitArgs[4]!).ShouldBeTrue("Explicit host:port must set hasExplicitPort true");

    object?[] ipv6Args = ["[::1]:7777", 6969, null, 0, false];
    ((bool)parseMethod.Invoke(null, ipv6Args)!).ShouldBeTrue();
    ((string)ipv6Args[2]!).ShouldBe("::1");
    ((int)ipv6Args[3]!).ShouldBe(7777);
    ((bool)ipv6Args[4]!).ShouldBeTrue();
  }
}
