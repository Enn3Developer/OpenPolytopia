namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;

/// <summary>Who knows the land around a place, but not the place itself, still sees what becomes of that land.</summary>
public class LandChangedTest {
  private const uint SIZE = 11;
  /// <summary>Where nobody lives yet, and the two capitals.</summary>
  private static readonly Vector2I _village = new(5, 5), _mine = new(1, 1), _theirs = new(9, 9);

  private static IEnumerable<Vector2I> Around(Vector2I middle, int radius = 1) =>
    from y in Enumerable.Range(-radius, (radius * 2) + 1)
    from x in Enumerable.Range(-radius, (radius * 2) + 1)
    where Math.Max(Math.Abs(x), Math.Abs(y)) == radius
    select middle + new Vector2I(x, y);

  /// <summary>A field with a village in the middle. The first player has a warrior on it, the second one has only been around it.</summary>
  private static Game Craft() {
    var field = new Field(SIZE);
    field.City(_mine, 1, isCapital: true, land: 0);
    field.City(_theirs, 2, isCapital: true, land: 0);
    field.City(_village, owner: 0);
    field.Troops.SpawnTroop(_village, 1, 0, TroopType.Warrior);
    var game = field.Start(TribeType.Imperius, TribeType.Bardur);
    var grid = game.Grid;
    for (var i = 0u; i < SIZE * SIZE; i++) game[1]!.ExploredTiles.Add(i);
    foreach (var place in Around(_village)) game[2]!.ExploredTiles.Add(grid.GridPositionToIndex(place));
    game[2]!.ExploredTiles.Remove(grid.GridPositionToIndex(_village));
    return game;
  }

  /// <summary>The second player looks at the board once, and then something happens.</summary>
  private static GameSession Watched(Game game) => GameTestFixture.Watch(game, 2);

  private static LandChangedPacket? Traces(GameSession session) => session.TracesFor(2, session.FilterUpdateFor(2, session.TakeUpdate()));
  private static List<Vector2I> Places(GameSession session, LandChangedPacket traces) => [.. traces.Update.Tiles.Select(tile => session.Game.Grid.IndexToGridPosition(tile.Index))];

  [Fact]
  public void TestLandAroundAnUnseenVillageChangesHands() {
    var session = Watched(Craft());
    session.HasExplored(2, _village).ShouldBeFalse();
    session.Game.Capture(1, _village).Result.ShouldBe(GameActionResult.Ok);

    var traces = Traces(session).ShouldNotBeNull();
    Places(session, traces).ShouldBe(Around(_village), ignoreOrder: true);
    var city = session.Game.Grid[_village].City;
    traces.Update.Tiles.ShouldAllBe(tile => new Tile { Raw = tile.Tile }.Owner == 1 && new Tile { Raw = tile.Tile }.City == city);

    // Later somebody has a look at the village itself, and gets nothing but that.
    session.Game[2]!.ExploredTiles.Add(session.Game.Grid.GridPositionToIndex(_village));
    Places(session, Traces(session).ShouldNotBeNull()).ShouldBe([_village]);
    Traces(session).ShouldBeNull("Nothing new under the sun");
  }

  /// <summary>Two others fight over a city that a third one has never seen: they get to see the smoke, and not a word more.</summary>
  [Fact]
  public void TestASiegeInTheFogCanBeSeenFromAfar() {
    var game = GameTestFixture.NewStartedGame(3);
    var city = GameTestFixture.CapitalPos(game, 2);
    var (index, camp) = (game.Grid.GridPositionToIndex(city), city + new Vector2I(-1, 1));
    foreach (var place in Around(city).Append(city)) game[1]!.ExploredTiles.Remove(game.Grid.GridPositionToIndex(place));
    game.Troops.DeleteTroop(city);
    game.Troops.SpawnTroop(camp, 3, 0, TroopType.Rider);
    var session = GameTestFixture.Watch(game);
    LandChangedPacket? News(GameUpdate? update = null) => session.TracesFor(1, session.FilterUpdateFor(1, update ?? session.TakeUpdate()));
    void Pass(params int[] players) {
      foreach (var player in players) game.EndTurn(player);
    }
    session.BuildState(1).Smoke.ShouldBeEmpty();
    Pass(1, 2);
    News();

    game.MoveTroop(3, camp, city).ShouldBe(GameActionResult.Ok);
    var siege = session.TakeUpdate();
    var news = News(siege).ShouldNotBeNull();
    (news.Update.Tiles.Count, news.Update.Smoke.Length).ShouldBe((0, 1));
    news.Update.Smoke.ShouldBe([index]);
    session.FilterUpdateFor(2, siege).Smoke.ShouldBeEmpty("Whoever can see the city doesn't need the smoke");
    News().ShouldBeNull("It goes on burning, and that's no news");
    session.BuildState(1).Smoke.ShouldBe([index], "Whoever comes back sees it, too");

    // As soon as it belongs to them they put the fire out.
    Pass(3, 1, 2);
    News();
    game.Capture(3, city).Result.ShouldBe(GameActionResult.Ok);
    News().ShouldNotBeNull().Update.Smoke.ShouldBeEmpty();

    // Somebody who doesn't want to be seen doesn't light one.
    game.Troops.DeleteTroop(city);
    game.Troops.SpawnTroop(city, 2, 0, TroopType.Warrior);
    game.SmokeInTheFog(1).ShouldBe([index]);
    game.Troops.DeleteTroop(city);
    game.Troops.SpawnTroop(city, 2, 0, TroopType.Cloak);
    game.SmokeInTheFog(1).ShouldBeEmpty();
  }

