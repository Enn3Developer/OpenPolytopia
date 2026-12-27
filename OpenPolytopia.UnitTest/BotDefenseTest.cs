namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;

/// <summary>Bots look after their cities like somebody who knows the rules, and don't hide in them when nobody comes.</summary>
public class BotDefenseTest {
  private const int CLARA = 1, BOT = 2;
  private const byte EASY = 1, NORMAL = 2, HARD = 3, CRAZY = 4;
  private const uint SIZE = 16;
  /// <summary>Bots roll dice: whatever they always do, they do with all of these.</summary>
  private static readonly int[] _dice = [.. Enumerable.Range(1, 8)];

  /// <summary>Bare fields with a capital at each end and nobody on them, long after the first turns; nothing is hidden.</summary>
  private sealed class Table {
    /// <summary>After this turn bots don't hurry anymore to have more people around.</summary>
    private const uint LATER = 12;
    private readonly Vector2I _inland;

    public GameSession Session { get; }
    public Game Game => Session.Game;
    public Vector2I Home { get; }

    private Table(GameSession session) {
      Session = session;
      while (Game.Turn < LATER) Game.EndTurn(Game.CurrentPlayer).Result.ShouldBe(GameActionResult.Ok);
      Home = GameTestFixture.CapitalPos(Game, BOT);
      _inland = new Vector2I(Home.X < SIZE / 2 ? 1 : -1, Home.Y < SIZE / 2 ? 1 : -1);
      foreach (var (index, _) in Game.Troops.Troops().ToList()) Game.Troops.DeleteTroop(Game.Grid.IndexToGridPosition(index));
      for (var index = 0u; index < SIZE * SIZE; index++) {
        var position = Game.Grid.IndexToGridPosition(index);
        if (Game.CityAt(position) is { Owner: > 0 }) Game.Cities.ModifyCity((uint)Game.Grid[index].City, (ref CityData city) => (city.Troops, city.Level, city.Population) = (0, 1, 0));
        else Paint(position, TileKind.Field);
      }
    }

    public static async Task<Table> LayAsync(byte level) {
      var lobby = new LobbyData { Id = 1, MaxPlayers = 2, WorldSize = SIZE, TimerMode = 2, FogEnabled = false };
      lobby.Players.Add(new LobbyPlayerData { PlayerId = CLARA, Name = "Clara", Tribe = (uint)TribeType.Bardur, Ready = true });
      lobby.Players.Add(new LobbyPlayerData { PlayerId = BOT, Name = "Nobody", Tribe = (uint)TribeType.Imperius, Ready = true, IsBot = true, BotDifficulty = level });
      return new Table(await new GameManager().CreateGameAsync(lobby, Field.Data, 3));
    }

    /// <summary>A tile seen from the capital of the bot, towards the middle of the map.</summary>
    public Vector2I At(int x, int y) => Home + new Vector2I(x * _inland.X, y * _inland.Y);

    public void Paint(Vector2I position, TileKind kind, int modifier = 0, bool isRoad = false) =>
      Game.Grid.ModifyTile(position, (ref Tile tile) => (tile.Kind, tile.Modifier, tile.Building, tile.Roads, tile.Ruin) = (kind, modifier, 0, isRoad, false));

    public void PlantFruit(params Vector2I[] positions) {
      foreach (var position in positions) Paint(position, TileKind.Field, (int)FieldTileModifier.Fruit);
    }

    /// <summary>Puts a village or a city on the board.</summary>
    public Vector2I Found(Vector2I position, int owner = 0, int level = 0) {
      var id = Game.Cities.RegisterCity(position);
      Game.Grid.ModifyTile(position, (ref Tile tile) => (tile.Kind, tile.Modifier, tile.Owner) =
        (TileKind.Village, (int)(owner == 0 ? VillageTileModifier.Village : VillageTileModifier.City), owner));
      Game.Cities.ModifyCity(id, (ref CityData city) => (city.Owner, city.Level) = (owner, level));
      return position;
    }

    /// <summary>Puts a unit on the board. Clara's have just walked there, and will walk on in her next turn.</summary>
    public Vector2I Put(int player, Vector2I position, TroopType type = TroopType.Warrior, uint? hp = null, bool isFromHome = true) {
      var home = player == BOT && isFromHome ? (uint)Game.Grid[Home].City : 0u;
      Game.Troops.SpawnTroop(position, (uint)player, home, type);
      Game.Troops.ModifyTroop(position, (ref TroopData troop) => (troop.Hp, troop.Moved, troop.Attacked) = (hp ?? troop.Hp, player == CLARA, player == CLARA));
      if (home != 0) Game.Cities.ModifyCity(home, (ref CityData city) => city.Troops++);
      return position;
    }

