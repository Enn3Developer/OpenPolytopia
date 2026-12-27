namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Godot;
using Server;

/// <summary>
/// A board that a test lays out by hand: the same land everywhere, and on it only what somebody puts there. Once people have sat down at
/// it, it belongs to their match.
/// </summary>
internal sealed class Field {
  /// <summary>As large as most tests need it.</summary>
  public const uint SMALL = 8;
  private static readonly Vector2I[] _corners = [new(1, 1), new(6, 1), new(1, 6), new(6, 6)];

  /// <summary>The tribes, units, buildings and technologies that everybody plays with.</summary>
  public static GameData Data { get; } = GameData.LoadEmbedded();

  public Grid Grid { get; }
  public CityManager Cities { get; }
  public TroopManager Troops { get; }

  public Field(uint size = SMALL, TileKind kind = TileKind.Field) {
    Grid = new Grid(size);
    (Cities, Troops) = (new CityManager(Grid), NoTroops(size));
    for (var i = 0u; i < size * size; i++) Grid.ModifyTile(i, (ref Tile tile) => tile.Kind = kind);
  }

  /// <summary>A small one with a capital near a corner for each of up to four players.</summary>
  public static Field WithCapitals(int players = 2) {
    var field = new Field();
    for (var i = 0; i < players; i++) field.City(_corners[i], i + 1, isCapital: true);
    return field;
  }

  /// <summary>One that the game has laid out by itself.</summary>
  public static async Task<Field> OfMapAsync(MapType map, uint size, int seed, IEnumerable<IPlayer> players, bool lighthouses = true) {
    var field = new Field(size);
    await new TerrainGeneration(field.Grid, field.Cities, Data.Tribes, [.. players], seed) { MapType = map, Lighthouses = lighthouses }
      .GenerateMapAsync();
    return field;
  }

  /// <inheritdoc cref="OfMapAsync(MapType, uint, int, IEnumerable{IPlayer}, bool)"/>
  public static Task<Field> OfMapAsync(MapType map, uint size, int seed, params ReadOnlySpan<TribeType> tribes) =>
    OfMapAsync(map, size, seed, PlayersOf(tribes));

  /// <summary>Somebody for each of the tribes; the first one gets the number 1.</summary>
  public static List<Player> PlayersOf(params ReadOnlySpan<TribeType> tribes) {
    List<Player> players = [];
    foreach (var tribe in tribes) players.Add(new Player(tribe, players.Count + 1));
    return players;
  }

  /// <summary>All the units there are to choose from, and none of them on the board yet.</summary>
  public static TroopManager NoTroops(uint size) {
    var troops = new TroopManager(size);
    troops.RegisterTroops(Data.TroopsSerializedData);
    return troops;
  }

  /// <summary>Puts a city on the board, or a village if it belongs to nobody, and returns its number.</summary>
  /// <param name="at">Where it is.</param>
  /// <param name="owner">Whose it is; 0 for a village.</param>
  /// <param name="level">How large it is; villages don't have any.</param>
  /// <param name="isCapital">Whether somebody lives there from the beginning.</param>
  /// <param name="land">How many tiles in every direction belong to it, as long as nobody else has them.</param>
  /// <param name="biome">What the city looks like.</param>
  public uint City(Vector2I at, int owner, int level = 1, bool isCapital = false, int land = 1, TribeType biome = TribeType.Imperius) =>
    Found(Grid, Cities, at, owner, level, isCapital, land, biome);

  /// <inheritdoc cref="City"/>
  public static uint Found(Grid grid, CityManager cities, Vector2I at, int owner, int level, bool isCapital, int land, TribeType? biome) {
    var id = cities.RegisterCity(at);
    var modifier = owner == 0 ? VillageTileModifier.Village : VillageTileModifier.City;
    grid.ModifyTile(at, (ref Tile tile) =>
      (tile.Kind, tile.Modifier, tile.Owner, tile.Biome) = (TileKind.Village, (int)modifier, owner, biome ?? tile.Biome));
    cities.ModifyCity(id, (ref CityData city) => (city.Owner, city.Level, city.Capital) = (owner, owner == 0 ? 0 : level, isCapital));
    if (owner == 0) return id;
    for (var i = 0u; i < grid.Size * grid.Size; i++) {
      if (MatchExtensions.Distance(grid.IndexToGridPosition(i), at) > land) continue;
      grid.ModifyTile(i, (ref Tile tile) => {
        if (tile.Owner == 0 && tile.Kind != TileKind.Village) (tile.Owner, tile.City) = (owner, (int)id);
      });
    }
    return id;
  }

  /// <summary>People sit down, but nobody has begun yet.</summary>
  public Game Seat(IReadOnlyList<IPlayer> players, GameSettings? settings = null) =>
    new(Grid, Cities, Troops, Data.Tribes, Data.Buildings, Data.TechTreeDefinition, players, settings);

  /// <summary>People sit down, and the match begins.</summary>
  public Game Start(IReadOnlyList<IPlayer> players, GameSettings? settings = null) {
    var game = Seat(players, settings);
    game.Start();
    return game;
  }

  /// <summary>Somebody sits down for each of the tribes, and the match begins.</summary>
  public Game Start(params ReadOnlySpan<TribeType> tribes) => Start(PlayersOf(tribes));

  /// <summary>Opens a match again that somebody has put away.</summary>
  public static Game Reopen(GameSnapshot saved) =>
    Game.Restore(saved, NoTroops(saved.GridSize), Data.Tribes, Data.Buildings, Data.TechTreeDefinition);
}
