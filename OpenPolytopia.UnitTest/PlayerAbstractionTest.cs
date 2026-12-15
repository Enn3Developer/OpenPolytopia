namespace OpenPolytopia;

using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Shouldly;

public class PlayerAbstractionTest {
  private sealed record TestBot(TribeType Tribe, int Id) : IPlayer;

  [Fact]
  public async Task AlternateParticipantCanGenerateAndPlay() {
    var p = GameTestFixture.BuildPieces();
    IPlayer[] players = [new Player(TribeType.Imperius, 1), new TestBot(TribeType.Imperius, 2)];
    var grid = new Grid(16);
    var cities = new CityManager(grid);
    await new TerrainGeneration(grid, cities, p.Tribes, players, 42).GenerateMapAsync();
    var troops = new TroopManager(16);
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    var game = new Game(grid, cities, troops, p.Tribes, p.Buildings, p.TechTree, players);
    game.Start();
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.CurrentPlayer.ShouldBe(2);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
  }
}