    /// <summary>Lets the bot play its turn with these stars, and tells what it did.</summary>
    public List<IPacket> Play(int stars, int seed) {
      Game.EndTurn(CLARA).Result.ShouldBe(GameActionResult.Ok);
      Game[BOT]!.Stars = stars;
      return [.. new BotMatch(Session, seed).OneTurn(seed).Select(move => move.Story).OfType<IPacket>()];
    }

    public int HolderOf(Vector2I position) => Game.Troops[position].IsValid() ? (int)Game.Troops[position].Player : 0;
  }

  /// <summary>Plays the same turn with all the dice.</summary>
  private static async Task<List<(Table Table, List<IPacket> News)>> PlayAsync(byte level, int stars, Action<Table> prepare, IEnumerable<int>? dice = null) {
    List<(Table, List<IPacket>)> turns = [];
    foreach (var seed in dice ?? _dice) {
      var table = await Table.LayAsync(level);
      prepare(table);
      turns.Add((table, table.Play(stars, seed)));
    }
    return turns;
  }

  [Theory]
  [InlineData(EASY)]
  [InlineData(NORMAL)]
  [InlineData(HARD)]
  [InlineData(CRAZY)]
  public async Task TestNobodyWalksIntoTheCapital(byte level) {
    // Stars for a warrior, and a lot of other things to do with them.
    var turns = await PlayAsync(level, stars: 5, table => {
      table.PlantFruit(table.At(-1, 0), table.At(-1, -1), table.At(0, -1));
      table.Put(CLARA, table.At(1, 0));
      table.Put(CLARA, table.At(1, 1));
    });
    foreach (var (table, _) in turns) table.HolderOf(table.Home).ShouldBe(BOT);
  }

  [Theory]
  [InlineData(EASY)]
  [InlineData(NORMAL)]
  [InlineData(HARD)]
  [InlineData(CRAZY)]
  public async Task TestWhoeverKeepsTheCityStaysInIt(byte level) {
    // One of the two is an easy prey, but whoever goes after it leaves the city to the other one.
    var turns = await PlayAsync(level, stars: 10, table => {
      table.Put(BOT, table.Home);
      table.Put(BOT, table.At(8, 8));
      table.Put(CLARA, table.At(1, 0), hp: 1);
      table.Put(CLARA, table.At(1, 1));
    });
    foreach (var (table, _) in turns) table.HolderOf(table.Home).ShouldBe(BOT, "There is no room for a third unit");
  }

  [Theory]
  [InlineData(EASY)]
  [InlineData(NORMAL)]
  [InlineData(HARD)]
  [InlineData(CRAZY)]
  public async Task TestWhoeverGoesOutIsReplaced(byte level) {
    var turns = await PlayAsync(level, stars: 2, table => {
      // The good ones see that the stars for a new guard are worth more than any fruit.
      if (level >= HARD) table.PlantFruit(table.At(-1, 0));
      table.Put(BOT, table.Home);
      table.Put(CLARA, table.At(1, 0), hp: 1);
      table.Put(CLARA, table.At(1, 1));
    });
    foreach (var (table, _) in turns) table.HolderOf(table.Home).ShouldBe(BOT);
    turns.Count(turn => turn.Table.HolderOf(turn.Table.At(1, 0)) != CLARA).ShouldBeGreaterThanOrEqualTo(level >= HARD ? turns.Count : 1, "They are no cowards");
  }

  [Theory]
  [InlineData(EASY)]
  [InlineData(NORMAL)]
  [InlineData(HARD)]
  [InlineData(CRAZY)]
  public async Task TestSomebodyComesBackToAFullCity(byte level) {
    async Task<List<(Table Table, List<IPacket> News)>> CallAsync(int x, int y) => await PlayAsync(level, stars: 10, table => {
      // There is a village right in front of the first one.
      table.Put(BOT, table.At(0, 1));
      table.Found(table.At(0, 2));
      table.Put(BOT, table.At(x, y));
      table.Put(CLARA, table.At(1, -1));
    });

    foreach (var (table, _) in await CallAsync(8, 8)) table.HolderOf(table.Home).ShouldBe(BOT, "There is nobody else around");
    foreach (var (table, _) in await CallAsync(-1, 0)) {
      table.HolderOf(table.Home).ShouldBe(BOT);
      table.HolderOf(table.At(0, 2)).ShouldBe(BOT, "The other one has nothing better to do");
    }
  }

