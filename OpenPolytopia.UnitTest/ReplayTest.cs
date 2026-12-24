namespace OpenPolytopia.UnitTest;

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;
using OpenPolytopia.Server;
using Shouldly;

public class ReplayTest {
  private const uint SIZE = 11;

  private static readonly List<ReplayPlayerMeta> _players = [
    new() { PlayerId = 1, Name = "Alice", Tribe = (uint)TribeType.Imperius },
    new() { PlayerId = 2, Name = "Bob", Tribe = (uint)TribeType.Cymanti },
  ];

  private static MatchReplayPacket PacketOf(byte[] recording, byte[]? terrain = null) => new() {
    Result = GameActionResult.Ok, GameId = 7, GridSize = SIZE, Players = _players,
    StaticTerrain = terrain ?? new byte[SIZE * SIZE], CompressedFrames = recording
  };

  private static TileUpdate TileAt(uint index, ulong tile, uint troop = 0) =>
    new() { Index = index, Tile = tile, Troop = troop, TroopNote = troop * 3, BuiltTurn = index };

  private static ReplayRecorder NewRecorder() {
    var recorder = new ReplayRecorder(SIZE, 30, [1, 2]);
    recorder.Add(new ReplayFrame {
      Event = ReplayEvent.Board, Player = 1, Numbers = [1],
      Update = new GameUpdate {
        Tiles = [.. Enumerable.Range(0, (int)(SIZE * SIZE)).Select(i => TileAt((uint)i, (ulong)i * 977))],
        Players = [new GamePlayerData { PlayerId = 1, Alive = true, Stars = 5, ResearchedTechs = ["hunting"] }]
      }
    });
    return recorder;
  }

  [Fact]
  public void EveryKindOfNewsComesBackAsItWas() {
    var recorder = NewRecorder();
    var update = new GameUpdate {
      Tiles = [TileAt(12, 99, 42), TileAt(3, 5)], ExplorerTrail = [3, 4, 5],
      Players = [new GamePlayerData {
        PlayerId = 1, Alive = true, Stars = 2, Score = 340, ResearchedTechs = ["hunting", "archery"], Embassies = [2]
      }]
    };
    List<IPacket> news = [
      new TurnStartedPacket { GameId = 7, Turn = 2, PlayerId = 2, Update = update },
      new TroopMovedPacket { GameId = 7, PlayerId = 1, From = new(1, 2), To = new(10, 10), Update = update },
      new CombatPacket {
        GameId = 7, PlayerId = 2, From = new(4, 4), Target = new(5, 5), AttackerHp = 6, DefenderHp = 0,
        DefenderKilled = true, AttackerPosition = new(5, 5), Update = update
      },
      new CombatPacket {
        GameId = 7, PlayerId = 2, From = new(4, 4), Target = new(5, 5), AttackerKilled = true, DefenderHp = 3,
        AttackerPosition = new(4, 4), Update = update
      },
      new TroopTrainedPacket {
        GameId = 7, PlayerId = 1, Position = new(0, 1), TroopType = (uint)TroopType.Rider, Update = update
      },
      new TechResearchedPacket { GameId = 7, PlayerId = 1, TechId = "archery", Update = update },
      new BuildingBuiltPacket {
        GameId = 7, PlayerId = 1, Position = new(3, 0), Building = (uint)BuildingType.Farm, Update = update
      },
      new CityCapturedPacket {
        GameId = 7, PlayerId = 1, Position = new(9, 9), PreviousOwner = 2, EliminatedPlayer = 2, Update = update
      },
      new CityRewardChosenPacket { GameId = 7, PlayerId = 1, Position = new(3, 3), Level = 5, Choice = 1, Update = update },
      new TileActionAppliedPacket { GameId = 7, PlayerId = 1, Position = new(3, 4), Action = 9, Detail = 4, Update = update },
      new DiplomacyActionSuccessPacket {
        GameId = 7, PlayerId = 1, TargetPlayerId = 2, Action = 2, NewState = 1, Update = update
      },
      new PlayerEliminatedPacket { GameId = 7, PlayerId = 2, Update = update },
    ];
    foreach (var packet in news) recorder.Add(ReplayFrame.Of(packet, update).ShouldNotBeNull());

    var replay = Replay.Read(PacketOf(recorder.ToArray())).ShouldNotBeNull();
    (replay.GridSize, replay.MaxTurns).ShouldBe((SIZE, 30u));
    replay.Frames.Count.ShouldBe(news.Count + 1);
    for (var i = 0; i < news.Count; i++) {
      var back = replay.Frames[i + 1].ToPacket(7).ShouldNotBeNull();
      back.GetType().ShouldBe(news[i].GetType());
      foreach (var field in back.GetType().GetFields().Where(field => field.FieldType != typeof(GameUpdate)))
        field.GetValue(back).ShouldBe(field.GetValue(news[i]), $"{back.GetType().Name}.{field.Name}");
    }

    // The first of them has the changes; the others have nothing new to say.
    var first = replay.Frames[1];
    first.Update.Tiles.Select(tile => (tile.Index, tile.Tile, tile.Troop, tile.TroopNote, tile.BuiltTurn))
      .ShouldBe([(3u, 5ul, 0u, 0u, 3u), (12u, 99ul, 42u, 126u, 12u)]);
    first.Update.ExplorerTrail.ShouldBe([3u, 4u, 5u]);
    var alice = first.Update.Players.ShouldHaveSingleItem();
    (alice.Stars, alice.Score, alice.Alive).ShouldBe((2, 340, true));
    alice.ResearchedTechs.ShouldBe(["hunting", "archery"]);
    alice.Embassies.ShouldBe([2u]);
    replay.Frames.Skip(2).ShouldAllBe(frame => frame.Update.Tiles.Count == 0 && frame.Update.Players.Count == 0);
    replay.Frames.Skip(1).ShouldAllBe(frame => frame.Turn == 2 && frame.CurrentPlayer == 2);
  }

