namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Common.Network;
using Common.Network.Packets;
using Server;
using Shouldly;

/// <summary>Whose pieces they are: the paints on the shelf, who gets which one, and how all of it finds its way to the others.</summary>
public class KitTest {
  private const uint HOST = 1, GUEST = 2, OTHER = 3;
  private static readonly Kit _painted = new() {
    Paint = 6, Stand = StandWood.Ebony, Shape = CrestShape.Hexagon, Pattern = CrestPattern.Chevron, SecondPaint = 18, Symbol = CrestSymbol.Owl, Ink = 17, Cheer = Cheer.Somersault
  };

  private static LobbyPlayerData Seat(uint id, byte favorite = 0, byte paint = 0, bool isBot = false) => new() { PlayerId = id, Name = $"p{id}", IsBot = isBot, Paint = paint, Kit = new Kit { Paint = favorite } };

  [Fact]
  public void TestThereIsPaintForEverybody() {
    Paints.All.Count.ShouldBe(Paints.COUNT + 1);
    Paints.All.Select(paint => paint.Name).Distinct().Count().ShouldBe(Paints.All.Count);
    Paints.COUNT.ShouldBeGreaterThanOrEqualTo((byte)LobbyRules.MaxPlayersFor(LobbyRules.MAX_WORLD_SIZE));
    // Nobody has chosen anything: the first ones on the shelf, as before there was anything to choose.
    var seats = Enumerable.Range(1, 16).Select(i => Seat((uint)i, isBot: i > 3)).ToList();
    Paints.Settle(seats);
    seats.Take(10).Select(seat => (int)seat.Paint).ShouldBe(Enumerable.Range(1, 10));
    seats.Select(seat => seat.Paint).Distinct().Count().ShouldBe(seats.Count);
    // As long as there are enough of them, none looks like another.
    foreach (var (one, other) in seats.Take(12).SelectMany((seat, i) => seats.Take(12).Skip(i + 1).Select(next => (seat, next)))) Paints.AreAlike(one.Paint, other.Paint).ShouldBeFalse($"{one.Paint} and {other.Paint}");
  }

  [Fact]
  public void TestTwoPaintsThatLookTheSameAreTheSame() {
    Paints.AreAlike(1, 12).ShouldBeTrue("Two blues");
    Paints.AreAlike(1, 2).ShouldBeFalse();
    for (var paint = (byte)1; paint <= Paints.COUNT; paint++) Paints.AreAlike(paint, paint).ShouldBeTrue();

    // Whoever sits down first gets it. The second one with the same taste gets something else, and bots what is left.
    List<LobbyPlayerData> seats = [Seat(9, favorite: 5, isBot: true), Seat(HOST, favorite: 5), Seat(GUEST, favorite: 5), Seat(OTHER, favorite: 12)];
    Paints.Settle(seats);
    (seats[1].Paint, seats[2].Paint, seats[3].Paint).ShouldBe(((byte)5, (byte)1, (byte)2), "Blue is taken, and so is the other one");
    seats[0].Paint.ShouldBe((byte)3);
    // Whoever has one keeps it, whatever happens around them.
    seats.RemoveAt(1);
    var before = seats.Select(seat => seat.Paint).ToList();
    Paints.Settle(seats);
    seats.Select(seat => seat.Paint).ShouldBe(before);
  }