  /// <summary>Whoever is about to take a village goes on, unless it's the capital that is calling.</summary>
  [Theory]
  [InlineData(NORMAL)]
  [InlineData(HARD)]
  [InlineData(CRAZY)]
  public async Task TestWhoeverIsTakingACityIsOnlyMissedInTheCapital(byte level) {
    var turns = await PlayAsync(level, stars: 0, table => {
      table.Found(table.At(5, 0), owner: BOT, level: 1);
      table.Put(BOT, table.Found(table.At(6, 1)));
      table.Put(CLARA, table.At(4, 0));
    });
    foreach (var (table, _) in turns) table.Game.CityAt(table.At(6, 1))!.Value.Owner.ShouldBe(BOT);

    turns = await PlayAsync(level, stars: 0, table => {
      table.Put(BOT, table.Found(table.At(1, 1)));
      table.Put(CLARA, table.At(-1, 0));
    });
    foreach (var (table, _) in turns) table.HolderOf(table.Home).ShouldBe(BOT);
  }

  [Theory]
  [InlineData(EASY)]
  [InlineData(NORMAL)]
  [InlineData(HARD)]
  [InlineData(CRAZY)]
  public async Task TestWhoeverIsInTheCityGoesFirst(byte level) {
    var turns = await PlayAsync(level, stars: 10, table => {
      table.PlantFruit(table.At(-1, 0), table.At(-1, -1));
      table.Put(CLARA, table.Home);
      table.Put(CLARA, table.At(2, 2), hp: 1);
      table.Put(BOT, table.At(1, 1));
      table.Put(BOT, table.At(0, 1));
    });
    foreach (var (table, news) in turns) {
      news[0].ShouldBeOfType<CombatPacket>().Target.ShouldBe(table.Home);
      table.HolderOf(table.Home).ShouldBe(BOT, "The two of them are enough");
    }
  }

  [Theory]
  [InlineData(EASY)]
  [InlineData(NORMAL)]
  [InlineData(HARD)]
  [InlineData(CRAZY)]
  public async Task TestWhoeverIsNearComesToThrowThemOut(byte level) {
    var turns = await PlayAsync(level, stars: 0, table => {
      table.Put(CLARA, table.Home, hp: 4);
      table.Put(CLARA, table.At(3, 4), hp: 1);
      table.Put(BOT, table.At(2, 3), TroopType.Rider);
    });
    foreach (var (table, _) in turns) table.HolderOf(table.Home).ShouldNotBe(CLARA);
  }

  [Theory]
  [InlineData(EASY)]
  [InlineData(NORMAL)]
  [InlineData(HARD)]
  [InlineData(CRAZY)]
  public async Task TestDangerIsWhoCanGetThereNextTurn(byte level) {
    async Task<int> CountHeldAsync(Action<Table> prepare) {
      var turns = await PlayAsync(level, stars: 0, table => {
        table.Put(BOT, table.Home);
        table.Found(table.At(0, 2));
        prepare(table);
      });
      return turns.Count(turn => turn.Table.HolderOf(turn.Table.Home) == BOT);
    }

    (await CountHeldAsync(table => {
      foreach (var x in (int[])[2, 3]) table.Paint(table.At(x, 0), TileKind.Field, isRoad: true);
      table.Put(CLARA, table.At(3, 0), TroopType.Rider);
    })).ShouldBe(_dice.Length, "Three tiles are nothing on a road");
    (await CountHeldAsync(table => table.Put(CLARA, table.At(3, 0), TroopType.Rider))).ShouldBe(0, "Without one they are too many");
    (await CountHeldAsync(table => {
      foreach (var y in (int[])[-1, 0, 1]) table.Paint(table.At(1, y), TileKind.Mountain);
      table.Put(CLARA, table.At(2, 0), TroopType.Rider);
      table.Put(CLARA, table.At(2, 1));
    })).ShouldBe(0, "Nobody gets over the mountains without having learned to climb");
  }

