namespace OpenPolytopia;

using System;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;
using static GameTestFixture;

/// <summary>What a table can agree on before a match, one rule at a time.</summary>
public class HouseRulesTest {
  private static LobbyData Table(HouseRules rules, uint size = 14) => new() {
    Id = 1, MaxPlayers = 2, WorldSize = size, MapSeed = 12, House = rules, Players = [new LobbyPlayerData { PlayerId = 1, Name = "Clara", Tribe = (uint)TribeType.Imperius }, new LobbyPlayerData { PlayerId = 2, Name = "Dario", Tribe = (uint)TribeType.Bardur }]
  };
  private static Task<GameSession> StartAsync(HouseRules rules, uint size = 14) => new GameManager().CreateGameAsync(Table(rules, size), GameData.LoadEmbedded());

  [Fact]
  public async Task TestFullPockets() {
    var (usual, rich) = ((await StartAsync(HouseRules.None)).Game, (await StartAsync(HouseRules.FullPockets)).Game);
    foreach (var player in usual.Players) rich[player.Id]!.Stars.ShouldBe(player.Stars + House.POCKET_MONEY);
  }

  [Fact]
  public async Task TestTreasureHunt() {
    static int Ruins(Game game) => Enumerable.Range(0, (int)(game.Grid.Size * game.Grid.Size)).Count(i => game.Grid[(uint)i].Ruin);
    var usual = Ruins((await StartAsync(HouseRules.None, 18)).Game);
    usual.ShouldBeGreaterThan(3);
    Ruins((await StartAsync(HouseRules.TreasureHunt, 18)).Game).ShouldBeInRange(usual + 3, usual * 2);
  }

  [Fact]
  public async Task TestCheapLessons() {
    var (usual, cheap) = ((await StartAsync(HouseRules.None)).Game[1]!, (await StartAsync(HouseRules.CheapLessons)).Game[1]!);
    var price = usual.TechTree.ComputeCost(TechIds.RIDING, 1)!.Value;
    cheap.TechTree.ComputeCost(TechIds.RIDING, 1).ShouldBe(((price * 2) + 2) / 3);
    // The rule is there from the beginning: Philosophy has nothing to add.
    cheap.TechTree.HasLiteracy.ShouldBeTrue();
  }

  private static Game NewDuelWith(HouseRules rules, bool isCrowded = false) {
    var pieces = BuildPieces();
    var grid = new Grid(9);
    for (var i = 0u; i < 81; i++) grid.ModifyTile(i, (ref Tile t) => t.Kind = TileKind.Field);
    var cities = new CityManager(grid);
    (Vector2I, int, bool)[] towns = [(P(1, 1), 1, true), (P(7, 7), 2, true), (P(7, 1), 2, false), .. isCrowded ? [(P(1, 7), 3, true)] : Array.Empty<(Vector2I, int, bool)>()];
    foreach (var (at, owner, capital) in towns) {
      var id = cities.RegisterCity(at);
      grid.ModifyTile(at, (ref Tile t) => (t.Kind, t.Modifier, t.Owner, t.City) = (TileKind.Village, (int)VillageTileModifier.City, owner, (int)id));
      cities.ModifyCity(id, (ref CityData c) => (c.Owner, c.Level, c.Capital) = (owner, 1, capital));
    }
    var troops = new TroopManager(9);
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    var game = new Game(grid, cities, troops, pieces.Tribes, pieces.Buildings, pieces.TechTree, [new Player(TribeType.Imperius, 1), new Player(TribeType.Bardur, 2), .. isCrowded ? [new Player(TribeType.Oumaji, 3)] : Array.Empty<Player>()], new GameSettings { House = rules });
    game.Start();
    ExploreAll(game);
    return game;
  }

