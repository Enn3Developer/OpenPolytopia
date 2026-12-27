namespace OpenPolytopia;

using System;
using System.Collections.Generic;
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
  private static Task<GameSession> StartAsync(HouseRules rules, uint size = 14) =>
    GameManager.LayAsync(Table(rules, size), Field.Data);

  private static Game NewDuelWith(HouseRules rules, bool isCrowded = false) {
    var field = new Field(9);
    field.City(P(1, 1), 1, isCapital: true, land: 0);
    field.City(P(7, 7), 2, isCapital: true, land: 0);
    field.City(P(7, 1), 2, land: 0);
    if (isCrowded) field.City(P(1, 7), 3, isCapital: true, land: 0);
    var tribes = new[] { TribeType.Imperius, TribeType.Bardur, TribeType.Oumaji }[..(isCrowded ? 3 : 2)];
    var game = field.Start(Field.PlayersOf(tribes), new GameSettings { House = rules });
    ExploreAll(game);
    return game;
  }

  [Theory]
  [InlineData(HouseRules.None, false)]
  [InlineData(HouseRules.Checkmate, true)]
  public void TestCheckmate(HouseRules rules, bool isOver) {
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
    var game = NewDuelWith(HouseRules.Checkmate, isCrowded: true);
    foreach (var (at, gone) in new[] { (P(7, 7), 2), (P(7, 1), 0) }) {
      if (game.Troops[at].IsValid()) game.Troops.DeleteTroop(at);
      game.Troops.SpawnTroop(at, 1, 0, TroopType.Warrior);
      var result = game.Capture(1, at);
      (result.Result, result.EliminatedPlayer, game.OwnedCities(2), game.Over).ShouldBe((GameActionResult.Ok, gone, gone == 2 ? 1u : 0u, false), $"{at}");
    }
  }

  [Fact]
  public void TestAnyOtherCityCanBeLost() {
    var game = NewDuelWith(HouseRules.Checkmate);
    game.Troops.SpawnTroop(P(7, 1), 1, 0, TroopType.Warrior);
    game.Capture(1, P(7, 1)).EliminatedPlayer.ShouldBe(0);
    game.Over.ShouldBeFalse();
  }

  // The die --------------------------------------------------------------------------------------------------------------------------

  /// <summary>A die that always says the same.</summary>
  private sealed class Loaded(int pips) : Random {
    public override int Next(int minValue, int maxValue) => pips;
  }

  private static (Game Game, Vector2I Mine, Vector2I Theirs) Duel(HouseRules rules, TroopType mine = TroopType.Warrior, TroopType theirs = TroopType.Warrior) {
    var game = NewDuelWith(rules);
    game.Troops.SpawnTroop(P(4, 4), 1, 0, mine);
    game.Troops.SpawnTroop(P(5, 4), 2, 0, theirs);
    return (game, P(4, 4), P(5, 4));
  }

  [Fact]
  public void TestTheDieDecides() {
    var (usual, mine, theirs) = Duel(HouseRules.None);
    var normal = usual.Attack(1, mine, theirs);
    normal.Roll.ShouldBe((byte)0);
    var damage = 10 - normal.DefenderHp;
    foreach (var (pips, expected) in new[] { (1, 0u), (2, damage), (5, damage), (6, damage * 2) }) {
      var (game, _, _) = Duel(HouseRules.RollForIt);
      game.Random = new Loaded(pips);
      Combat.Forecast(game, mine, theirs).Damage.ShouldBe(damage, "Nobody knows before");
      var result = game.Attack(1, mine, theirs);
      (result.Roll, result.Result).ShouldBe(((byte)pips, GameActionResult.Ok));
      (10 - (int)result.DefenderHp).ShouldBe((int)Math.Min(10u, expected), $"{pips}");
      result.DefenderKilled.ShouldBe(expected >= 10);
      if (!result.DefenderKilled) result.AttackerHp.ShouldBe(normal.AttackerHp, "Whoever is still there strikes back");
    }
    // Everybody hears it, and it's in the replay.
    var frame = ReplayFrame.Of(new CombatPacket { From = mine, Target = theirs, Roll = 6 }, new GameUpdate())!;
    ((CombatPacket)frame.ToPacket(1)!).Roll.ShouldBe((byte)6);
    ((CombatPacket)ReplayFrame.Of(new CombatPacket { From = mine, Target = theirs }, new GameUpdate())!.ToPacket(1)!).Roll.ShouldBe((byte)0);
  }

  // Bangs -----------------------------------------------------------------------------------------------------------------------------

  [Fact]
  public void TestWhoeverFallsTakesTheOthersAlong() {
    var (game, mine, theirs) = Duel(HouseRules.Fireworks, TroopType.Archer);
    // A row of them, each next to the one before, and somebody of mine at the end of it.
    var row = new[] { theirs, P(6, 4), P(7, 4) };
    foreach (var at in row[1..]) game.Troops.SpawnTroop(at, 2, 0, TroopType.Warrior);
    foreach (var at in row) game.Troops.ModifyTroop(at, (ref TroopData data) => data.Hp = 2);
    game.Troops.SpawnTroop(P(8, 5), 1, 0, TroopType.Warrior);
    var kills = game[1]!.Kills;
    var result = game.Attack(1, mine, theirs);
    result.DefenderKilled.ShouldBeTrue();
    game.TakeBangs().ToArray().ShouldBe(row, "One after the other");
    game.TakeBangs().ShouldBeEmpty();
    foreach (var at in row) game.Troops[at].IsValid().ShouldBeFalse($"{at}");
    (game[1]!.Kills - kills).ShouldBe(3u);
    result.AttackerHp.ShouldBe(10 - House.BANG, "Whoever stands next to it has only themselves to blame");
    game.Troops[P(8, 5)].Hp.ShouldBe(10 - House.BANG);
  }

  [Fact]
  public void TestWhoeverIsTooCloseGoesToo() {
    var (game, mine, theirs) = Duel(HouseRules.Fireworks);
    game.Troops.ModifyTroop(theirs, (ref TroopData data) => data.Hp = 1);
    game.Troops.ModifyTroop(mine, (ref TroopData data) => data.Hp = House.BANG);
    var result = game.Attack(1, mine, theirs);
    (result.AttackerKilled, result.DefenderKilled, result.AttackerHp).ShouldBe((true, true, 0u));
    (game.Troops[mine].IsValid(), game.Troops[theirs].IsValid()).ShouldBe((false, false), "And nobody haunts the place");
    game[1]!.Kills.ShouldBe(1u, "One's own pieces don't count");
  }

  // Keepers ----------------------------------------------------------------------------------------------------------------------------

  [Fact]
  public void TestWhoeverIsBeatenChangesSides() {
    var (game, mine, theirs) = Duel(HouseRules.FindersKeepers | HouseRules.Fireworks, theirs: TroopType.Knight);
    game.Troops.ModifyTroop(theirs, (ref TroopData data) => data.Hp = 1);
    var result = game.Attack(1, mine, theirs);
    (result.DefenderKilled, result.AttackerPosition).ShouldBe((false, mine), "Nobody has gone anywhere");
    var recruit = game.Troops[theirs];
    (recruit.Player, recruit.Type, recruit.Hp, recruit.Attacked).ShouldBe((1u, TroopType.Knight, 5u, true));
    (game[1]!.Kills, game[1]!.Converts).ShouldBe((1u, 0u));
    game.TakeBangs().ShouldBeEmpty("Whoever stays on the board doesn't go off");
  }

  // Post -------------------------------------------------------------------------------------------------------------------------------

  [Fact]
  public async Task TestThePostComesEveryThirdRound() {
    var session = await StartAsync(HouseRules.SpecialDelivery, 16);
    var game = session.Game;
    List<Vector2I> Parcels() => [.. Enumerable.Range(0, 256).Select(i => game.Grid.IndexToGridPosition((uint)i)).Where(at => Construction.IsParcel(game, at))];
    Parcels().ShouldBeEmpty("What has always been there isn't a parcel");
    session.TakeUpdate();
    for (var turn = 1u; turn <= 7; turn++) {
      game.Turn.ShouldBe(turn);
      Parcels().Count.ShouldBe((int)(turn / House.POST), $"turn {turn}");
      foreach (var player in game.Players) {
        foreach (var parcel in Parcels()) game.GetVisibleTiles(player.Id).ShouldContain(game.Grid.GridPositionToIndex(parcel), "Everybody has heard it land");
        game.EndTurn(player.Id).Result.ShouldBe(GameActionResult.Ok);
      }
    }
    // Whoever gets there first opens it, as they would a ruin.
    var first = Parcels()[0];
    game.Troops.SpawnTroop(first, 1, 0, TroopType.Warrior);
    game.PerformTileAction(1, first, TileActionKind.ExamineRuin).ShouldBe(GameActionResult.Ok);
    (Construction.IsParcel(game, first), game.Grid[first].Ruin, game.GetBuiltTurn(first)).ShouldBe((false, false, 0u));
  }

  // Giants -----------------------------------------------------------------------------------------------------------------------------

  [Fact]
  public async Task TestEverybodyBringsTheirBigBrother() {
    foreach (var (first, second) in new[] { (TribeType.Imperius, TribeType.Elyrion), (TribeType.Aquarion, TribeType.Cymanti), (TribeType.Polaris, TribeType.Kickoo) }) {
      var table = Table(HouseRules.BigBrother);
      (table.Players[0].Tribe, table.Players[1].Tribe) = ((uint)first, (uint)second);
      var game = (await GameManager.LayAsync(table, Field.Data)).Game;
      foreach (var player in game.Players) {
        var own = game.Troops.Troops().Where(unit => unit.Troop.Player == (uint)player.Id).Select(unit => unit.Troop).ToList();
        own.Count.ShouldBeInRange(1, 2);
        var brother = own.Single(unit => unit.Type == game.Troops.VariantFor(player.Tribe, TroopType.Giant));
        (brother.City, brother.Moved).ShouldBe((0u, false), "He pays for himself, and can go right away");
      }
    }
  }

  // Everything ------------------------------------------------------------------------------------------------------------------------

  /// <summary>Bots play with all the cards on the table: nothing breaks, and nobody is left standing with no health.</summary>
  [Theory]
  [InlineData(1)]
  [InlineData(2)]
  [InlineData(3)]
  [InlineData(4)]
  public async Task TestAWholeMatchWithEveryCard(int seed) {
    var table = BotMatch.Table(MapType.Continents, 14, [.. new[] { 0, 5, 9, 12 }.Select(next => (TribeType)(((seed * 3) + next) % 16))]);
    table.House = House.ALL;
    var match = await BotMatch.OfAsync(table, seed, turns: 26);
    var (session, game) = (match.Session, match.Game);
    var (bangs, rolls, recruits, parcels) = (0, 0, 0, 0);
    foreach (var (_, update, step) in match.Record()) {
      if (step.Tell?.Invoke(0, update) is CombatPacket { Roll: > 0 } blow) {
        rolls++;
        var target = game.Troops[blow.Target];
        if (!blow.DefenderKilled && !blow.AttackerKilled && target.IsValid() && target.Player == blow.PlayerId) recruits++;
      }
      bangs += update.Bangs.Length;
      foreach (var viewer in game.Players)
        session.FilterUpdateFor(viewer.Id, update).Bangs.Length.ShouldBeLessThanOrEqualTo(update.Bangs.Length);
      foreach (var (index, troop) in game.Troops.Troops())
        (troop.Hp > 0, troop.Player is >= 1 and <= 4).ShouldBe((true, true), $"{troop.Type} of {troop.Player} on {index} with {troop.Hp}");
      parcels = Math.Max(parcels, Enumerable.Range(0, 196).Count(i => Construction.IsParcel(game, game.Grid.IndexToGridPosition((uint)i))));
    }
    rolls.ShouldBeGreaterThan(5);
    parcels.ShouldBeGreaterThan(0);
    (bangs + recruits).ShouldBeGreaterThan(0);
    BotMatch.ReplayOf(session).Frames.ShouldNotBeEmpty();
  }

  [Fact]
  public void TestRulesComeBackWithTheMatch() {
    var game = NewDuelWith(HouseRules.BigBrother | HouseRules.Checkmate);
    Reopen(game).Settings.House.ShouldBe(HouseRules.BigBrother | HouseRules.Checkmate);
  }

  [Fact]
  public void TestTheHostDecides() {
    var lobbies = new LobbyManager();
    var clara = new LobbyPlayerData { PlayerId = 1, Name = "Clara" };
    lobbies.Create(UsualRules.For(players: 3, size: 14) with { House = HouseRules.Fireworks }, clara, out var table)
      .ShouldBe(LobbyActionResult.Ok);
    lobbies.JoinLobby(table!.Id, new LobbyPlayerData { PlayerId = 2, Name = "Dario" }).ShouldBe(LobbyActionResult.Ok);
    lobbies.SetReady(table.Id, 2, true).ShouldBe(LobbyActionResult.Ok);
    ChangeLobbyPacket Rules(HouseRules house) => new() { LobbyId = table.Id, Rules = table.Rules with { House = house } };
    lobbies.Change(Rules((HouseRules)(1u << 20)), 1).ShouldBe(LobbyActionResult.InvalidParameters, "Nobody has ever heard of that one");
    lobbies.Change(Rules(HouseRules.RollForIt | HouseRules.SpecialDelivery), 1).ShouldBe(LobbyActionResult.Ok);
    (table.House, table[2]!.Ready).ShouldBe((HouseRules.RollForIt | HouseRules.SpecialDelivery, false), "It isn't the match that Dario said yes to");
    lobbies.Create(UsualRules.For(players: 3, size: 14) with { House = (HouseRules)(1u << 20) }, clara, out _)
      .ShouldBe(LobbyActionResult.InvalidParameters);
    Enum.GetValues<HouseRules>().Aggregate((a, b) => a | b).ShouldBe(House.ALL);
  }
}