  [Theory]
  [InlineData(EASY)]
  [InlineData(NORMAL)]
  [InlineData(HARD)]
  [InlineData(CRAZY)]
  public async Task TestWithoutEnemiesLifeGoesOn(byte level) {
    var turns = await PlayAsync(level, stars: 12, table => {
      table.PlantFruit(table.At(-1, 0), table.At(-1, -1));
      table.Put(BOT, table.Home);
      table.Found(table.At(3, 3));
    });
    var enough = level >= HARD ? turns.Count : 1;
    turns.Count(turn => turn.News.OfType<BuildingBuiltPacket>().Any()).ShouldBeGreaterThanOrEqualTo(enough);
    turns.Count(turn => turn.News.OfType<TechResearchedPacket>().Any()).ShouldBeGreaterThanOrEqualTo(enough);
    turns.ShouldAllBe(turn => turn.News.OfType<TroopMovedPacket>().Any(move => move.From == turn.Table.Home));
  }

  [Theory]
  [InlineData(HARD)]
  [InlineData(CRAZY)]
  public async Task TestTheGoodOnesTakeACityTogether(byte level) {
    async Task<List<(Table Table, List<IPacket> News)>> StormAsync(params (int X, int Y)[] army) => await PlayAsync(level, stars: 0, table => {
      table.Found(table.At(6, 6), CLARA, level: 1);
      table.Put(CLARA, table.At(6, 6));
      foreach (var (x, y) in army) table.Put(BOT, table.At(x, y), isFromHome: false);
    });

    foreach (var (table, _) in await StormAsync((5, 5), (5, 6), (4, 6))) table.HolderOf(table.At(6, 6)).ShouldBe(BOT, "One after the other they are too much for a warrior");
    foreach (var (table, news) in await StormAsync((5, 5), (5, 6))) {
      news.OfType<CombatPacket>().ShouldBeEmpty("Two of them only get hurt");
      table.HolderOf(table.At(6, 6)).ShouldBe(CLARA);
    }
  }

  [Fact]
  public async Task TestTheCapitalComesFirstAndThenTheOthers() {
    static void Prepare(Table table) {
      table.PlantFruit(table.At(-1, 0), table.At(-1, -1));
      table.Found(table.At(6, 0), BOT, level: 3);
      table.Put(CLARA, table.At(1, 0));
      table.Put(CLARA, table.At(6, 1));
    }

    foreach (var level in (byte[])[EASY, NORMAL, HARD, CRAZY]) {
      foreach (var (table, _) in await PlayAsync(level, stars: 2, Prepare)) table.HolderOf(table.Home).ShouldBe(BOT, $"level {level}");
    }
    foreach (var level in (byte[])[NORMAL, HARD, CRAZY]) {
      foreach (var (table, _) in await PlayAsync(level, stars: 4, Prepare)) {
        table.HolderOf(table.Home).ShouldBe(BOT, $"level {level}");
        table.HolderOf(table.At(6, 0)).ShouldBe(BOT, $"Two warriors keep more than one shield, level {level}");
      }
    }
  }

  [Fact]
  public async Task TestEasyBotsForgetAboutAVillageNowAndThen() {
    async Task<int> CountOpenAsync(byte level) => (await PlayAsync(level, stars: 0, table => {
      table.Put(BOT, table.Home);
      // Another village is a good reason to walk out of the first one.
      table.Put(BOT, table.Found(table.At(6, 0), BOT, level: 1));
      table.Found(table.At(6, 2));
      table.Put(CLARA, table.At(8, 0), TroopType.Rider);
    }, Enumerable.Range(1, 40).Select(i => i * 7919))).Count(turn => turn.Table.HolderOf(turn.Table.At(6, 0)) != BOT);

    (await CountOpenAsync(EASY)).ShouldBeInRange(4, 28);
    (await CountOpenAsync(NORMAL)).ShouldBe(0);
  }

  [Fact]
  public async Task TestNobodyIsAfraidOfWhatTheyCannotSee() {
    async Task<List<string>> TellAsync(byte level, Action<Table> prepare) => [.. (await PlayAsync(level, stars: 6, table => {
      table.PlantFruit(table.At(-1, 0));
      table.Put(BOT, table.Home);
      table.Found(table.At(0, 3));
      prepare(table);
    })).Select(turn => string.Join(", ", turn.News.Select(Describe)))];

    foreach (var level in (byte[])[EASY, NORMAL, HARD, CRAZY]) {
      var alone = await TellAsync(level, _ => { });
      (await TellAsync(level, table => table.Put(CLARA, table.At(2, 0), TroopType.Cloak))).ShouldBe(alone, $"A cloak in hiding, level {level}");
      (await TellAsync(level, table => {
        table.Put(CLARA, table.At(3, -1), TroopType.Knight);
        table.Game[BOT]!.ExploredTiles.Remove(table.Game.Grid.GridPositionToIndex(table.At(3, -1)));
      })).ShouldBe(await TellAsync(level, table => table.Game[BOT]!.ExploredTiles.Remove(table.Game.Grid.GridPositionToIndex(table.At(3, -1)))),
        $"A knight in the fog, level {level}");
    }
  }

