namespace OpenPolytopia;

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
}