  [Fact]
  public void TestSlowMorning() {
    var game = NewDuelWith(HouseRules.SlowMorning);
    var (mine, theirs) = (P(4, 4), P(5, 4));
    game.Troops.SpawnTroop(mine, 1, 0, TroopType.Warrior);
    game.Troops.SpawnTroop(theirs, 2, 0, TroopType.Warrior);
    while (game.Turn <= House.MORNING) {
      game.IsMorning.ShouldBeTrue();
      game.Attack(1, mine, theirs).Result.ShouldNotBe(GameActionResult.Ok, $"turn {game.Turn}");
      game.AttackLockedTargetsOf(1).ShouldBe([2u]);
      game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
      game.EndTurn(2).Result.ShouldBe(GameActionResult.Ok);
    }
    // And then everything goes the usual way.
    (game.Turn, game.IsMorning).ShouldBe((House.MORNING + 1, false));
    game.AttackLockedTargetsOf(1).ShouldBeEmpty();
    game.Attack(1, mine, theirs).Result.ShouldBe(GameActionResult.Ok);
    NewDuelWith(HouseRules.None).IsMorning.ShouldBeFalse();
  }

  /// <summary>A Mooni brings the cold along wherever it goes, and doesn't have to attack anybody for that.</summary>
  [Theory]
  [InlineData(HouseRules.None, true)]
  [InlineData(HouseRules.SlowMorning, false)]
  public void TestNobodyFreezesBeforeTheyCanBeAttacked(HouseRules rules, bool isCold) {
    var game = NewDuelWith(rules);
    var (from, to, enemy, pond) = (P(3, 4), P(4, 4), P(5, 4), P(4, 5));
    game.Grid.ModifyTile(pond, (ref Tile t) => t.Kind = TileKind.Water);
    game.Troops.SpawnTroop(from, 1, 0, TroopType.Mooni);
    game.Troops.SpawnTroop(enemy, 2, 0, TroopType.Warrior);
    game.MoveTroop(1, from, to).ShouldBe(GameActionResult.Ok);
    game.GetTroopStatus(enemy).HasFlag(TroopStatusFlags.Frozen).ShouldBe(isCold);
    game[1]!.LastAttackTurn.ShouldBe(isCold ? 1u : 0u);
    game.GetOverlay(pond).ShouldBe(TileOverlay.Ice, "The water doesn't care what time it is");
  }

  [Theory]
  [InlineData(HouseRules.None, false)]
  [InlineData(HouseRules.CrownJewels, true)]
  public void TestCrownJewels(HouseRules rules, bool isOver) {
    var game = NewDuelWith(rules);
    var crown = P(7, 7);
    if (game.Troops[crown].IsValid()) game.Troops.DeleteTroop(crown);
    game.Troops.SpawnTroop(crown, 1, 0, TroopType.Warrior);
    var result = game.Capture(1, crown);
    result.Result.ShouldBe(GameActionResult.Ok);
    (result.EliminatedPlayer, game.Over, game[2]!.Alive).ShouldBe((isOver ? 2 : 0, isOver, !isOver), "There is another city, but the crown is gone");
  }

  /// <summary>Whoever is out leaves the rest of their cities behind. Taking those is nobody's end any more.</summary>
  [Fact]
  public void TestNobodyGoesOutTwice() {
    var game = NewDuelWith(HouseRules.CrownJewels, isCrowded: true);
    foreach (var (at, gone) in new[] { (P(7, 7), 2), (P(7, 1), 0) }) {
      if (game.Troops[at].IsValid()) game.Troops.DeleteTroop(at);
      game.Troops.SpawnTroop(at, 1, 0, TroopType.Warrior);
      var result = game.Capture(1, at);
      (result.Result, result.EliminatedPlayer, game.OwnedCities(2), game.Over).ShouldBe((GameActionResult.Ok, gone, gone == 2 ? 1u : 0u, false), $"{at}");
    }
  }

  [Fact]
  public void TestAnyOtherCityCanBeLost() {
    var game = NewDuelWith(HouseRules.CrownJewels);
    game.Troops.SpawnTroop(P(7, 1), 1, 0, TroopType.Warrior);
    game.Capture(1, P(7, 1)).EliminatedPlayer.ShouldBe(0);
    game.Over.ShouldBeFalse();
  }

