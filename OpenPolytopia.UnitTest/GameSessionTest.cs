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

  [Fact]
  public async Task TestElyrionFeelRuinsUnderTheClouds() {
    var session = await _gameManager.CreateGameAsync(new LobbyData {
      Id = 4, MaxPlayers = 2, WorldSize = WORLD_SIZE, MapType = (uint)MapType.Dryland,
      Players = [
        new() { PlayerId = 100, Name = "One", Tribe = (uint)TribeType.Elyrion },
        new() { PlayerId = 101, Name = "Two", Tribe = (uint)TribeType.Bardur }
      ]
    }, _data, SEED);
    var game = session.Game;
    bool IsHiddenRuin(uint index) => game.Grid[index].Ruin && !game[1]!.ExploredTiles.Contains(index);
    var hidden = Enumerable.Range(0, (int)(WORLD_SIZE * WORLD_SIZE)).Select(i => (uint)i).Where(IsHiddenRuin).ToArray();
    hidden.ShouldNotBeEmpty();

    // Where, and nothing else about the tile.
    var state = RoundTrip(session.BuildState(1));
    state.SensedRuins.ShouldBe(hidden);
    hidden.ShouldAllBe(index => !state.IsTileExplored(index) && state.Tiles[index] == 0);
    session.BuildState(2).SensedRuins.ShouldBeEmpty();

    // One is opened by somebody else, another comes out of the fog.
    game.Grid.ModifyTile(hidden[0], (ref Tile t) => t.Ruin = false);
    if (hidden.Length > 1) game[1]!.ExploredTiles.Add(hidden[1]);
    session.FilterUpdateFor(1, session.TakeUpdate()).SensedRuins.ShouldBe(hidden.Skip(2));
  }

  [Fact]
  public async Task TestOnlyItsOwnSideFollowsAnExplorer() {
    var session = await _gameManager.CreateGameAsync(new LobbyData {
      Id = 5, MaxPlayers = 3, WorldSize = 14, MapType = (uint)MapType.Dryland,
      Players = [
        new() { PlayerId = 100, Name = "One", TeamId = 1 }, new() { PlayerId = 101, Name = "Two", TeamId = 1 },
        new() { PlayerId = 102, Name = "Three", TeamId = 2 }
      ]
    }, _data, SEED);
    var game = session.Game;
    var cityId = game.CityIdsOf(1).First();
    var city = game.Grid.IndexToGridPosition(game.Cities.GetIndex(cityId));
    game.Cities.ModifyCity(cityId, (ref CityData c) => (c.Level, c.PendingRewardLevel) = (2, 2));
    game.ChooseCityReward(1, city, 1).ShouldBe(GameActionResult.Ok);

    var update = session.TakeUpdate();
    update.ExplorerTrail.Length.ShouldBe(16);
    update.ExplorerTrail[0].ShouldBe(game.Grid.GridPositionToIndex(city));
    session.FilterUpdateFor(1, update).ExplorerTrail.ShouldBe(update.ExplorerTrail);
    session.FilterUpdateFor(2, update).ExplorerTrail.ShouldBe(update.ExplorerTrail);
    session.FilterUpdateFor(3, update).ExplorerTrail.ShouldBeEmpty();
    // It is old news afterwards.
    game.EndTurn(1);
    var next = session.TakeUpdate();
    (next.ExplorerTrail.Length, session.FilterUpdateFor(1, next).ExplorerTrail.Length).ShouldBe((0, 0));
  }

  [Fact]
  public async Task TestBuildStateMasksUnexploredTilesAndUnmaskedRemainsIntact() {
    var session = await CreateGameAsync();
    var p1 = session.Game.Players[0];
    var p2 = session.Game.Players[1];
    var cells = (int)(WORLD_SIZE * WORLD_SIZE);
    var expectedMaskLength = (cells + 7) / 8;

    var unmasked = RoundTrip(session.BuildState());
    unmasked.FogMask.ShouldBeEmpty();
    unmasked.IsTileExplored(0).ShouldBeTrue();
    unmasked.IsTileExplored((uint)(cells - 1)).ShouldBeTrue();

    var p2CapitalIndex = session.Game.Cities.GetIndex(session.Game.CityIdsOf(p2.Id).First());
    p1.ExploredTiles.ShouldNotContain(p2CapitalIndex);
    unmasked.Tiles[p2CapitalIndex].ShouldNotBe(0ul);
    unmasked.Troops[p2CapitalIndex].ShouldNotBe(0u);

    var masked = RoundTrip(session.BuildState(p1.Id));
    masked.FogMask.Length.ShouldBe(expectedMaskLength);
    masked.IsTileExplored(p2CapitalIndex).ShouldBeFalse();
    masked.Tiles[p2CapitalIndex].ShouldBe(0ul);
    masked.Troops[p2CapitalIndex].ShouldBe(0u);

    for (var i = 0u; i < (uint)cells; i++) {
      if (p1.ExploredTiles.Contains(i)) {
        masked.IsTileExplored(i).ShouldBeTrue();
        masked.Tiles[i].ShouldBe(session.Game.Grid[i].Raw);
        masked.Troops[i].ShouldBe(session.Game.Troops[i].Raw);
      }
      else {
        masked.IsTileExplored(i).ShouldBeFalse();
        masked.Tiles[i].ShouldBe(0ul);
        masked.Troops[i].ShouldBe(0u);
      }
    }

    // Unknown viewer falls back to unmasked state.
    session.BuildState(999).FogMask.ShouldBeEmpty();
  }

  [Fact]
  public async Task TestFilterUpdateForStripsUnexploredTilesForOpponent() {
    var session = await CreateGameAsync();
    var p1 = session.Game.Players[0];
    var p2 = session.Game.Players[1];
    var p1CapitalIndex = session.Game.Cities.GetIndex(session.Game.CityIdsOf(p1.Id).First());
    var p2CapitalIndex = session.Game.Cities.GetIndex(session.Game.CityIdsOf(p2.Id).First());
    var p1Capital = session.Game.Grid.IndexToGridPosition(p1CapitalIndex);
    var p2Capital = session.Game.Grid.IndexToGridPosition(p2CapitalIndex);

    p1.ExploredTiles.ShouldNotContain(p2CapitalIndex);
    p2.ExploredTiles.ShouldNotContain(p1CapitalIndex);

    session.HasExplored(p1.Id, p1Capital).ShouldBeTrue();
    session.HasExplored(p1.Id, p2Capital).ShouldBeFalse();
    session.HasExplored(p2.Id, p2Capital).ShouldBeTrue();
    session.HasExplored(p2.Id, p1Capital).ShouldBeFalse();
    session.HasExplored(999, p1Capital).ShouldBeFalse();
    session.HasExplored(p1.Id, new Godot.Vector2I(-1, 0)).ShouldBeFalse();
    session.HasExplored(p1.Id, new Godot.Vector2I(0, -1)).ShouldBeFalse();
    session.HasExplored(p1.Id, new Godot.Vector2I((int)WORLD_SIZE, 0)).ShouldBeFalse();
    session.HasExplored(p1.Id, new Godot.Vector2I(0, (int)WORLD_SIZE)).ShouldBeFalse();

    var p1Target = session.Game.ReachableTiles(p1.Id, p1Capital)
      .First(pos => pos != p1Capital && !p2.ExploredTiles.Contains(session.Game.Grid.GridPositionToIndex(pos)));
    var p1TargetIndex = session.Game.Grid.GridPositionToIndex(p1Target);
    session.Game.MoveTroop(p1.Id, p1Capital, p1Target).ShouldBe(GameActionResult.Ok);

    var fullUpdate = session.TakeUpdate();
    fullUpdate.Tiles.Add(new TileUpdate {
      Index = p2CapitalIndex, Tile = session.Game.Grid[p2CapitalIndex].Raw, Troop = session.Game.Troops[p2CapitalIndex].Raw
    });

    var p1Update = session.FilterUpdateFor(p1.Id, fullUpdate);
    p1Update.Players.Select(player => (player.PlayerId, player.Score, player.ResearchedTechs.Count > 0)).ShouldBe(fullUpdate.Players.Select(player => (player.PlayerId, player.Score, player.PlayerId == (uint)p1.Id)));
    p1Update.Tiles.All(t => p1.ExploredTiles.Contains(t.Index)).ShouldBeTrue();
    var p1Indices = p1Update.Tiles.Select(t => t.Index).ToHashSet();
    p1Indices.ShouldContain(p1CapitalIndex);
    p1Indices.ShouldContain(p1TargetIndex);
    p1Indices.ShouldNotContain(p2CapitalIndex);

    var p2Update = session.FilterUpdateFor(p2.Id, fullUpdate);
    p2Update.Players.Select(player => (player.PlayerId, player.Score, player.ResearchedTechs.Count > 0)).ShouldBe(fullUpdate.Players.Select(player => (player.PlayerId, player.Score, player.PlayerId == (uint)p2.Id)));
    p2Update.Tiles.All(t => p2.ExploredTiles.Contains(t.Index)).ShouldBeTrue();
    p2Update.Tiles.Count.ShouldBe(1);
    p2Update.Tiles[0].Index.ShouldBe(p2CapitalIndex);

    var unknownUpdate = session.FilterUpdateFor(999, fullUpdate);
    unknownUpdate.Players.ShouldBe(fullUpdate.Players);
    unknownUpdate.Tiles.ShouldBeEmpty();
  }
}
