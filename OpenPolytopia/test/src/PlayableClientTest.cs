namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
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
    }
    finally {
      host.QueueFree();
    }
  }

  private async Task WaitFramesAsync(int count) {
    var tree = TestScene.GetTree();
    for (var i = 0; i < count; i++) {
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
    // 1. All 12 Classic Tribes in EmbeddedResources + expected StartingUnit overrides.
    var tribesData = EmbeddedResources.LoadTribes();
    tribesData.ShouldNotBeNull();
    tribesData!.Tribes.Count.ShouldBe(12);
    var tribes = new TribeManager();
    tribes.RegisterTribes(tribesData);
    foreach (var tribeType in Enum.GetValues<TribeType>()) {
      tribes[tribeType].ShouldNotBeNull($"Tribe {tribeType} must exist in embedded tribes.json");
    }
    tribes[TribeType.Oumaji]!.StartingUnit.ShouldBe(TroopType.Rider);
    tribes[TribeType.Vengir]!.StartingUnit.ShouldBe(TroopType.Swordsman);
    tribes[TribeType.Hoodrick]!.StartingUnit.ShouldBe(TroopType.Archer);
    tribes[TribeType.Quetzali]!.StartingUnit.ShouldBe(TroopType.Defender);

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
      // Verify Lobby lists all 12 Classic Tribes.
      var network = new NetworkNode();
      host.AddChild(network);
      var lobby = new Lobby();
      host.AddChild(lobby);

      var optionButtons = new List<OptionButton>();
      CollectNodes(lobby, optionButtons);
      var tribeSelector = optionButtons.Single(ob => ob.ItemCount == 12);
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
}