  [Theory]
  [InlineData(HouseRules.None, false)]
  [InlineData(HouseRules.OpenBooks, true)]
  public async Task TestOpenBooks(HouseRules rules, bool isKnown) {
    var session = await StartAsync(rules);
    session.BuildState(1).Players.Single(p => p.PlayerId == 1).ResearchedTechs.ShouldNotBeEmpty();
    session.BuildState(1).Players.Single(p => p.PlayerId == 2).ResearchedTechs.Count.ShouldBe(isKnown ? session.Game[2]!.TechTree.ResearchedIds().Count() : 0);
    session.BuildState(1).House.ShouldBe(rules);
  }

  /// <summary>Bots are no exception: what they have learned is in the books of the match, and nobody else reads it there.</summary>
  [Theory]
  [InlineData(HouseRules.None, false)]
  [InlineData(HouseRules.OpenBooks, true)]
  public async Task TestBotsDoNotTellWhatTheyLearn(HouseRules rules, bool isKnown) {
    var table = Table(rules);
    (table.Players[1].IsBot, table.Players[1].BotDifficulty) = (true, 4);
    var session = await new GameManager().CreateGameAsync(table, GameData.LoadEmbedded());
    var lessons = 0;
    for (var round = 1; round <= 6 && !session.Game.Over; round++) {
      session.Game.EndTurn(1).Result.ShouldBe(GameActionResult.Ok);
      session.Game[2]!.Stars += 10;
      for (var context = new BotTurnContext(round); session.Game is { Over: false, CurrentPlayer: 2 };) {
        var step = BotBrain.ExecuteNextStep(session, 2, context);
        var update = session.TakeUpdate();
        if (step.BuildBroadcastPacket?.Invoke(0, update) is not TechResearchedPacket lesson) continue;
        lessons++;
        step.BuildBroadcastPacket(2, update).ShouldBeOfType<TechResearchedPacket>().TechId.ShouldBe(lesson.TechId);
        (step.BuildBroadcastPacket(1, session.FilterUpdateFor(1, update)) is TechResearchedPacket).ShouldBe(isKnown, lesson.TechId);
      }
    }
    lessons.ShouldBeGreaterThan(0);
  }

  [Fact]
  public void TestRulesComeBackWithTheMatch() {
    var game = NewDuelWith(HouseRules.CheapLessons | HouseRules.CrownJewels);
    var pieces = BuildPieces();
    var troops = new TroopManager(9);
    troops.RegisterTroops(EmbeddedResources.LoadTroops()!);
    var back = Game.Restore(game.ToSnapshot(), troops, pieces.Tribes, pieces.Buildings, pieces.TechTree);
    (back.Settings.House, back[1]!.TechTree.HasLiteracy).ShouldBe((HouseRules.CheapLessons | HouseRules.CrownJewels, true));
  }

  [Fact]
  public void TestTheHostDecides() {
    var lobbies = new LobbyManager();
    var clara = new LobbyPlayerData { PlayerId = 1, Name = "Clara" };
    lobbies.CreateLobby(3, 14, clara, out var table, house: HouseRules.OpenBooks).ShouldBe(LobbyActionResult.Ok);
    lobbies.JoinLobby(table!.Id, new LobbyPlayerData { PlayerId = 2, Name = "Dario" }).ShouldBe(LobbyActionResult.Ok);
    lobbies.SetReady(table.Id, 2, true).ShouldBe(LobbyActionResult.Ok);
    ChangeLobbyPacket Rules(uint house) => new() { LobbyId = table.Id, MaxPlayers = 3, WorldSize = 14, TimerMode = table.TimerMode, House = house };
    lobbies.Change(Rules(1u << 20), 1, [0, 1, 2]).ShouldBe(LobbyActionResult.InvalidParameters, "Nobody has ever heard of that one");
    lobbies.Change(Rules((uint)(HouseRules.SlowMorning | HouseRules.TreasureHunt)), 1, [0, 1, 2]).ShouldBe(LobbyActionResult.Ok);
    (table.House, table[2]!.Ready).ShouldBe((HouseRules.SlowMorning | HouseRules.TreasureHunt, false), "It isn't the match that Dario said yes to");
    lobbies.CreateLobby(3, 14, clara, out _, house: (HouseRules)(1u << 20)).ShouldBe(LobbyActionResult.InvalidParameters);
    Enum.GetValues<HouseRules>().Aggregate((a, b) => a | b).ShouldBe(House.ALL);
  }
}