  [Fact]
  public void RecordingGoesOnAfterARestart() {
    var (whole, before) = (NewRecorder(), NewRecorder());
    ReplayFrame Frame(uint i) => new() {
      Event = ReplayEvent.Turn, Player = 1 + (i % 2), Numbers = [1 + (i / 2)],
      Update = new GameUpdate { Tiles = [TileAt(i % 100, i * 31), TileAt((i * 7) % 100, i, i)] }
    };
    for (var i = 1u; i < 40; i++) {
      whole.Add(Frame(i));
      before.Add(Frame(i));
    }
    var after = ReplayRecorder.Resume(before.ToArray());
    after.ToArray().ShouldBe(before.ToArray());
    after.Turn.ShouldBe(before.Turn);
    for (var i = 40u; i < 9000; i++) {
      whole.Add(Frame(i));
      after.Add(Frame(i));
    }

    var (one, two) = (Replay.Read(PacketOf(whole.ToArray())).ShouldNotBeNull(), Replay.Read(PacketOf(after.ToArray())).ShouldNotBeNull());
    one.Frames.Count.ShouldBe(9000);
    two.Frames.Count.ShouldBe(9000);
    for (var i = 0; i < 9000; i += 37) {
      two.Frames[i].Update.Tiles.Select(tile => (tile.Index, tile.Tile, tile.Troop))
        .ShouldBe(one.Frames[i].Update.Tiles.Select(tile => (tile.Index, tile.Tile, tile.Troop)));
    }
  }

  [Fact]
  public void NobodyKnowsTwoNamesForTheSameThing() {
    var recorder = NewRecorder();
    foreach (var techs in (string[][])[["fungi"], ["fungi", "mycelium"], ["farming", "organization"], ["farming", "organization", "riding"]])
      recorder.Add(new ReplayFrame { Event = ReplayEvent.Turn, Player = 1, Numbers = [1], Update = new GameUpdate { Players = [new GamePlayerData { PlayerId = 1, Alive = true, ResearchedTechs = [.. techs] }] } });
    var known = Replay.Read(PacketOf(recorder.ToArray())).ShouldNotBeNull().Frames.SelectMany(frame => frame.Update.Players).Select(player => string.Join(' ', player.ResearchedTechs));
    known.ShouldBe(["hunting", "fungi", "fungi mycelium", "farming organization", "farming organization riding"]);
  }

  [Fact]
  public void OldReplaysCanStillBeWatched() {
    var terrain = Enumerable.Range(0, (int)(SIZE * SIZE)).Select(i => (byte)(i % 7 == 0 ? TileKind.Water : TileKind.Field)).ToArray();
    terrain[24] = (byte)TileKind.Village;
    using var output = new MemoryStream();
    using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
    using (var writer = new BinaryWriter(gzip)) {
      writer.Write(3u);
      for (var turn = 1u; turn <= 3; turn++) {
        writer.Write(turn);
        var tiles = new byte[terrain.Length];
        tiles[24] = (byte)(2 | (turn << 5));
        tiles[25] = 2;
        writer.Write(tiles);
        writer.Write(100 * (int)turn);
        writer.Write(50);
      }
    }

    var replay = Replay.Read(PacketOf(output.ToArray(), terrain)).ShouldNotBeNull();
    replay.Frames.Select(frame => frame.Turn).ShouldBe([1u, 2u, 3u]);
    var town = new Tile { Raw = replay.Frames[2].Update.Tiles[24].Tile };
    (town.Kind, town.Owner, town.Biome, town.GetCustomData<CityData>().Level)
      .ShouldBe((TileKind.Village, 2, TribeType.Cymanti, 3));
    new Tile { Raw = replay.Frames[0].Update.Tiles[25].Tile }.Owner.ShouldBe(2);
    replay.Frames[1].Update.Players.Select(player => player.Score).ShouldBe([200, 50]);
  }

