namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Chickensoft.GoDotTest;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Shouldly;
// The first screen has the same name.
using Match = OpenPolytopia.Common.Gameplay.Game;

/// <summary>What the notes of the first match say, and when. The match is a real one, seen by one of its players.</summary>
public class FirstStepsTest(Node testScene) : TestClass(testScene) {
  private const uint SIZE = 11;
  private const uint ACCOUNT = 101;

  private static readonly Vector2I _capital = new(3, 3), _enemy = new(8, 8), _village = new(5, 3), _fruit = new(2, 3);

  /// <summary>Two capitals on a field, with a village not far from the first one and some fruit next to it.</summary>
  private static Match NewMatch(TribeType tribe = TribeType.Imperius, bool village = true, bool fruit = true) {
    var grid = new Grid(SIZE);
    for (var i = 0u; i < SIZE * SIZE; i++) grid[i] = new Tile(TileKind.Field) { Biome = tribe };
    var cities = new CityManager(grid);
    foreach (var (at, player) in ((Vector2I, int)[])[(_capital, 1), (_enemy, 2)]) {
      var id = cities.RegisterCity(at);
      grid.ModifyTile(at, (ref Tile tile) => (tile.Kind, tile.Modifier, tile.Owner) = (TileKind.Village, (int)VillageTileModifier.City, player));
      cities.ModifyCity(id, (ref CityData city) => (city.Capital, city.Owner, city.Level) = (true, player, 1));
      for (var y = -1; y <= 1; y++) {
        for (var x = -1; x <= 1; x++) {
          if (x != 0 || y != 0) grid.ModifyTile(at + new Vector2I(x, y), (ref Tile tile) => (tile.Owner, tile.City) = (player, (int)id));
        }
      }
    }
    if (village) {
      cities.RegisterCity(_village);
      grid.ModifyTile(_village, (ref Tile tile) => tile.Kind = TileKind.Village);
    }
    if (fruit) grid.ModifyTile(_fruit, (ref Tile tile) => tile.Modifier = (int)FieldTileModifier.Fruit);

    var (troops, tribes, buildings) = (new TroopManager(SIZE), new TribeManager(), new BuildingManager());
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    tribes.RegisterTribes(EmbeddedResources.LoadTribes()!);
    buildings.RegisterBuildings(EmbeddedResources.LoadBuildings()!);
    var game = new Match(grid, cities, troops, tribes, buildings, TechTreeDefinition.FromSerializedData(EmbeddedResources.LoadTechTree()!), [new Player(tribe, 1), new Player(TribeType.Bardur, 2)]);
    game.Start();
    return game;
  }

