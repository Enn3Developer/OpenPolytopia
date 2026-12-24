namespace OpenPolytopia;

using Common;
using Common.Gameplay;
using Common.Network.Packets;
using Godot;
using Server;
using Shouldly;

/// <summary>What is left of a match when somebody asks how it went.</summary>
public class MatchTaleTest {
  private const uint SIZE = 11;

  private static readonly List<ReplayPlayerMeta> _players = [.. Enumerable.Range(1, 3).Select(id => new ReplayPlayerMeta { PlayerId = (uint)id })];

  private static uint At(int x, int y) => (uint)((y * SIZE) + x);

  private static TileUpdate Tile(int x, int y, TroopType? type = null, uint player = 0, int cityOwner = 0, bool capital = false, TileKind kind = TileKind.Field, int building = 0) {
    var tile = new Tile(cityOwner > 0 ? TileKind.Village : kind) { Owner = cityOwner > 0 ? cityOwner : (int)player, Building = building };
    if (cityOwner > 0) {
      tile.City = 1;
      tile.SetCustomData(new CityData { Owner = cityOwner, Level = 1, Capital = capital });
    }
    return new TileUpdate { Index = At(x, y), Tile = tile.Raw, Troop = type is { } unit ? new TroopData { Type = unit, Player = player, Hp = 10 }.Raw : 0u };
  }

  private static GameUpdate Update(TileUpdate[] tiles, params (uint Player, int Score, uint Kills, bool Alive)[] players) => new() {
    Tiles = [.. tiles], Players = [.. players.Select(p => new GamePlayerData { PlayerId = p.Player, Score = p.Score, Kills = p.Kills, Alive = p.Alive, ResearchedTechs = p.Player == 1 ? ["hunting", "archery"] : ["riding"] })]
  };

  private static MatchTale Tell(params ReplayFrame[] frames) {
    var recorder = new ReplayRecorder(SIZE, 30, [1, 2, 3]);
    foreach (var frame in frames) recorder.Add(frame);
    return MatchTale.Of(new MatchReplayPacket { GridSize = SIZE, Players = _players, StaticTerrain = new byte[SIZE * SIZE], CompressedFrames = recorder.ToArray() });
  }

  private static ReplayFrame Turn(uint turn, uint player, params (uint, int, uint, bool)[] players) =>
    new() { Event = ReplayEvent.Turn, Player = player, Numbers = [turn], Update = Update([], players) };

  [Fact]
  public void TestTheNumbersOfAMatchComeFromItsRecording() {
    var tale = Tell(
      new() { Event = ReplayEvent.Board, Player = 1, Numbers = [1], Update = Update([
        Tile(1, 1, TroopType.Warrior, 1, cityOwner: 1, capital: true), Tile(5, 5, TroopType.Warrior, 2, cityOwner: 2, capital: true), Tile(9, 9, TroopType.Giant, 3, cityOwner: 3, capital: true),
      ], (1, 0, 0, true), (2, 0, 0, true), (3, 0, 0, true)) },
      new() { Event = ReplayEvent.Move, Player = 1, From = new(1, 1), To = new(4, 3), Update = Update([Tile(1, 1, cityOwner: 1, capital: true), Tile(4, 3, TroopType.Warrior, 1)], (1, 40, 0, true)) },
      new() { Event = ReplayEvent.Train, Player = 1, From = new(1, 1), Numbers = [(uint)TroopType.Giant], Update = Update([Tile(1, 1, TroopType.Giant, 1, cityOwner: 1, capital: true)]) },
      new() { Event = ReplayEvent.Build, Player = 1, From = new(2, 1), Numbers = [(uint)BuildingType.Farm] },
      // Fruit is gone as soon as it's eaten.
      new() { Event = ReplayEvent.Build, Player = 1, From = new(2, 2), Numbers = [(uint)BuildingType.Fruit] },
      new() { Event = ReplayEvent.Build, Player = 1, From = new(2, 3), Numbers = [(uint)BuildingType.Road] },
      Turn(1, 2),
      // The second attacks and loses the warrior: it's somebody else's kill.
      new() { Event = ReplayEvent.Fight, Player = 2, From = new(5, 5), To = new(4, 3), Numbers = [0, 6, 1], Update = Update([Tile(5, 5, cityOwner: 2, capital: true)], (1, 60, 1, true), (2, 20, 0, true)) },
      Turn(2, 1),
      new() { Event = ReplayEvent.Capture, Player = 1, From = new(5, 5), Numbers = [2, 2], Update = Update([Tile(4, 3), Tile(5, 5, TroopType.Warrior, 1, cityOwner: 1)], (1, 200, 1, true), (2, 5, 0, false)) },
      new() { Event = ReplayEvent.Capture, Player = 1, From = new(7, 7), Numbers = [0, 0] },
      // A port is as good as a ship.
      new() { Event = ReplayEvent.Build, Player = 3, From = new(9, 8), Numbers = [(uint)BuildingType.Port], Update = Update([Tile(9, 8, null, 3, kind: TileKind.Water, building: (int)WaterTileBuilding.Port)], (3, 90, 0, true)) },
      Turn(3, 1),
      // Sending a unit home isn't losing it. Losing it to somebody else is, and so is giving up a city.
      new() { Event = ReplayEvent.Action, Player = 1, From = new(5, 5), Numbers = [0, 0], Update = Update([Tile(5, 5, cityOwner: 1)]) },
      new() { Event = ReplayEvent.Capture, Player = 3, From = new(5, 5), Numbers = [1, 0], Update = Update([Tile(5, 5, cityOwner: 3)], (3, 250, 0, true)) },
      new() { Event = ReplayEvent.Elimination, Player = 3, Update = Update([Tile(9, 9, cityOwner: 3)], (3, 0, 0, false)) },
      new() { Event = ReplayEvent.End, Player = 1, Numbers = [1], Update = Update([], (1, 210, 1, true)) });

    (tale.IsWhole, tale.FirstBlood, tale.FirstBloodTurn, tale.MostTaken).ShouldBe((true, 1u, 1u, 2u));
    var (one, two, three) = (tale[1]!, tale[2]!, tale[3]!);
    one.Scores.ShouldBe([0u, 60u, 200u, 210u], "One for the beginning of every turn, and one for the end");
    two.Scores.ShouldBe([0u, 20u], "Its line ends where it went out");
    (one.Kills, one.Attacks, one.Lost, one.Trained, one.Built, one.Techs).ShouldBe((1u, 0u, 0u, 1u, 1u, 2u));
    (one.Taken, one.Villages, one.CapitalsTaken, one.LostCapital, one.Steps, one.MostUnits, one.Giants).ShouldBe((1u, 1u, 1u, false, 3u, 2u, 1u));
    (one.TurnsAhead, one.OutAt, one.Left, one.Sailed).ShouldBe((2u, 0u, false, false));
    (two.Kills, two.Attacks, two.Lost, two.LostCapital, two.OutAt, two.Left).ShouldBe((0u, 1u, 1u, true, 2u, false));
    (three.Sailed, three.OutAt, three.Left, three.Taken, three.CapitalsTaken).ShouldBe((true, 3u, true, 1u, 0u));
    tale[4].ShouldBeNull();
  }