  private static string Describe(IPacket packet) => packet switch {
    TroopMovedPacket p => $"{p.From} to {p.To}",
    CombatPacket p => $"{p.From} attacks {p.Target}",
    TroopTrainedPacket p => $"{(TroopType)p.TroopType} in {p.Position}",
    BuildingBuiltPacket p => $"{(BuildingType)p.Building} at {p.Position}",
    TechResearchedPacket p => p.TechId,
    _ => packet.GetType().Name
  };

  /// <summary>
  /// In whole matches, whoever could keep the others out of a city at the start of their turn has done it at the end. It may still
  /// happen that somebody turns up behind the last hill, when the guard has just left: hardly ever, though.
  /// </summary>
  [Fact]
  public async Task TestHardlyAnyDoorIsLeftOpenInWholeMatches() {
    var (tries, open) = (0, new List<string>());
    foreach (var (seed, map) in ((int, MapType)[])[(1, MapType.Continents), (2, MapType.Dryland), (3, MapType.Lakes), (4, MapType.Pangea)]) {
      var lobby = new LobbyData { Id = 1, MaxPlayers = 4, WorldSize = 14, MapType = (uint)map, TimerMode = 2 };
      for (var i = 0; i < 4; i++) {
        lobby.Players.Add(new LobbyPlayerData {
          PlayerId = (uint)i + 1, Name = BotCast.Names.ElementAt(((seed * 7) + (i * 6)) % BotCast.Names.Count),
          Tribe = (uint)((seed + (i * 3)) % 12), Ready = true, IsBot = true, BotDifficulty = (byte)(i + 1)
        });
      }
      var match = await BotMatch.OfAsync(lobby, seed);
      var game = match.Game;
      while (!game.Over && game.Turn <= 40) {
        var (player, turn) = (game.CurrentPlayer, game.Turn);
        var kept = CitiesOf(game, player).Where(city => IsHeld(game, player, city.Position) || (city.IsCapital && CanTrain(game, player, city.Position))).ToList();
        List<IPacket> news = [.. match.OneTurn().Select(move => move.Story).OfType<IPacket>()];
        foreach (var (city, isCapital) in kept.Where(city => !game.Over && IsInDanger(game, player, city.Position))) {
          tries++;
          if (!IsHeld(game, player, city))
            open.Add($"{(isCapital ? "capital" : "city")} {city} of player {player}, turn {turn} of match {seed}: {string.Join(", ", news.Select(Describe))}");
        }
      }
    }
    tries.ShouldBeGreaterThan(80, "Somebody has to come by");
    open.Count.ShouldBeLessThanOrEqualTo(tries / 25, string.Join("\n", open));
  }

  /// <summary>The cities that a bot has to think of; for an easy one, the capital.</summary>
  private static IEnumerable<(Vector2I Position, bool IsCapital)> CitiesOf(Game game, int player) => game.CityIdsOf(player)
    .Where(id => game[player]!.BotDifficulty > EASY || game.Cities[id].Capital)
    .Select(id => (game.Grid.IndexToGridPosition(game.Cities.GetIndex(id)), game.Cities[id].Capital));

  private static bool IsHeld(Game game, int player, Vector2I city) => game.Troops[city].IsValid() && (int)game.Troops[city].Player == player;

  private static bool CanTrain(Game game, int player, Vector2I city) =>
    Enum.GetValues<TroopType>().Any(type => Training.Check(game, player, city, type) == GameActionResult.Ok);

  /// <summary>Whether somebody that a player can see is able to stand in a city on their next turn, with nobody in the way.</summary>
  private static bool IsInDanger(Game game, int player, Vector2I city) {
    var (seen, movement, index, inside) = (game.GetVisibleTiles(player), new TroopMovement(game.Troops, game.Grid), game.Grid.GridPositionToIndex(city), game.Troops[city].Raw);
    if (inside != 0 && !IsHeld(game, player, city)) return true;
    game.Troops.SetRaw(index, 0);
    try {
      return game.Troops.Troops().Where(e => e.Troop.Type != TroopType.Segment && seen.Contains(e.Index) && !game.AreFriends(player, (int)e.Troop.Player) && !game.IsAttackLocked((int)e.Troop.Player, player))
        .Select(e => game.Grid.IndexToGridPosition(e.Index)).Where(position => !game.IsTroopHiddenFrom(player, position))
        .Any(position => game.ImagineReach(movement, position, game.CopyTileOverlays(), game.CopyTroopStatuses(), seen.Contains).Contains(city));
    }
    finally {
      game.Troops.SetRaw(index, inside);
    }
  }

