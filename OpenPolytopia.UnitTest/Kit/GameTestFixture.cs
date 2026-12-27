namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Godot;
using Server;
using Shouldly;

/// <summary>The matches that most tests begin with, and what a test does to a match with its own hands, without asking the rules.</summary>
internal static class GameTestFixture {
  public const uint SIZE = Field.SMALL;

  public static Vector2I P(int x, int y) => new(x, y);

  // Matches -----------------------------------------------------------------------------------------------------------

  public static Game NewGame(int playerCount = 2, GameSettings? settings = null) =>
    Field.WithCapitals(playerCount).Seat(Field.PlayersOf(new TribeType[playerCount]), settings);

  /// <summary>A match that has just begun; units don't walk into the fog, so most tests want it out of the way.</summary>
  public static Game NewStartedGame(int playerCount = 2, GameSettings? settings = null, bool explored = true) {
    var game = NewGame(playerCount, settings);
    game.Start();
    if (explored) ExploreAll(game);
    return game;
  }

  /// <summary>A match between some tribes on dry fields, with nothing in the fog.</summary>
  public static Game NewMatch(TribeType first, TribeType second = TribeType.Imperius, params ReadOnlySpan<TribeType> others) {
    var game = Field.WithCapitals(others.Length + 2).Start([first, second, .. others]);
    ExploreAll(game);
    return game;
  }

  /// <summary>The same for two, where the first one can buy whatever they like.</summary>
  public static Game NewDuel(TribeType first, TribeType second = TribeType.Imperius) {
    var game = NewMatch(first, second);
    game[1]!.Stars = 100;
    return game;
  }

  /// <summary>Two against two, all of them from the same tribe.</summary>
  public static Game NewTeamGame(GameSettings? settings = null) => Field.WithCapitals(4).Start([
    new Player(TribeType.Imperius, 1, TeamId: 1), new Player(TribeType.Imperius, 2, TeamId: 1),
    new Player(TribeType.Imperius, 3, TeamId: 2), new Player(TribeType.Imperius, 4, TeamId: 2)
  ], settings);

  /// <summary>Puts a match away and opens it again, like a server that has been away in between.</summary>
  public static Game Reopen(Game game) => Field.Reopen(game.ToSnapshot());

  /// <summary>A match as a server has it, with nobody connected, where these players have looked at the board once.</summary>
  public static GameSession Watch(Game game, params ReadOnlySpan<int> viewers) {
    var session = new GameSession(7, game, game.Players.ToDictionary(player => player.Id, player => new Seat(0, $"Player {player.Id}")));
    foreach (var viewer in viewers) session.BuildState(viewer);
    session.TakeUpdate();
    return session;
  }

  // People -------------------------------------------------------------------------------------------------------------

  /// <summary>Shows the whole map to everybody, without any of the rewards of finding it out.</summary>
  public static void ExploreAll(Game game) {
    foreach (var player in game.Players) {
      for (var index = 0u; index < game.Grid.Size * game.Grid.Size; index++) player.ExploredTiles.Add(index);
    }
    Points.Count(game);
  }

  /// <summary>Gives somebody all the technologies there are.</summary>
  public static void LearnEverything(Game game, int playerId) {
    var tree = game[playerId]!.TechTree;
    foreach (var tech in Enum.GetValues<BranchType>().SelectMany(branch => tree.Definition[branch])) tree.Research(tech);
    Points.Count(game);
  }

  /// <summary>Gives somebody technologies by the names that most tribes have for them.</summary>
  public static void Teach(Game game, int playerId, params ReadOnlySpan<string> techs) {
    var tree = game[playerId]!.TechTree;
    foreach (var tech in techs) tree.Research(tree.Definition.Resolve(tech)).ShouldBeTrue($"{tech} for {game[playerId]!.Tribe}");
  }

  /// <summary>Everybody ends their turn, beginning with whoever is next, until a new round begins.</summary>
  public static void NextRound(Game game) {
    var turn = game.Turn;
    while (!game.Over && game.Turn == turn) game.EndTurn(game.CurrentPlayer).Result.ShouldBe(GameActionResult.Ok);
  }

  // The board ----------------------------------------------------------------------------------------------------------

  /// <summary>Turns tiles into another kind of land. Whatever is on them stays.</summary>
  public static void SetKind(Game game, TileKind kind, params ReadOnlySpan<Vector2I> positions) {
    foreach (var position in positions) game.Grid.ModifyTile(position, (ref Tile tile) => tile.Kind = kind);
  }

  /// <summary>Puts a unit on the board that no city has trained.</summary>
  public static void Put(Game game, Vector2I position, uint player, TroopType type, uint? hp = null) {
    game.Troops.SpawnTroop(position, player, 0, type);
    if (hp is { } left) game.Troops.ModifyTroop(position, (ref TroopData troop) => troop.Hp = left);
  }

  // Cities -------------------------------------------------------------------------------------------------------------

  public static Vector2I CapitalPos(Game game, int playerId) =>
    game.Grid.IndexToGridPosition(game.Cities.GetIndex(game.CityIdsOf(playerId).First()));

  /// <summary>Puts another city on the board of a match, or a village if it belongs to nobody, and returns its number.</summary>
  /// <param name="game">The match.</param>
  /// <param name="at">Where it is.</param>
  /// <param name="owner">Whose it is; 0 for a village.</param>
  /// <param name="level">How large it is.</param>
  /// <param name="land">How many tiles in every direction belong to it, as long as nobody else has them.</param>
  public static uint Found(Game game, Vector2I at, int owner = 0, int level = 1, int land = 0) =>
    Field.Found(game.Grid, game.Cities, at, owner, level, isCapital: false, land, biome: null);

  /// <summary>People of a city, the ones that made it grow included.</summary>
  public static int PeopleOf(Game game, int playerId = 1) {
    var city = game.Cities[game.CityIdsOf(playerId).First()];
    return city.Population + Enumerable.Range(2, city.Level - 1).Sum();
  }

  /// <summary>Points that change nothing else in a match, for who has to be ahead.</summary>
  public static void GiveParks(Game game, int playerId, int parks) {
    game.Cities.ModifyCity(game.CityIdsOf(playerId).First(), (ref CityData city) => city.Parks += parks);
    Points.Count(game);
  }

  /// <summary>Dice that always fall on the same side: the given share of whatever range is asked for.</summary>
  public sealed class LoadedDice(double share) : Random {
    public override int Next(int maxValue) => Math.Min(maxValue - 1, (int)(share * maxValue));
  }
}
