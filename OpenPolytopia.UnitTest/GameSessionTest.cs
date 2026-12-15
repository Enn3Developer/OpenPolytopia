namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Server;
using Shouldly;

public class GameSessionTest {
  private const int SEED = 5678;
  private const uint WORLD_SIZE = 11;
  private static readonly GameData _data = GameData.LoadEmbedded();
  private readonly GameManager _gameManager = new();

  private Task<GameSession> CreateGameAsync() => _gameManager.CreateGameAsync(new LobbyData {
    Id = 3, MaxPlayers = 2, WorldSize = WORLD_SIZE,
    Players = [new() { PlayerId = 100, Name = "One", Tribe = 0 }, new() { PlayerId = 101, Name = "Two", Tribe = 0 }]
  }, _data, SEED);

  private static T RoundTrip<T>(T packet) where T : IPacket, new() {
    List<byte> bytes = [];
    packet.Serialize(bytes);
    var deserialized = new T();
    var index = 0u;
    deserialized.Deserialize(bytes.ToArray(), ref index);
    index.ShouldBe((uint)bytes.Count);
    return deserialized;
  }

  [Fact]
  public async Task TestInitialSessionStateBuildStateAndTakeUpdate() {
    var session = await CreateGameAsync();
    session.PlayerIdOf(999).ShouldBe(0);
    var p = RoundTrip(session.BuildState());
    session.TakeUpdate().Tiles.ShouldBeEmpty();
    (p.Players[0].AccountId, p.Players[1].AccountId, p.Result, p.GameId, p.WorldSize, p.Turn, p.CurrentPlayer,
      p.Players.Count, p.Tiles.Length, p.Troops.Length)
      .ShouldBe((100u, 101u, GameActionResult.Ok, session.Id, WORLD_SIZE, session.Game.Turn, (uint)session.Game.CurrentPlayer,
        session.Game.Players.Count, (int)(WORLD_SIZE * WORLD_SIZE), (int)(WORLD_SIZE * WORLD_SIZE)));

    var player = session.Game.Players[0];
    var capital = session.Game.Grid.IndexToGridPosition(session.Game.Cities.GetIndex(session.Game.CityIdsOf(player.Id).First()));
    var target = session.Game.ReachableTiles(player.Id, capital).First(pos => pos != capital);
    session.Game.MoveTroop(player.Id, capital, target).ShouldBe(GameActionResult.Ok);

    var update = session.TakeUpdate();
    update.Tiles.Count.ShouldBe(2);
    var changed = update.Tiles.Select(t => t.Index).ToHashSet();
    changed.ShouldContain(session.Game.Grid.GridPositionToIndex(capital));
    changed.ShouldContain(session.Game.Grid.GridPositionToIndex(target));
  }
}
