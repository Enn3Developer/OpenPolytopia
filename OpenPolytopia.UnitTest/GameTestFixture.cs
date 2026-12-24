namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;
using Godot;
using Shouldly;

public static class GameTestFixture {
  public const uint SIZE = 8;
  private static readonly Vector2I[] _capitalPositions = [new(1, 1), new(6, 1), new(1, 6), new(6, 6)];

  public static Vector2I P(int x, int y) => new(x, y);

  public static Vector2I CapitalPos(Game game, int playerId) =>
    game.Grid.IndexToGridPosition(game.Cities.GetIndex(game.CityIdsOf(playerId).First()));

  public readonly record struct Pieces(Grid Grid, CityManager Cities, TroopManager Troops, TribeManager Tribes,
    BuildingManager Buildings, TechTreeDefinition TechTree, IReadOnlyList<Player> Players,
    IReadOnlyList<uint> CapitalIds);

  public static Pieces BuildPieces(int playerCount = 2) {
    if (playerCount < 2 || playerCount > _capitalPositions.Length) {
      throw new ArgumentOutOfRangeException(nameof(playerCount), playerCount,
        $"the fixture only has {_capitalPositions.Length} predefined, non-overlapping capital positions");
    }

    var grid = new Grid(SIZE);
    var (cities, troops, tribes, buildings) = (new CityManager(grid), new TroopManager(SIZE), new TribeManager(), new BuildingManager());
    troops.RegisterTroops(EmbeddedResources.LoadTroops().ShouldNotBeNull());
    tribes.RegisterTribes(EmbeddedResources.LoadTribes().ShouldNotBeNull());
    buildings.RegisterBuildings(EmbeddedResources.LoadBuildings().ShouldNotBeNull());
    var techTree = TechTreeDefinition.FromSerializedData(EmbeddedResources.LoadTechTree().ShouldNotBeNull());

    var players = new List<Player>(playerCount);
    var capitalIds = new List<uint>(playerCount);
    for (var i = 0; i < playerCount; i++) {
      players.Add(new Player(TribeType.Imperius, i + 1));
      capitalIds.Add(RegisterCapital(grid, cities, _capitalPositions[i], i + 1));
    }
    return new Pieces(grid, cities, troops, tribes, buildings, techTree, players, capitalIds);
  }

  public static Game NewGame(int playerCount = 2, GameSettings? settings = null) {
    var p = BuildPieces(playerCount);
    return new Game(p.Grid, p.Cities, p.Troops, p.Tribes, p.Buildings, p.TechTree, p.Players, settings);
  }

  /// <summary>A match that has just begun; units don't walk into the fog, so most tests want it out of the way.</summary>
  public static Game NewStartedGame(int playerCount = 2, GameSettings? settings = null, bool explored = true) {
    var game = NewGame(playerCount, settings);
    game.Start();
    if (explored) ExploreAll(game);
    return game;
  }

  /// <summary>Shows the whole map to everybody, without any of the rewards of finding it out.</summary>
  public static void ExploreAll(Game game) {
    foreach (var player in game.Players) {
      for (var index = 0u; index < game.Grid.Size * game.Grid.Size; index++) player.ExploredTiles.Add(index);
    }
    game.CountPoints();
  }

  /// <summary>Gives somebody all the technologies there are.</summary>
  public static void LearnEverything(Game game, int playerId) {
    var tree = game[playerId]!.TechTree;
    foreach (var tech in Enum.GetValues<BranchType>().SelectMany(branch => tree.Definition[branch])) tree.Research(tech);
    game.CountPoints();
  }

  /// <summary>Gives somebody technologies by the names that most tribes have for them.</summary>
  public static void Teach(Game game, int playerId, params ReadOnlySpan<string> techs) {
    var tree = game[playerId]!.TechTree;
    foreach (var tech in techs) tree.Research(tree.Definition.Resolve(tech)).ShouldBeTrue($"{tech} for {game[playerId]!.Tribe}");
  }

  /// <summary>A match between two tribes on dry fields, with nothing in the fog.</summary>
  public static Game NewDuel(TribeType first, TribeType second = TribeType.Imperius) {
    var pieces = BuildPieces();
    var game = new Game(pieces.Grid, pieces.Cities, pieces.Troops, pieces.Tribes, pieces.Buildings, pieces.TechTree,
      [new Player(first, 1), new Player(second, 2)]);
    game.Start();
    ExploreAll(game);
    game[1]!.Stars = 100;
    return game;
  }

  /// <summary>People of a city, the ones that made it grow included.</summary>
  public static int PeopleOf(Game game, int playerId = 1) {
    var city = game.Cities[game.CityIdsOf(playerId).First()];
    return city.Population + Enumerable.Range(2, city.Level - 1).Sum();
  }

  /// <summary>Points that change nothing else in a match, for who has to be ahead.</summary>
  public static void GiveParks(Game game, int playerId, int parks) {
    game.Cities.ModifyCity(game.CityIdsOf(playerId).First(), (ref CityData city) => city.Parks += parks);
    game.CountPoints();
  }

  /// <summary>Dice that always fall on the same side: the given share of whatever range is asked for.</summary>
  public sealed class LoadedDice(double share) : Random {
    public override int Next(int maxValue) => Math.Min(maxValue - 1, (int)(share * maxValue));
  }

  private static uint RegisterCapital(Grid grid, CityManager cities, Vector2I pos, int playerId) {
    var cityId = cities.RegisterCity(pos);
    grid.ModifyTile(pos, (ref Tile t) => {
      t.Kind = TileKind.Village;
      t.Modifier = (int)VillageTileModifier.City;
      t.Owner = playerId;
      t.Biome = TribeType.Imperius;
    });
    cities.ModifyCity(cityId, (ref CityData c) => {
      c.Capital = true;
      c.Owner = playerId;
      c.Level = 1;
    });
    for (var dy = -1; dy <= 1; dy++) {
      for (var dx = -1; dx <= 1; dx++) {
        var n = new Vector2I(pos.X + dx, pos.Y + dy);
        if (n.X is >= 0 and < (int)SIZE && n.Y is >= 0 and < (int)SIZE) {
          grid.ModifyTile(n, (ref Tile t) => {
            if (t.Owner == 0 && t.Kind != TileKind.Village) {
              t.Owner = playerId;
              t.City = (int)cityId;
            }
          });
        }
      }
    }
    return cityId;
  }
}