  [Fact]
  public async Task TestNobodyAttacksWhatTheyCannotSee() {
    const uint size = 16;
    var lobby = new LobbyData {
      Id = 42,
      MaxPlayers = 2,
      WorldSize = size,
      TimerMode = 1,
      FogEnabled = true,
      Players = [
        new LobbyPlayerData { PlayerId = 1, Name = "Human", Tribe = (uint)TribeType.Imperius, Ready = true },
        new LobbyPlayerData {
          PlayerId = LobbyManager.BOT_ID_BASE | 1u, Name = "Bot (Hard)", Tribe = (uint)TribeType.Bardur,
          Ready = true, IsBot = true, BotDifficulty = 3
        }
      ]
    };

    var manager = new GameManager();
    var session = await manager.CreateGameAsync(lobby, Field.Data, seed: 2026);
    var game = session.Game;

    // Place a hidden enemy Cloak far from all bot units and a bot Catapult at distance 2 on a Mountain
    // (so the Cloak tile IS inside the bot's visible set and Catapult attack range, yet remains hidden).
    var botUnits = game.Troops.Troops()
      .Where(t => t.Troop.IsValid() && t.Troop.Player == 2u)
      .Select(t => game.Grid.IndexToGridPosition(t.Index))
      .ToList();

    Vector2I cloakPos = default;
    Vector2I catapultPos = default;
    var found = false;
    for (var y = 0; y < (int)size && !found; y++) {
      for (var x = 0; x + 2 < (int)size && !found; x++) {
        var c = new Vector2I(x, y);
        var m = new Vector2I(x + 2, y);
        if (game.Troops[c].IsValid() || game.Troops[m].IsValid()) continue;
        if (botUnits.Any(u => Math.Max(Math.Abs(u.X - c.X), Math.Abs(u.Y - c.Y)) <= 4)) continue;
        cloakPos = c;
        catapultPos = m;
        found = true;
      }
    }
    found.ShouldBeTrue();

    game.Grid.ModifyTile(cloakPos, (ref Tile t) => {
      t.Kind = TileKind.Field;
      t.Modifier = 0;
      t.Building = 0;
      t.Ruin = false;
      t.Owner = 0;
      t.City = 0;
    });
    game.Grid.ModifyTile(catapultPos, (ref Tile t) => {
      t.Kind = TileKind.Mountain;
      t.Modifier = 0;
      t.Building = 0;
      t.Ruin = false;
      t.Owner = 0;
      t.City = 0;
    });

    game.Troops.SpawnTroop(cloakPos, 1u, 0u, TroopType.Cloak);
    game.Troops.SpawnTroop(catapultPos, 2u, 0u, TroopType.Catapult);
    var cloakMaxHp = game.Troops[TroopType.Cloak].MaxHp;
    var cloakIdx = game.Grid.GridPositionToIndex(cloakPos);
    var catapultIdx = game.Grid.GridPositionToIndex(catapultPos);
    game.Players[0].ExploredTiles.Add(cloakIdx);
    game.Players[1].ExploredTiles.Add(cloakIdx);
    game.Players[1].ExploredTiles.Add(catapultIdx);

    // Advance from Player 1 to Player 2 (bot).
    game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
    game.CurrentPlayer.ShouldBe(2);

    game.GetVisibleTiles(2).Contains(cloakIdx).ShouldBeTrue();
    game.IsTroopHiddenFrom(2, cloakPos).ShouldBeTrue();

    var fights = new BotMatch(session, 123).OneTurn().Select(move => move.Story).OfType<CombatPacket>().ToList();
    fights.ShouldNotContain(fight => fight.Target == cloakPos);
    var cloakAfter = game.Troops[cloakPos];
    cloakAfter.IsValid().ShouldBeTrue();
    cloakAfter.Player.ShouldBe(1u);
    cloakAfter.Type.ShouldBe(TroopType.Cloak);
    cloakAfter.Hp.ShouldBe(cloakMaxHp);
  }
}