  [Fact]
  public void TestARecordingThatStartsLateSaysSo() {
    Tell(new ReplayFrame { Event = ReplayEvent.Board, Player = 1, Numbers = [6], Update = Update([], (1, 700, 3, true)) }, Turn(7, 1)).IsWhole.ShouldBeFalse();
    MatchTale.Of(new MatchReplayPacket { GridSize = SIZE, Players = _players }).Players.ShouldBeEmpty("Nobody wrote anything down");
  }

  /// <summary>The numbers of a real match have to agree with what the match itself has counted.</summary>
  [Fact]
  public async Task TestTheTaleOfAMatchAgreesWithTheMatch() {
    var lobby = new LobbyData { Id = 5, MaxPlayers = 3, WorldSize = 11, GameMode = (uint)GameMode.Perfection };
    foreach (var tribe in (TribeType[])[TribeType.Bardur, TribeType.Kickoo, TribeType.Cymanti])
      lobby.Players.Add(new LobbyPlayerData { PlayerId = (uint)tribe + 1, Name = $"{tribe}", Tribe = (uint)tribe, Ready = true, IsBot = true, BotDifficulty = 3 });
    var session = await new GameManager().CreateGameAsync(lobby, GameData.LoadEmbedded(), 3, turns: 18);
    var game = session.Game;
    game.Random = new Random(3);
    while (!game.Over) {
      var (player, context) = (game.CurrentPlayer, new BotTurnContext((int)game.Turn));
      while (!game.Over && game.CurrentPlayer == player) {
        var step = BotBrain.ExecuteNextStep(session, player, context);
        var update = session.TakeUpdate();
        session.Record(step.BuildBroadcastPacket?.Invoke(0, update), update);
      }
    }
    session.RecordEnd(session.TakeUpdate());

    var tale = session.BuildCompletedMatchRecord(1).Tale;
    tale.IsWhole.ShouldBeTrue();
    foreach (var player in game.Players) {
      var told = tale[(uint)player.Id].ShouldNotBeNull();
      (told.Kills, told.Techs, told.OutAt == 0, told.Left).ShouldBe((player.Kills, game.TechCountOf(player.Id).Known, player.Alive, false));
      if (!player.Alive) continue;
      told.Scores[^1].ShouldBe((uint)player.Score.ScoreValue);
      told.Scores.Length.ShouldBe((int)game.Turn + 1);
      told.Trained.ShouldBeGreaterThan(0u);
    }
    tale.Players.Sum(player => (int)player.Lost).ShouldBeGreaterThanOrEqualTo(tale.Players.Sum(player => (int)player.Kills) / 2, "Whoever is taken down belonged to somebody");
  }
}