  [Fact]
  public void TestBordersThatGrowBelowTheClouds() {
    var game = Craft();
    game.Capture(1, _village).Result.ShouldBe(GameActionResult.Ok);
    game.Cities.ModifyCity((uint)game.Grid[_village].City, (ref CityData c) => (c.Level, c.PendingRewardLevel) = (4, 4));
    foreach (var place in Around(_village, 2).Take(3)) game[2]!.ExploredTiles.Add(game.Grid.GridPositionToIndex(place));
    var session = Watched(game);
    game.ChooseCityReward(1, _village, 0).ShouldBe(GameActionResult.Ok);
    var known = Around(_village, 2).Where(place => session.HasExplored(2, place)).ToList();
    known.Count.ShouldBeInRange(3, 15);
    Places(session, Traces(session).ShouldNotBeNull()).ShouldBe(known, ignoreOrder: true);
  }

  [Fact]
  public void TestWhoWantsToStayUnseenLeavesNoTraces() {
    var game = Craft();
    var (from, to) = (new Vector2I(4, 4), new Vector2I(4, 3));
    game.Troops.SpawnTroop(from, 1, 0, TroopType.Cloak);
    game[2]!.ExploredTiles.Add(game.Grid.GridPositionToIndex(to));
    var session = Watched(game);
    game.IsTroopHiddenFrom(2, from).ShouldBeTrue();
    game.MoveTroop(1, from, to).ShouldBe(GameActionResult.Ok);
    Traces(session).ShouldBeNull();

    // Everybody else does.
    game.Troops.SpawnTroop(new Vector2I(6, 6), 1, 0, TroopType.Warrior);
    session.TakeUpdate();
    game.MoveTroop(1, new Vector2I(6, 6), new Vector2I(7, 5)).ShouldBe(GameActionResult.Ok);
    var left = Traces(session).ShouldNotBeNull().Update.Tiles.ShouldHaveSingleItem();
    (session.Game.Grid.IndexToGridPosition(left.Index), left.Troop).ShouldBe((new Vector2I(6, 6), 0u));
  }

  /// <summary>A sign can only be read from close by, but then it says what everybody calls the place.</summary>
  [Fact]
  public void TestWhoeverFindsACityReadsItsSign() {
    var session = Watched(Craft());
    var game = session.Game;
    game.Capture(1, _village).Result.ShouldBe(GameActionResult.Ok);
    foreach (var (city, name) in new[] { (_village, "Pizzaville"), (_mine, "Crumbtown") }) session.RenameCity(1, city, name).ShouldBe(GameActionResult.Ok);
    // For now all they get to know is that the land around it belongs to somebody.
    var update = session.FilterUpdateFor(2, session.TakeUpdate());
    update.CityNames.ShouldBeEmpty();
    session.TracesFor(2, update).ShouldNotBeNull().Update.CityNames.ShouldBeEmpty();

    game[2]!.ExploredTiles.Add(game.Grid.GridPositionToIndex(_village));
    update = session.FilterUpdateFor(2, session.TakeUpdate());
    foreach (var names in new[] { update.CityNames, session.TracesFor(2, update).ShouldNotBeNull().Update.CityNames })
      names.Select(city => (game.Grid.IndexToGridPosition(city.Index), city.Name)).ShouldBe([(_village, "Pizzaville")]);
    session.FilterUpdateFor(2, session.TakeUpdate()).CityNames.ShouldBeEmpty("Nothing has changed there");
  }

  /// <summary>The same through the whole server, for somebody who is looking and for somebody who comes back later.</summary>
  [Fact]
  public async Task TestTheServerTellsWhatHasBecomeOfTheLand() {
    await using var server = await TestServer.StartTempAsync();
    using var match = await server.StartMatchAsync("land_one", "land_two");
    var (a, b, gameId) = (match.A, match.B, match.Id);
    await server.PutBoardAsync(match, Craft());

    var turn = (await a.JoinGameAsync(gameId)).Turn;
    var before = await b.JoinGameAsync(gameId);
    var ring = Around(_village).Select(place => (uint)((place.Y * (int)SIZE) + place.X)).ToList();
    ring.ShouldAllBe(index => before.IsTileExplored(index) && new Tile { Raw = before.Tiles[index] }.Owner == 0);

    (await a.RequestAsync<CaptureResponsePacket>(new CapturePacket { GameId = gameId, ExpectedTurn = turn, Position = _village })).Result.ShouldBe(GameActionResult.Ok);
    (await a.ExpectAsync<CityCapturedPacket>(p => p.GameId == gameId)).Position.ShouldBe(_village);
    var traces = await b.ExpectAsync<LandChangedPacket>(p => p.GameId == gameId);
    traces.Update.Tiles.Select(tile => tile.Index).ShouldBe(ring, ignoreOrder: true);
    traces.Update.Tiles.ShouldAllBe(tile => new Tile { Raw = tile.Tile }.Owner == 1);
    await b.ShouldNotHearAsync<CityCapturedPacket>(gameId, because: "Nobody has told them about the village");
  }
}