  [Fact]
  public void TestEverybodyPaintsTheirOwnPieces() {
    var lobbies = new LobbyManager();
    lobbies.CreateLobby(4, 14, Seat(HOST, favorite: 7), out var table).ShouldBe(LobbyActionResult.Ok);
    lobbies.JoinLobby(table!.Id, Seat(GUEST, favorite: 7)).ShouldBe(LobbyActionResult.Ok);
    lobbies.AddBot(table.Id, HOST, 2, 0, 0, [0, 1, 2, 3], out var bot).ShouldBe(LobbyActionResult.Ok);
    (table[HOST]!.Paint, table[GUEST]!.Paint, table[bot]!.Paint).ShouldBe(((byte)7, (byte)1, (byte)2));

    lobbies.SetPaint(table.Id, GUEST, GUEST, 7).ShouldBe(LobbyActionResult.PaintTaken);
    lobbies.SetPaint(table.Id, GUEST, HOST, 9).ShouldBe(LobbyActionResult.NotHost);
    lobbies.SetPaint(table.Id, HOST, GUEST, 9).ShouldBe(LobbyActionResult.NotHost, "Not even the host");
    lobbies.SetPaint(table.Id, GUEST, bot, 9).ShouldBe(LobbyActionResult.NotHost);
    foreach (var none in (byte[])[0, Paints.COUNT + 1, 255]) lobbies.SetPaint(table.Id, GUEST, GUEST, none).ShouldBe(LobbyActionResult.InvalidParameters);
    // Bots don't mind.
    lobbies.SetPaint(table.Id, GUEST, GUEST, 2).ShouldBe(LobbyActionResult.Ok);
    (table[HOST]!.Paint, table[GUEST]!.Paint, table[bot]!.Paint).ShouldBe(((byte)7, (byte)2, (byte)1));
    lobbies.SetPaint(table.Id, HOST, bot, 2).ShouldBe(LobbyActionResult.PaintTaken);
    lobbies.SetPaint(table.Id, HOST, bot, 18).ShouldBe(LobbyActionResult.Ok);
    table[bot]!.Paint.ShouldBe((byte)18);
  }

  [Fact]
  public void TestTheFriendsAtHomeTellTheHost() {
    var lobbies = new LobbyManager { IsAtHome = () => true };
    lobbies.CreateLobby(3, 14, Seat(HOST), out var table).ShouldBe(LobbyActionResult.Ok);
    lobbies.JoinLobby(table!.Id, Seat(GUEST)).ShouldBe(LobbyActionResult.Ok);
    lobbies.SetPaint(table.Id, HOST, GUEST, 9).ShouldBe(LobbyActionResult.Ok);
    table[GUEST]!.Paint.ShouldBe((byte)9);
  }

  [Fact]
  public void TestANewCoatOfPaintGetsToTheTable() {
    var lobbies = new LobbyManager();
    lobbies.CreateLobby(4, 14, Seat(HOST), out var table).ShouldBe(LobbyActionResult.Ok);
    lobbies.JoinLobby(table!.Id, Seat(GUEST, favorite: 9)).ShouldBe(LobbyActionResult.Ok);
    lobbies.Repaint(HOST, _painted).ShouldBe([table]);
    (table[HOST]!.Paint, table[HOST]!.Kit).ShouldBe(((byte)6, _painted));
    // What somebody else plays with stays with them.
    lobbies.Repaint(HOST, _painted with { Paint = 9 });
    (table[HOST]!.Paint, table[HOST]!.Kit.Paint, table[GUEST]!.Paint).ShouldBe(((byte)6, (byte)9, (byte)9));
    lobbies.Repaint(OTHER, _painted).ShouldBeEmpty();
  }

  [Fact]
  public void TestANewCrestLeavesThePaintOfTheTableAlone() {
    var lobbies = new LobbyManager();
    lobbies.CreateLobby(4, 14, Seat(HOST, favorite: 6), out var table).ShouldBe(LobbyActionResult.Ok);
    lobbies.SetPaint(table!.Id, HOST, HOST, 9).ShouldBe(LobbyActionResult.Ok);
    var crest = new Kit { Paint = 6, Symbol = CrestSymbol.Crab };
    lobbies.Repaint(HOST, crest).ShouldBe([table]);
    (table[HOST]!.Paint, table[HOST]!.Kit).ShouldBe(((byte)9, crest), "It was chosen for this table, and the favorite is still the same");
    lobbies.Repaint(HOST, crest with { Paint = 2 });
    table[HOST]!.Paint.ShouldBe((byte)2, "A new favorite is something else");
  }

  [Fact]
  public void TestAKitGoesThroughTheWire() {
    List<byte> bytes = [];
    _painted.Serialize(bytes);
    var (read, index) = (new Kit(), 0u);
    read.Deserialize([.. bytes], ref index);
    (read, index).ShouldBe((_painted, (uint)bytes.Count));
    JsonSerializer.Deserialize<Kit>(JsonSerializer.Serialize(_painted, new JsonSerializerOptions { IncludeFields = true }), new JsonSerializerOptions { IncludeFields = true }).ShouldBe(_painted);

    default(Kit).IsValid.ShouldBeTrue("Whoever has never painted anything has one, too");
    _painted.IsValid.ShouldBeTrue();
    foreach (var broken in (Kit[])[_painted with { Paint = 21 }, _painted with { SecondPaint = 99 }, _painted with { Ink = 200 }, _painted with { Stand = (StandWood)60 }, _painted with { Shape = (CrestShape)60 },
      _painted with { Pattern = (CrestPattern)60 }, _painted with { Symbol = (CrestSymbol)160 }, _painted with { Cheer = (Cheer)60 }]) broken.IsValid.ShouldBeFalse($"{broken}");
  }

