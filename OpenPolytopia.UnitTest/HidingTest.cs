namespace OpenPolytopia;

using System.Reflection;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;

/// <summary>What hides stays hidden: from those who are looking, from those who come back later, and from those who can count.</summary>
public class HidingTest {
  private const uint SIZE = 11;
  private static readonly GameData _data = GameData.LoadEmbedded();
  private static readonly Vector2I _mine = new(1, 1), _theirs = new(9, 9), _others = new(9, 1);

  /// <summary>Bare fields that everybody knows, with a capital for each player and these units.</summary>
  private static Game Craft(int players, params (Vector2I At, int Player, TroopType Type)[] units) => Craft(new byte[players], units);

  /// <param name="teams">The team of each player, 0 for those who play alone.</param>
  /// <param name="units">Who stands where.</param>
  private static Game Craft(byte[] teams, params (Vector2I At, int Player, TroopType Type)[] units) {
    var players = teams.Length;
    var grid = new Grid(SIZE);
    for (var i = 0u; i < SIZE * SIZE; i++) grid[i] = new Tile(TileKind.Field);
    var cities = new CityManager(grid);
    var troops = new TroopManager(SIZE);
    troops.RegisterTroops(_data.TroopsSerializedData);
    foreach (var (place, owner) in new[] { (_mine, 1), (_theirs, 2), (_others, 3) }.Take(players)) {
      var id = cities.RegisterCity(place);
      grid.ModifyTile(place, (ref Tile t) => (t.Kind, t.Modifier, t.Owner) = (TileKind.Village, (int)VillageTileModifier.City, owner));
      cities.ModifyCity(id, (ref CityData c) => (c.Owner, c.Level, c.Capital) = (owner, 3, true));
    }
    TribeType[] tribes = [TribeType.Imperius, TribeType.Bardur, TribeType.Oumaji];
    var game = new Game(grid, cities, troops, _data.Tribes, _data.Buildings, _data.TechTreeDefinition, [.. Enumerable.Range(1, players).Select(id => new Player(tribes[id - 1], id, teams[id - 1]))]);
    game.Start();
    foreach (var (index, _) in troops.Troops().ToList()) troops.DeleteTroop(grid.IndexToGridPosition(index));
    foreach (var (place, owner) in new[] { (_mine, 1), (_theirs, 2), (_others, 3) }.Take(players)) {
      var home = (uint)grid[place].City;
      var count = 0;
      foreach (var (at, player, type) in units.Where(unit => unit.Player == owner)) {
        troops.SpawnTroop(at, (uint)player, home, type);
        count++;
      }
      cities.ModifyCity(home, (ref CityData c) => c.Troops = count);
    }
    foreach (var player in game.Players) for (var i = 0u; i < SIZE * SIZE; i++) player.ExploredTiles.Add(i);
    return game;
  }

  /// <summary>A session where these players have looked at the board once.</summary>
  private static GameSession Watched(Game game) {
    var names = game.Players.ToDictionary(player => player.Id, player => $"Player {player.Id}");
    var session = (GameSession)Activator.CreateInstance(typeof(GameSession), BindingFlags.Instance | BindingFlags.NonPublic, null, [7ul, game, new Dictionary<int, uint>(), names, null, null, null], null)!;
    foreach (var player in game.Players) session.BuildState(player.Id);
    session.TakeUpdate();
    return session;
  }

  private static void Forget(Game game, int player, params Vector2I[] places) {
    foreach (var place in places) game[player]!.ExploredTiles.Remove(game.Grid.GridPositionToIndex(place));
  }

  private static int UnitsOf(ulong tile) => new Tile { Raw = tile }.GetCustomData<CityData>().Troops;

  [Fact]
  public void TestNobodyHearsThatACloakIsTrained() {
    var game = Craft(2);
    (game[1]!.Stars, var index) = (50, game.Grid.GridPositionToIndex(_mine));
    GameTestFixture.LearnEverything(game, 1);
    var session = Watched(game);
    game.TrainTroop(1, _mine, TroopType.Cloak).ShouldBe(GameActionResult.Ok);
    game.IsTroopHiddenFrom(2, _mine).ShouldBeTrue();

    var update = session.TakeUpdate();
    var theirs = session.FilterUpdateFor(2, update);
    session.TracesFor(2, theirs).ShouldBeNull();
    theirs.Tiles.ShouldBeEmpty("Not even that something has happened there");
    UnitsOf(session.BuildState(2).Tiles[index]).ShouldBe(0, "They can't count them when they come back either");
    UnitsOf(session.FilterUpdateFor(1, update).Tiles.ShouldHaveSingleItem().Tile).ShouldBe(1, "It's their city");
    UnitsOf(session.BuildState(1).Tiles[index]).ShouldBe(1);
    UnitsOf(session.BuildState().Tiles[index]).ShouldBe(1);
  }