  /// <summary>What the first player knows of it.</summary>
  private static ClientGameState Seen(Match game) {
    var cells = SIZE * SIZE;
    var visible = game.GetVisibleTiles(1);
    var packet = new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 5, WorldSize = SIZE, Turn = game.Turn, CurrentPlayer = (uint)game.CurrentPlayer, Over = game.Over, Winner = (uint)game.Winner,
      Tiles = new ulong[cells], Troops = new uint[cells], TroopNotes = new uint[cells], TileOverlays = new byte[cells], TroopStatuses = new byte[cells], BuiltTurns = new uint[cells], FogMask = new byte[(cells + 7) / 8],
      Players = [.. game.Players.Select(player => new GamePlayerData {
        PlayerId = (uint)player.Id, AccountId = ACCOUNT + (uint)player.Id - 1, Name = $"Player {player.Id}", Tribe = (uint)player.Tribe, Stars = player.Stars, Alive = player.Alive, ResearchedTechs = [.. player.TechTree.ResearchedIds()],
      })],
    };
    foreach (var index in visible) {
      packet.FogMask[index >> 3] |= (byte)(1 << (int)(index & 7));
      (packet.Tiles[index], packet.Troops[index], packet.TroopNotes[index]) = (game.Grid[index].Raw, game.Troops[index].Raw, game.GetTroopNote(index).Raw);
    }
    var state = new ClientGameState();
    state.LoadState(packet, ACCOUNT);
    return state;
  }

  [Test]
  public void TestFirstTurnsGoThroughAllTheNotes() {
    var game = NewMatch();
    var steps = new FirstSteps();
    Hint? Look(Vector2I? selected = null, bool ground = false) => steps.Look(Seen(game), selected, ground);

    // First of all there is a unit to pick, and the village tells where to take it.
    var hint = Look().ShouldNotBeNull();
    (hint.Step, hint.Spot, hint.Tile).ShouldBe((Steps.Move, Spot.Tile, _capital));
    hint.Words.ShouldContain("Warrior");
    hint = Look(_capital).ShouldNotBeNull();
    (hint.Step, hint.Spot).ShouldBe((Steps.Move, Spot.Tile));
    hint.Words.ShouldContain("village");
    MatchExtensions.Distance(hint.Tile, _village).ShouldBe(1, "It has to go towards the village");
    Look(_capital, ground: true)!.Tile.ShouldBe(_capital, "Somebody who looks at the ground still has the unit to pick");

    game.MoveTroop(1, _capital, hint.Tile).ShouldBe(GameActionResult.Ok);
    var guest = hint.Tile;
    hint = Look(guest).ShouldNotBeNull();
    steps.Done.ShouldBe(Steps.Move);
    (hint.Step, hint.Spot, hint.Tile).ShouldBe((Steps.Harvest, Spot.Tile, _fruit));
    hint = Look(_fruit).ShouldNotBeNull();
    (hint.Step, hint.Spot).ShouldBe((Steps.Harvest, Spot.Card));
    hint.Words.ShouldContain("2★");

    game.Build(1, _fruit, BuildingType.Fruit).Result.ShouldBe(GameActionResult.Ok);
    hint = Look(_fruit).ShouldNotBeNull();
    (hint.Step, hint.Spot).ShouldBe((Steps.Research, Spot.Technologies));
    hint.Words.ShouldContain($"{game[1]!.Stars}★");

    game.ResearchTech(1, "hunting").ShouldBe(GameActionResult.Ok);
    hint = Look().ShouldNotBeNull();
    (hint.Step, hint.Spot, hint.Tile).ShouldBe((Steps.Train, Spot.Tile, _capital));
    (Look(_capital)!.Step, Look(_capital)!.Spot).ShouldBe((Steps.Train, Spot.Card));
    game.TrainTroop(1, _capital, TroopType.Warrior).ShouldBe(GameActionResult.Ok);

    hint = Look().ShouldNotBeNull();
    (hint.Step, hint.Spot).ShouldBe((Steps.EndTurn, Spot.EndTurn));
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    Look().ShouldBeNull("While the others play there is nothing to do");
    steps.Done.ShouldBe(Steps.Move | Steps.Harvest | Steps.Research | Steps.Train | Steps.EndTurn);
    game.EndTurn(2);

    // The unit walks into the village and has to wait there. In the meantime there is a book to know about.
    game.MoveTroop(1, guest, _village).ShouldBe(GameActionResult.Ok);
    hint = Look(_capital).ShouldNotBeNull();
    (hint.Step, hint.Spot).ShouldBe((Steps.Read, Spot.Rulebook));
    Look().ShouldBeNull("The rulebook is next to whatever is selected");
    steps.Finish(Steps.Read);
    Look(_capital).ShouldBeNull();
    game.EndTurn(1);
    game.EndTurn(2);

    hint = Look().ShouldNotBeNull();
    (hint.Step, hint.Spot, hint.Tile).ShouldBe((Steps.Take, Spot.Tile, _village));
    (Look(_village)!.Step, Look(_village)!.Spot).ShouldBe((Steps.Take, Spot.Card));
    game.Capture(1, _village).Result.ShouldBe(GameActionResult.Ok);
    Look(_village).ShouldBeNull();
    steps.IsOver.ShouldBeTrue();
  }

  [Test]
  public void TestWaitingInTheVillageIsPartOfTheFirstTurn() {
    var game = NewMatch(TribeType.Oumaji);
    var steps = new FirstSteps(Steps.Harvest | Steps.Research | Steps.Train);
    var hint = steps.Look(Seen(game), _capital).ShouldNotBeNull();
    // Riders get there at once.
    (hint.Step, hint.Tile).ShouldBe((Steps.Move, _village));
    game.MoveTroop(1, _capital, _village).ShouldBe(GameActionResult.Ok);
    hint = steps.Look(Seen(game), null).ShouldNotBeNull();
    hint.Step.ShouldBe(Steps.EndTurn);
    hint.Words.ShouldContain("Rider");
    hint.Words.ShouldContain("village");
  }

  [Test]
  public void TestWithoutVillagesOneGoesWhereNobodyHasBeen() {
    var game = NewMatch(village: false, fruit: false);
    var state = Seen(game);
    var hint = new FirstSteps().Look(state, _capital).ShouldNotBeNull();
    hint.Step.ShouldBe(Steps.Move);
    hint.Words.ShouldNotContain("village");
    hint.Words.ShouldNotContain("turn over", customMessage: "From the capital one sees two tiles away: the first step of a Warrior finds nothing new");
    hint.Tile.ShouldBe(_capital + Vector2I.One, "Most of the map is there");
  }

  [Test]
  public void TestNotesThatNobodyWantsDontComeBack() {
    var game = NewMatch();
    var steps = new FirstSteps();
    steps.Look(Seen(game), null)!.Step.ShouldBe(Steps.Move);
    steps.Finish(Steps.Move);
    steps.Look(Seen(game), null)!.Step.ShouldBe(Steps.Harvest);
    steps.Look(Seen(game), _capital)!.Step.ShouldBe(Steps.Harvest);
    steps.Finish(Steps.Harvest);
    // Nobody is told to pass the turn on while somebody can still do something.
    steps.Finish(Steps.Research);
    steps.Look(Seen(game), null).ShouldBeNull();
    new FirstSteps(Steps.All).Look(Seen(game), _capital).ShouldBeNull();
  }
}
