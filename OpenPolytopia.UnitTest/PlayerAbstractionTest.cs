namespace OpenPolytopia;

using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Shouldly;

public class PlayerAbstractionTest {
  private sealed record TestBot(TribeType Tribe, int Id) : IPlayer;

  [Fact]
  public async Task AlternateParticipantCanGenerateAndPlay() {
    IPlayer[] players = [new Player(TribeType.Imperius, 1), new TestBot(TribeType.Imperius, 2)];
    var game = (await Field.OfMapAsync(MapType.Continents, 16, 42, players)).Start(players);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.CurrentPlayer.ShouldBe(2);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
  }
}