  [Fact]
  public void BrokenReplaysAreNotWatched() {
    var good = NewRecorder().ToArray();
    Replay.Read(PacketOf([])).ShouldBeNull();
    Replay.Read(PacketOf([1, 2, 3])).ShouldBeNull();
    Replay.Read(PacketOf(good[..(good.Length / 2)])).ShouldBeNull();
    var small = PacketOf(good);
    small.GridSize = 9;
    Replay.Read(small).ShouldBeNull();
    using var output = new MemoryStream();
    using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
    using (var writer = new BinaryWriter(gzip)) writer.Write(4_000_000_000u);
    Replay.Read(PacketOf(output.ToArray())).ShouldBeNull();
  }

  /// <summary>Whoever watches a replay to the end has to see the board exactly as the players left it.</summary>
  [Fact]
  public async Task ReplayOfAWholeMatchEndsLikeTheMatch() {
    var lobby = new LobbyData { Id = 31, MaxPlayers = 3, WorldSize = 14, MapType = (uint)MapType.Archipelago };
    TribeType[] tribes = [TribeType.Kickoo, TribeType.Cymanti, TribeType.Polaris];
    for (var i = 0; i < tribes.Length; i++) {
      lobby.Players.Add(new LobbyPlayerData {
        PlayerId = (uint)(101 + i), Name = $"Bot {i}", Tribe = (uint)tribes[i], IsBot = true, Ready = true, BotDifficulty = 3
      });
    }
    var session = await new GameManager().CreateGameAsync(lobby, GameData.LoadEmbedded(), seed: 5);
    var game = session.Game;
    game.Random = new Random(5);
    var steps = 0;
    while (!game.Over && game.Turn < 16) {
      var bot = game.CurrentPlayer;
      var context = new BotTurnContext((int)game.Turn);
      while (!game.Over && game.CurrentPlayer == bot) {
        var step = BotBrain.ExecuteNextStep(session, bot, context);
        var update = session.TakeUpdate();
        session.Record(step.BuildBroadcastPacket?.Invoke(0, update), update);
        steps++;
      }
      // Halfway the server goes down and comes back.
      if (game.Turn == 8 && game.CurrentPlayer == 1) session.ResumeRecording(session.Recording, null);
    }

    var replay = Replay.Read(new MatchReplayPacket {
      GridSize = 14, Players = [.. tribes.Select((tribe, i) => new ReplayPlayerMeta { PlayerId = (uint)i + 1, Tribe = (uint)tribe })],
      CompressedFrames = session.Recording
    }).ShouldNotBeNull();
    replay.Frames.Count.ShouldBeInRange(steps / 2, steps + 40);
    var board = new TileUpdate[14 * 14];
    var stars = new Dictionary<uint, GamePlayerData>();
    foreach (var frame in replay.Frames) {
      foreach (var tile in frame.Update.Tiles) board[tile.Index] = tile;
      foreach (var player in frame.Update.Players) stars[player.PlayerId] = player;
    }
    var state = session.BuildState();
    board.Select(tile => tile.Tile).ShouldBe(state.Tiles);
    board.Select(tile => tile.Troop).ShouldBe(state.Troops);
    board.Select(tile => tile.TroopNote).ShouldBe(state.TroopNotes);
    board.Select(tile => tile.Overlay).ShouldBe(state.TileOverlays);
    board.Select(tile => tile.TroopStatus).ShouldBe(state.TroopStatuses);
    board.Select(tile => tile.BuiltTurn).ShouldBe(state.BuiltTurns);
    foreach (var player in state.Players) {
      (stars[player.PlayerId].Stars, stars[player.PlayerId].Score, stars[player.PlayerId].Alive)
        .ShouldBe((player.Stars, player.Score, player.Alive));
      stars[player.PlayerId].ResearchedTechs.ShouldBe(player.ResearchedTechs, ignoreOrder: true);
    }
    // Every turn of everybody is there, once.
    var turns = replay.Frames.Where(frame => frame.Event == ReplayEvent.Turn).Select(frame => (frame.Turn, frame.Player)).ToList();
    turns.Distinct().Count().ShouldBe(turns.Count);
    session.Recording.Length.ShouldBeLessThan(64 * 1024);
  }
}