  [Fact]
  public void TestEveryBotHasACrest() {
    var kits = BotCast.Names.ToDictionary(name => name, BotCast.KitOf);
    foreach (var (name, kit) in kits) {
      kit.IsValid.ShouldBeTrue(name);
      (kit.Symbol, kit.Pattern).ShouldNotBe((CrestSymbol.None, CrestPattern.Plain), name);
      kit.Paint.ShouldBe((byte)0, "They play with whatever is left");
      Paints.AreAlike(kit.Ink, kit.SecondPaint).ShouldBeFalse($"{name}: nobody could see it");
      BotCast.KitOf(name).ShouldBe(kit);
    }
    kits.Values.Distinct().Count().ShouldBeGreaterThan(kits.Count - 3);
    BotCast.KitOf("Somebody from an old match").IsValid.ShouldBeTrue();
  }

  // With a real server ----------------------------------------------------------------------------------------------------------------

  private static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

  [Fact]
  public async Task TestTheServerKeepsThePiecesOfEverybody() {
    using var db = new TempDatabase();
    var at = Now;
    string token, name;
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var clara = await server.RegisterAsync("kit_clara");
      (token, name) = (clara.Token, clara.Name);
      await clara.SendAsync(new SetKitPacket { Kit = _painted, ChangedAt = at });
      // Neither an older set nor something that isn't one takes its place.
      await clara.SendAsync(new SetKitPacket { Kit = new Kit { Paint = 3 }, ChangedAt = at - 1000 });
      await clara.SendAsync(new SetKitPacket { Kit = new Kit { Paint = 77 }, ChangedAt = at + 1000 });
      await clara.SendAsync(new SetKitPacket { Kit = new Kit { Paint = 4 }, ChangedAt = at + (3L * 24 * 60 * 60 * 1000) });
      await clara.GetLobbiesAsync();
      (await clara.ResumeAsync(token)).Kit.ShouldBe(_painted);
    }
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var clara = await server.ConnectAsync();
      var welcome = await clara.LoginAsync(name);
      (welcome.Kit, welcome.KitChangedAt).ShouldBe((_painted, at));
      using var dario = await server.RegisterAsync("kit_dario");
      (await dario.ResumeAsync(dario.Token)).KitChangedAt.ShouldBe(0, "He has never painted anything");
    }
  }

  [Fact]
  public async Task TestEverybodyAtTheTableSeesIt() {
    await using var server = await TestServer.StartTempAsync();
    using var clara = await server.RegisterAsync("kit_clara");
    using var dario = await server.RegisterAsync("kit_dario");
    await clara.SendAsync(new SetKitPacket { Kit = _painted, ChangedAt = Now });
    var table = await clara.CreateLobbyAsync(maxPlayers: 2, timerMode: 0);
    (await dario.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket { LobbyId = table.LobbyId, Tribe = 1 })).Result.ShouldBe(LobbyActionResult.Ok);
    var lobby = (await dario.GetLobbiesAsync()).Lobbies.Single();
    (lobby.Players[0].Kit, lobby.Players[0].Paint, lobby.Players[1].Paint).ShouldBe((_painted, (byte)6, (byte)1));

    (await dario.RequestAsync<HostActionResponsePacket>(new SetPaintPacket { LobbyId = table.LobbyId, PlayerId = dario.AccountId, Paint = 6 })).Result.ShouldBe(LobbyActionResult.PaintTaken);
    (await dario.RequestAsync<HostActionResponsePacket>(new SetPaintPacket { LobbyId = table.LobbyId, PlayerId = dario.AccountId, Paint = 19 })).Result.ShouldBe(LobbyActionResult.Ok);
    await clara.ExpectAsync<LobbyUpdatedPacket>(p => p.Lobby.Players.Count == 2 && p.Lobby.Players[1].Paint == 19);
    foreach (var player in (TestClient[])[clara, dario]) await player.SendAsync(new SetReadyPacket { LobbyId = table.LobbyId, Ready = true });
    var match = await dario.ExpectAsync<GameStatePacket>(p => p.GameId == table.LobbyId, TimeSpan.FromSeconds(30));
    match.Players.Select(p => ((int)p.Paint, p.Kit)).ShouldBe([(6, _painted), (19, default)]);
    (await dario.RequestAsync<MyGamesPacket>(new GetMyGamesPacket())).Games.Single().Players.Select(p => ((int)p.Paint, p.Kit)).ShouldBe([(6, _painted), (19, default)]);

    // The match goes on: the paint stays, and the rest changes with the next thing that happens.
    await clara.SendAsync(new SetKitPacket { Kit = _painted with { Paint = 2, Symbol = CrestSymbol.Crab }, ChangedAt = Now + 5000 });
    (await clara.EndTurnAsync(match.GameId, 1)).Result.ShouldBe(GameActionResult.Ok);
    var turn = await dario.ExpectAsync<TurnStartedPacket>();
    var her = turn.Update.Players.Single(p => p.PlayerId == 1);
    (her.Paint, her.Kit.Symbol).ShouldBe(((byte)6, CrestSymbol.Crab));
  }

  /// <summary>Somebody who only gets to see what happened a while ago sees the same pieces, also right after the start and after a restart.</summary>
  [Fact]
  public async Task TestWhoeverWatchesLaterSeesTheSamePieces() {
    using var db = new TempDatabase();
    ulong id;
    string token;
    async Task WatchAsync(TestClient viewer, string[] names) {
      var match = await viewer.RequestAsync<GameStatePacket>(new SpectateGamePacket { GameId = id });
      match.SpectatorDelayed.ShouldBeTrue();
      match.Players.Select(p => ((int)p.Paint, p.Kit)).ShouldBe([(6, _painted), (1, default)]);
      match.CityNames.Select(city => city.Name).ShouldBe(names);
    }
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var clara = await server.RegisterAsync("late_clara");
      using var dario = await server.RegisterAsync("late_dario");
      using var bea = await server.RegisterAsync("late_bea");
      token = bea.Token;
      await clara.SendAsync(new SetKitPacket { Kit = _painted, ChangedAt = Now });
      id = (await clara.RequestAsync<CreateLobbyResponsePacket>(new CreateLobbyPacket { MaxPlayers = 2, WorldSize = TestGames.WORLD_SIZE, TimerMode = 1, SpectatorDelay = true })).LobbyId;
      (await dario.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket { LobbyId = id })).Result.ShouldBe(LobbyActionResult.Ok);
      foreach (var player in (TestClient[])[clara, dario]) await player.SendAsync(new SetReadyPacket { LobbyId = id, Ready = true });
      var state = await clara.ExpectAsync<GameStatePacket>(p => p.GameId == id, TimeSpan.FromSeconds(30));
      await WatchAsync(bea, []);
      var home = new Grid(state.WorldSize).IndexToGridPosition((uint)Array.FindIndex(state.Tiles, raw => new Tile { Raw = raw } is { Kind: TileKind.Village, Owner: 1 }));
      (await clara.RequestAsync<CityRenamedPacket>(new RenameCityPacket { GameId = id, Position = home, Name = "Pizzaville" })).Result.ShouldBe(GameActionResult.Ok);
    }
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var bea = await server.ResumeAsync(token);
      await WatchAsync(bea, ["Pizzaville"]);
    }
  }

  /// <summary>Whoever is out still has cities, until somebody comes for them. They have nothing to say there any more.</summary>
  [Fact]
  public async Task TestWhoeverIsOutPaintsNoSigns() {
    var table = new LobbyData { Id = 1, MaxPlayers = 3, WorldSize = 14, Players = [Seat(HOST), Seat(GUEST), Seat(OTHER)] };
    var session = await new GameManager().CreateGameAsync(table, GameData.LoadEmbedded(), 5);
    var home = GameTestFixture.CapitalPos(session.Game, 2);
    session.RenameCity(2, home, "Dariopolis").ShouldBe(GameActionResult.Ok);
    session.Game.Resign(2).Result.ShouldBe(GameActionResult.Ok);
    session.Game.OwnedCities(2).ShouldBe(1u);
    session.RenameCity(2, home, "It's still mine").ShouldBe(GameActionResult.PlayerEliminated);
    session.CityNames.Values.ShouldBe(["Dariopolis"]);
  }

  /// <summary>A name that nobody could read, from somebody who has no business there: the answer has to fit in a packet, and says no.</summary>
  [Fact]
  public async Task TestNobodyHearsAgainWhatWasRefused() {
    await using var server = await TestServer.StartTempAsync();
    using var match = await server.StartMatchAsync("long_clara", "long_dario");
    using var stranger = await server.RegisterAsync("long_mallory");
    var endless = new string('x', (int)NetworkConstants.MAX_REQUEST_SIZE - 26);
    var tooLong = endless[..(CityNames.LONGEST + 1)];
    foreach (var (who, name) in new[] { (stranger, endless), (match.A, endless), (match.A, tooLong), (match.A, "Two\nlines") }) {
      var answer = await who.RequestAsync<CityRenamedPacket>(new RenameCityPacket { GameId = match.Id, Name = name });
      (answer.Result, answer.Name).ShouldBe((GameActionResult.InvalidParameters, ""), $"{name.Length} letters");
    }
    (await stranger.RequestAsync<CityRenamedPacket>(new RenameCityPacket { GameId = match.Id, Name = "Mine" })).Result.ShouldBe(GameActionResult.NotInGame);
  }

  [Fact]
  public async Task TestACityGetsAnotherName() {
    using var db = new TempDatabase();
    ulong id;
    string token;
    Godot.Vector2I home;
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var match = await server.StartMatchAsync("name_clara", "name_dario");
      (id, token) = (match.Id, match.A.Token);
      var state = await match.A.RequestAsync<GameStatePacket>(new GetGameStatePacket { GameId = id });
      state.CityNames.ShouldBeEmpty();
      var grid = new Grid(state.WorldSize);
      home = grid.IndexToGridPosition((uint)Array.FindIndex(state.Tiles, raw => new Tile { Raw = raw } is { Kind: TileKind.Village, Owner: 1 }));
      async Task<GameActionResult> Call(TestClient who, string name) => (await who.RequestAsync<CityRenamedPacket>(new RenameCityPacket { GameId = id, Position = home, Name = name })).Result;

      foreach (var place in new[] { home, home + new Godot.Vector2I(1, 0), new Godot.Vector2I(-1, 0) })
        (await match.B.RequestAsync<CityRenamedPacket>(new RenameCityPacket { GameId = id, Position = place, Name = "Dariopolis" })).Result.ShouldBe(GameActionResult.InvalidPosition, $"He has never been to {place}, and doesn't find out what is there");
      (await Call(match.A, new string('x', CityNames.LONGEST + 1))).ShouldBe(GameActionResult.InvalidParameters);
      (await Call(match.A, "Two\nlines")).ShouldBe(GameActionResult.InvalidParameters);
      (await match.A.RequestAsync<CityRenamedPacket>(new RenameCityPacket { GameId = id, Position = home + new Godot.Vector2I(1, 0), Name = "Nowhere" })).Result.ShouldNotBe(GameActionResult.Ok);
      (await Call(match.A, "  Pizzaville ")).ShouldBe(GameActionResult.Ok);
      // Whoever has never been there doesn't hear about it.
      (await match.B.TryReceiveAsync<CityRenamedPacket>(p => p.Result == GameActionResult.Ok, TimeSpan.FromMilliseconds(150))).ShouldBeNull();
      (await match.B.RequestAsync<GameStatePacket>(new GetGameStatePacket { GameId = id })).CityNames.ShouldBeEmpty();
    }
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var clara = await server.ResumeAsync(token);
      await clara.SendAsync(new JoinGamePacket { GameId = id });
      var state = await clara.ExpectAsync<GameStatePacket>(p => p.GameId == id);
      state.CityNames.Single().Name.ShouldBe("Pizzaville");
      new Grid(state.WorldSize).IndexToGridPosition(state.CityNames.Single().Index).ShouldBe(home);
      // Without a name it's the old one again.
      (await clara.RequestAsync<CityRenamedPacket>(new RenameCityPacket { GameId = id, Position = home })).Result.ShouldBe(GameActionResult.Ok);
      (await clara.RequestAsync<GameStatePacket>(new GetGameStatePacket { GameId = id })).CityNames.ShouldBeEmpty();
    }
  }
}