  /// <summary>An ice bank knows about ice where nobody has been: that's between the bank and its owner.</summary>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void TestTheBooksOfABankStayInTheFamily(bool isGuarded) {
    var (bank, lake) = (_mine + Vector2I.One, new Vector2I(5, 5));
    (Vector2I, int, TroopType)[] guards = isGuarded ? [(bank, 1, TroopType.Warrior)] : [];
    var game = Craft([1, 2, 1], guards);
    var index = game.Grid.GridPositionToIndex(bank);
    game.Grid.ModifyTile(bank, (ref Tile t) => {
      (t.Owner, t.City) = (1, game.Grid[_mine].City);
      Construction.Place(ref t, BuildingType.IceBank, game.Buildings[BuildingType.IceBank]!);
    });
    game.Grid.ModifyTile(lake, (ref Tile t) => t.Kind = TileKind.Water);
    foreach (var player in game.Players) Forget(game, player.Id, lake);
    var session = Watched(game);
    uint BooksOf(ulong tile) => new Tile { Raw = tile }.GetCustomData<SiteData>().Frozen;

    // Somebody whom nobody has met yet walks along a lake.
    game.SetOverlay(lake, TileOverlay.Ice);
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    var update = session.TakeUpdate();
    uint? NewsFor(int viewer) => session.FilterUpdateFor(viewer, update).Tiles.Where(tile => tile.Index == index).Select(tile => (uint?)BooksOf(tile.Tile)).SingleOrDefault();
    (NewsFor(1), NewsFor(3)).ShouldBe((1u, 1u));
    NewsFor(2).ShouldBeNull("Not even that something has been written down");
    session.TracesFor(2, session.FilterUpdateFor(2, update)).ShouldBeNull("There is nothing to see from outside");
    new[] { 1, 2, 3 }.Select(viewer => BooksOf(session.BuildState(viewer).Tiles[index])).ShouldBe([1u, 0u, 1u]);
    BooksOf(session.BuildState().Tiles[index]).ShouldBe(1u, "Whoever only watches knows everything");
  }

  /// <summary>Which city a unit comes from is for those who live there: the others could tell who is missing.</summary>
  [Fact]
  public void TestWhereUnitsComeFromStaysInTheFamily() {
    var (here, there) = (_mine + Vector2I.One, _mine + new Vector2I(2, 1));
    var game = Craft([1, 2, 1], (here, 1, TroopType.Warrior));
    var home = (uint)game.Grid[_mine].City;
    uint HomeOf(uint troop) => new TroopData { Raw = troop }.City;
    var session = Watched(game);
    var index = game.Grid.GridPositionToIndex(here);
    (HomeOf(session.BuildState(1).Troops[index]), HomeOf(session.BuildState(2).Troops[index]), HomeOf(session.BuildState(3).Troops[index])).ShouldBe((home, 0u, home));
    var (seen, real) = (new TroopData { Raw = session.BuildState(2).Troops[index] }, game.Troops[here]);
    (seen.Type, seen.Player, seen.Hp).ShouldBe((real.Type, real.Player, real.Hp), "Everything else is there to see");

    game.MoveTroop(1, here, there).ShouldBe(GameActionResult.Ok);
    var update = session.TakeUpdate();
    index = game.Grid.GridPositionToIndex(there);
    uint HomeFor(int viewer) => HomeOf(session.FilterUpdateFor(viewer, update).Tiles.Single(tile => tile.Index == index).Troop);
    (HomeFor(1), HomeFor(2), HomeFor(3)).ShouldBe((home, 0u, home));
    HomeOf(session.BuildState().Troops[index]).ShouldBe(home, "Whoever only watches knows everything");
  }

  /// <summary>A cloak that the other one doesn't see goes home for good.</summary>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task TestNobodyIsToldThatItLeaves(bool isAway) {
    var (cloak, start, end) = (new Vector2I(4, 4), new Vector2I(1, 6), new Vector2I(1, 7));
    using var db = new TempDatabase();
    ulong gameId;
    string one, two;
    await using (var first = await TestServer.StartAsync(db.Path)) {
      using var match = await first.StartMatchAsync("cloak_one", "cloak_two");
      (gameId, one, two) = (match.Id, match.A.Token, match.B.Token);
    }
    var game = Craft(2, (cloak, 1, TroopType.Cloak), (start, 1, TroopType.Warrior));
    GameTestFixture.LearnEverything(game, 1);
    db.ReplaceGame(gameId, game.ToSnapshot());

    await using var second = await TestServer.StartAsync(db.Path);
    using var a = await second.ResumeAsync(one);
    using var b = await second.ResumeAsync(two);
    var turn = (await a.JoinGameAsync(gameId)).Turn;
    (await b.JoinGameAsync(gameId)).Troops[(cloak.Y * (int)SIZE) + cloak.X].ShouldBe(0u);
    if (isAway) await b.RequestAsync<MembershipResultPacket>(new LeaveGamePacket { GameId = gameId });

    (await a.RequestAsync<TileActionResponsePacket>(new TileActionPacket { GameId = gameId, ExpectedTurn = turn, Position = cloak, Action = (uint)TileActionKind.Disband })).Result.ShouldBe(GameActionResult.Ok);
    // Everybody sees what comes next: whatever there was to say about the cloak would have come before.
    (await a.RequestAsync<MoveTroopResponsePacket>(new MoveTroopPacket { GameId = gameId, ExpectedTurn = turn, From = start, To = end })).Result.ShouldBe(GameActionResult.Ok);
    if (isAway) await b.SendAsync(new JoinGamePacket { GameId = gameId });
    (await b.ExpectAsync<TroopMovedPacket>(p => p.GameId == gameId)).From.ShouldBe(start);
    var wait = TimeSpan.FromMilliseconds(150);
    (await b.TryReceiveAsync<TileActionAppliedPacket>(p => p.GameId == gameId, wait)).ShouldBeNull();
    (await b.TryReceiveAsync<LandChangedPacket>(p => p.GameId == gameId, wait)).ShouldBeNull();
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task TestNobodyIsToldWhereItWalks(bool isAway) {
    var (from, to) = (new Vector2I(4, 4), new Vector2I(5, 4));
    using var db = new TempDatabase();
    ulong gameId;
    string one, two;
    await using (var first = await TestServer.StartAsync(db.Path)) {
      using var match = await first.StartMatchAsync("walk_one", "walk_two");
      (gameId, one, two) = (match.Id, match.A.Token, match.B.Token);
    }
    db.ReplaceGame(gameId, Craft(2, (from, 1, TroopType.Cloak)).ToSnapshot());

    await using var second = await TestServer.StartAsync(db.Path);
    using var a = await second.ResumeAsync(one);
    using var b = await second.ResumeAsync(two);
    var turn = (await a.JoinGameAsync(gameId)).Turn;
    await b.JoinGameAsync(gameId);
    if (isAway) await b.RequestAsync<MembershipResultPacket>(new LeaveGamePacket { GameId = gameId });
    (await a.RequestAsync<MoveTroopResponsePacket>(new MoveTroopPacket { GameId = gameId, ExpectedTurn = turn, From = from, To = to })).Result.ShouldBe(GameActionResult.Ok);
    if (isAway) await b.SendAsync(new JoinGamePacket { GameId = gameId });
    (await b.TryReceiveAsync<TroopMovedPacket>(p => p.GameId == gameId, TimeSpan.FromMilliseconds(400))).ShouldBeNull();
  }

  /// <summary>
  /// The dragon of a third player breathes on a tile that the second one doesn't know, and what stands next to it burns. They hear
  /// nothing about the dragon, but whoever they were looking at is gone.
  /// </summary>
  [Fact]
  public void TestWhoeverWasCaughtHidingDoesNotStayAsAGhost() {
    var (watcher, cloak, target, dragon) = (new Vector2I(3, 3), new Vector2I(4, 4), new Vector2I(5, 5), new Vector2I(7, 7));
    var game = Craft(3, (watcher, 2, TroopType.Warrior), (cloak, 1, TroopType.Cloak), (target, 1, TroopType.Warrior), (dragon, 3, TroopType.FireDragon));
    Burn(game, dragon, target, out var session);
    game.Troops[cloak].IsValid().ShouldBeFalse("It burns");
    var traces = session.TracesFor(2, session.FilterUpdateFor(2, session.TakeUpdate())).ShouldNotBeNull();
    var left = traces.Update.Tiles.ShouldHaveSingleItem();
    (left.Index, left.Troop).ShouldBe((game.Grid.GridPositionToIndex(cloak), 0u));
  }

  [Fact]
  public void TestEverybodyCountsTheirOwn() {
    var (soldier, target, dragon) = (new Vector2I(4, 4), new Vector2I(5, 5), new Vector2I(7, 7));
    var game = Craft(3, (soldier, 2, TroopType.Warrior), (new Vector2I(1, 9), 2, TroopType.Warrior), (target, 1, TroopType.Warrior), (dragon, 3, TroopType.FireDragon));
    game.Troops.ModifyTroop(soldier, (ref TroopData troop) => troop.Hp = 1);
    Burn(game, dragon, target, out var session);
    game.Troops[soldier].IsValid().ShouldBeFalse();
    var tiles = session.TracesFor(2, session.FilterUpdateFor(2, session.TakeUpdate())).ShouldNotBeNull().Update.Tiles;
    tiles.Select(tile => tile.Index).ShouldBe([game.Grid.GridPositionToIndex(soldier), game.Grid.GridPositionToIndex(_theirs)], ignoreOrder: true);
    UnitsOf(tiles.Single(tile => tile.Index == game.Grid.GridPositionToIndex(_theirs)).Tile).ShouldBe(1, "There is room for another one now");
  }

  /// <summary>What somebody has researched is only for themselves and their team mates, until the match is over.</summary>
  [Fact]
  public void TestNobodyReadsTheBooksOfAnOpponent() {
    var game = Craft([1, 1, 0]);
    var session = Watched(game);
    List<uint> WhoIsKnownTo(int viewer) => [.. session.BuildState(viewer).Players.Where(player => player.ResearchedTechs.Count > 0).Select(player => player.PlayerId)];
    WhoIsKnownTo(1).ShouldBe([1u, 2u]);
    WhoIsKnownTo(3).ShouldBe([3u]);
    game[1]!.Stars = 50;
    game.ResearchTech(1, TechIds.CLIMBING).ShouldBe(GameActionResult.Ok);
    var news = session.TakeUpdate();
    session.FilterUpdateFor(2, news).Players.Single(player => player.PlayerId == 1).ResearchedTechs.ShouldContain(TechIds.CLIMBING);
    session.FilterUpdateFor(3, news).Players.Single(player => player.PlayerId == 1).ResearchedTechs.ShouldBeEmpty();
    game.Finish();
    WhoIsKnownTo(3).ShouldBe([1u, 2u, 3u]);
  }

  /// <summary>But everybody can see that a unit has dug itself in: then it's harder to hurt.</summary>
  [Fact]
  public void TestCoverCanBeSeenByWhoeverSeesTheUnit() {
    var hill = new Vector2I(5, 5);
    var game = Craft(2, (hill, 1, TroopType.Warrior), (new Vector2I(6, 6), 2, TroopType.Warrior));
    game.Grid.ModifyTile(hill, (ref Tile t) => t.Kind = TileKind.Mountain);
    var session = Watched(game);
    game[1]!.Stars = 50;
    game.ResearchTech(1, TechIds.CLIMBING).ShouldBe(GameActionResult.Ok);
    var seen = session.TracesFor(2, session.FilterUpdateFor(2, session.TakeUpdate())).ShouldNotBeNull().Update.Tiles.ShouldHaveSingleItem();
    (seen.Index, (TroopStatusFlags)seen.TroopStatus).ShouldBe((game.Grid.GridPositionToIndex(hill), TroopStatusFlags.Covered));
    ((TroopStatusFlags)session.BuildState(2).TroopStatuses[seen.Index]).ShouldBe(TroopStatusFlags.Covered);
    // The rules keep it to themselves: nothing of it is saved.
    game.GetTroopStatus(hill).ShouldBe(TroopStatusFlags.None);
  }

  private static void Burn(Game game, Vector2I dragon, Vector2I target, out GameSession session) {
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    Forget(game, 2, target, dragon);
    session = Watched(game);
    game.Attack(3, dragon, target).Result.ShouldBe(GameActionResult.Ok);
    (session.HasExplored(2, dragon), session.HasExplored(2, target)).ShouldBe((false, false));
  }
}
