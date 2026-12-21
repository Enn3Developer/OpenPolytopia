namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Common;
using Common.Gameplay;
using Common.Network;
using Common.Network.Packets;
using Godot;
using Shouldly;
using static GameTestFixture;

public class PacketTest {
  private static T RoundTrip<T>(T packet) where T : IPacket, new() {
    List<byte> bytes = [];
    packet.Serialize(bytes);
    var (deserialized, index) = (new T(), 0u);
    deserialized.Deserialize(bytes.ToArray(), ref index);
    index.ShouldBe((uint)bytes.Count);
    return deserialized;
  }

  private static void Check<T>(T packet, Action<T> assert) where T : IPacket, new() => assert(RoundTrip(packet));

  private static async Task<IPacket?> ReadBackAsync(byte[] bytes) {
    using var stream = new MemoryStream(bytes);
    return await PacketProtocol.ReadPacketAsync(stream);
  }

  [Fact]
  public void TestSessionAndLobbyPackets() {
    Check(new HandshakePacket { Version = "0.1.0" }, p => p.Version.ShouldBe("0.1.0"));
    Check(new HandshakeResponsePacket { Ok = true, PlayerId = 42 }, p => (p.Ok, p.PlayerId).ShouldBe((true, 42u)));
    Check(new KeepAlivePacket(), p => p.ShouldNotBeNull());
    Check(new SetNamePacket { Name = "Tester àèù" }, p => p.Name.ShouldBe("Tester àèù"));
    Check(new SetNameResponsePacket { Ok = true }, p => p.Ok.ShouldBeTrue());
    Check(new GetLobbiesPacket(), p => p.ShouldNotBeNull());

    var lobby = new LobbyData { Id = 123, MaxPlayers = 4, WorldSize = 16, GameMode = 1, MapType = 2 };
    lobby.Players.Add(new LobbyPlayerData { PlayerId = 7, Name = "Test", Tribe = 2, Ready = true });
    Check(new GetLobbiesResponsePacket { Lobbies = [lobby] }, p => {
      var l = p.Lobbies.ShouldHaveSingleItem();
      var lp = l.Players.ShouldHaveSingleItem();
      (l.Id, l.MaxPlayers, l.WorldSize, l.GameMode, l.MapType, l.ReadyCount).ShouldBe((123u, 4u, 16u, 1u, 2u, 1u));
      (lp.PlayerId, lp.Name, lp.Tribe, lp.Ready).ShouldBe((7u, "Test", 2u, true));
    });

    Check(new CreateLobbyPacket { MaxPlayers = 8, WorldSize = 18, Tribe = 3, GameMode = 2, MapType = 3 }, p =>
      (p.MaxPlayers, p.WorldSize, p.Tribe, p.GameMode, p.MapType).ShouldBe((8u, 18u, 3u, 2u, 3u)));
    Check(new CreateLobbyResponsePacket { Result = LobbyActionResult.Ok, LobbyId = 99 }, p => (p.Result, p.LobbyId).ShouldBe((LobbyActionResult.Ok, 99u)));
    Check(new JoinLobbyPacket { LobbyId = 21, Tribe = 4 }, p => (p.LobbyId, p.Tribe).ShouldBe((21u, 4u)));
    Check(new JoinLobbyResponsePacket { Result = LobbyActionResult.LobbyFull, LobbyId = 5 }, p => (p.Result, p.LobbyId).ShouldBe((LobbyActionResult.LobbyFull, 5u)));
    Check(new LeaveLobbyPacket { LobbyId = 33 }, p => p.LobbyId.ShouldBe(33u));
    Check(new LeaveLobbyResponsePacket { Result = LobbyActionResult.NotInLobby, LobbyId = 33 }, p => (p.Result, p.LobbyId).ShouldBe((LobbyActionResult.NotInLobby, 33u)));
    Check(new SetReadyPacket { LobbyId = 11, Ready = true }, p => (p.LobbyId, p.Ready).ShouldBe((11u, true)));
    Check(new SetReadyResponsePacket { Result = LobbyActionResult.Ok, LobbyId = 11 }, p => (p.Result, p.LobbyId).ShouldBe((LobbyActionResult.Ok, 11u)));

    var updated = new LobbyData { Id = 55, MaxPlayers = 2, WorldSize = 11, GameMode = 2, MapType = 1 };
    updated.Players.Add(new LobbyPlayerData { PlayerId = 9, Name = "Test", Tribe = 1 });
    Check(new LobbyUpdatedPacket { Lobby = updated }, p =>
      (p.Lobby.Id, p.Lobby.MaxPlayers, p.Lobby.WorldSize, p.Lobby.GameMode, p.Lobby.MapType, p.Lobby.Players.Count, p.Lobby.Players[0].Name)
        .ShouldBe((55u, 2u, 11u, 2u, 1u, 1, "Test")));
    Check(new LobbyDeletedPacket { LobbyId = 55 }, p => p.LobbyId.ShouldBe(55u));
    Check(new GameStartedPacket { LobbyId = 3, Players = [new LobbyPlayerData { PlayerId = 1, Name = "A" }, new LobbyPlayerData { PlayerId = 2, Name = "B" }] },
      p => (p.LobbyId, p.Players.Count, p.Players[1].Name).ShouldBe((3u, 2, "B")));
  }

  [Fact]
  public void TestGamePackets() {
    Check(new GetGameStatePacket { GameId = 7 }, p => p.GameId.ShouldBe(7ul));
    var player = new GamePlayerData { PlayerId = 1, Name = "A", Tribe = 2, Stars = 5, Score = 10, Alive = true, ResearchedTechs = ["warrior"] };
    Check(new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 3, WorldSize = 16, Turn = 2, CurrentPlayer = 1, MaxTurns = 30,
      Over = false, Winner = 0, Players = [player], Tiles = [1ul, 2ul], Troops = [0u, 5u]
    }, p => {
      (p.GameId, p.WorldSize, p.Players[0].Name).ShouldBe((3ul, 16u, "A"));
      p.Tiles.ShouldBe([1ul, 2ul]);
      p.Troops.ShouldBe([0u, 5u]);
      p.FogMask.ShouldBeEmpty();
      p.IsTileExplored(0).ShouldBeTrue();
      p.IsTileExplored(1).ShouldBeTrue();
    });
    Check(new GameStatePacket {
      Result = GameActionResult.Ok, GameId = 4, WorldSize = 4, Turn = 1, CurrentPlayer = 1, MaxTurns = 30,
      Over = false, Winner = 0, Players = [player], Tiles = [1ul, 2ul, 3ul], Troops = [4u, 5u, 6u], FogMask = [0b0000_0101, 0b0000_0010]
    }, p => {
      p.FogMask.ShouldBe(new byte[] { 0b0000_0101, 0b0000_0010 });
      p.IsTileExplored(0).ShouldBeTrue();
      p.IsTileExplored(1).ShouldBeFalse();
      p.IsTileExplored(2).ShouldBeTrue();
      p.IsTileExplored(9).ShouldBeTrue();
      p.IsTileExplored(16).ShouldBeFalse();
    });
    Check(new MoveTroopPacket { GameId = 1, From = P(1, 2), To = P(3, 4) }, p => (p.From, p.To).ShouldBe((P(1, 2), P(3, 4))));
    Check(new MoveTroopResponsePacket { Result = GameActionResult.Unreachable }, p => p.Result.ShouldBe(GameActionResult.Unreachable));
    Check(new TroopMovedPacket { GameId = 1, PlayerId = 2, From = P(0, 0), To = P(1, 1), Update = new GameUpdate { Tiles = [new TileUpdate { Index = 4, Tile = 9, Troop = 2 }] } },
      p => (p.PlayerId, p.Update.Tiles[0].Index, p.Update.Tiles[0].Tile).ShouldBe((2u, 4u, 9ul)));
    Check(new AttackPacket { GameId = 1, From = P(1, 1), Target = P(2, 2) }, p => (p.From, p.Target).ShouldBe((P(1, 1), P(2, 2))));
    Check(new AttackResponsePacket { Result = GameActionResult.OutOfRange }, p => p.Result.ShouldBe(GameActionResult.OutOfRange));
    Check(new CombatPacket { GameId = 1, PlayerId = 1, From = P(0, 0), Target = P(1, 0), AttackerHp = 8, DefenderHp = 0, AttackerKilled = false, DefenderKilled = true, AttackerPosition = P(1, 0), Update = new() },
      p => (p.AttackerHp, p.DefenderKilled, p.AttackerPosition).ShouldBe((8u, true, P(1, 0))));
    Check(new TrainTroopPacket { GameId = 1, City = P(2, 2), TroopType = 3 }, p => (p.City, p.TroopType).ShouldBe((P(2, 2), 3u)));
    Check(new TrainTroopResponsePacket { Result = GameActionResult.CityFull }, p => p.Result.ShouldBe(GameActionResult.CityFull));
    Check(new TroopTrainedPacket { GameId = 1, PlayerId = 2, Position = P(3, 3), TroopType = 1, Update = new() },
      p => (p.PlayerId, p.Position, p.TroopType).ShouldBe((2u, P(3, 3), 1u)));
    Check(new ResearchTechPacket { GameId = 1, TechId = "climbing" }, p => p.TechId.ShouldBe("climbing"));
    Check(new ResearchTechResponsePacket { Result = GameActionResult.TechLocked }, p => p.Result.ShouldBe(GameActionResult.TechLocked));
    Check(new TechResearchedPacket { GameId = 1, PlayerId = 2, TechId = "riding", Update = new() }, p => (p.PlayerId, p.TechId).ShouldBe((2u, "riding")));
    Check(new BuildPacket { GameId = 1, Position = P(5, 5), Building = 2 }, p => (p.Position, p.Building).ShouldBe((P(5, 5), 2u)));
    Check(new BuildResponsePacket { Result = GameActionResult.MissingResource }, p => p.Result.ShouldBe(GameActionResult.MissingResource));
    Check(new BuildingBuiltPacket { GameId = 1, PlayerId = 2, Position = P(5, 5), Building = 2, Update = new() },
      p => (p.PlayerId, p.Position, p.Building).ShouldBe((2u, P(5, 5), 2u)));
    Check(new CapturePacket { GameId = 1, Position = P(6, 6) }, p => p.Position.ShouldBe(P(6, 6)));
    Check(new CaptureResponsePacket { Result = GameActionResult.NotACaptureTarget }, p => p.Result.ShouldBe(GameActionResult.NotACaptureTarget));
    Check(new CityCapturedPacket { GameId = 1, PlayerId = 2, Position = P(6, 6), PreviousOwner = 3, EliminatedPlayer = 3, Update = new() },
      p => (p.PreviousOwner, p.EliminatedPlayer).ShouldBe((3u, 3u)));
    Check(new EndTurnPacket { GameId = 9 }, p => p.GameId.ShouldBe(9ul));
    Check(new EndTurnResponsePacket { Result = GameActionResult.NotYourTurn }, p => p.Result.ShouldBe(GameActionResult.NotYourTurn));
    Check(new TurnStartedPacket { GameId = 1, Turn = 4, PlayerId = 2, Update = new() }, p => (p.Turn, p.PlayerId).ShouldBe((4u, 2u)));
    Check(new PlayerEliminatedPacket { GameId = 1, PlayerId = 3, Update = new() }, p => p.PlayerId.ShouldBe(3u));
    Check(new GameOverPacket { GameId = 1, Winner = 1, Players = [new GamePlayerData { PlayerId = 1, Name = "A", Alive = true }] },
      p => (p.Winner, p.Players[0].Name).ShouldBe((1u, "A")));
    Check(new ChooseCityRewardPacket { ExpectedTurn = 3, GameId = 11, Position = P(2, 4), Choice = 1 },
      p => (p.ExpectedTurn, p.GameId, p.Position, p.Choice).ShouldBe((3u, 11ul, P(2, 4), 1u)));
    Check(new ChooseCityRewardResponsePacket { Result = GameActionResult.CityNotOwned },
      p => p.Result.ShouldBe(GameActionResult.CityNotOwned));
    Check(new CityRewardChosenPacket {
      GameId = 11, PlayerId = 2, Position = P(2, 4), Level = 4, Choice = 1,
      Update = new GameUpdate { Tiles = [new TileUpdate { Index = 8, Tile = 15, Troop = 3 }] }
    }, p => (p.GameId, p.PlayerId, p.Position, p.Level, p.Choice, p.Update.Tiles[0].Index)
      .ShouldBe((11ul, 2u, P(2, 4), 4u, 1u, 8u)));
    Check(new TileActionPacket { ExpectedTurn = 5, GameId = 12, Position = P(4, 1), Action = (uint)TileActionKind.BurnForest },
      p => (p.ExpectedTurn, p.GameId, p.Position, p.Action).ShouldBe((5u, 12ul, P(4, 1), (uint)TileActionKind.BurnForest)));
    Check(new TileActionResponsePacket { Result = GameActionResult.TechLocked },
      p => p.Result.ShouldBe(GameActionResult.TechLocked));
    Check(new TileActionAppliedPacket {
      GameId = 12, PlayerId = 1, Position = P(4, 1), Action = (uint)TileActionKind.GrowForest,
      Update = new GameUpdate { Tiles = [new TileUpdate { Index = 9, Tile = 21, Troop = 0 }] }
    }, p => (p.GameId, p.PlayerId, p.Position, p.Action, p.Update.Tiles[0].Tile)
      .ShouldBe((12ul, 1u, P(4, 1), (uint)TileActionKind.GrowForest, 21ul)));
    Check(new ChatMessagePacket { GameId = 7, SenderId = 9, SenderName = "Alice", Text = "Hello world!" },
      p => (p.GameId, p.SenderId, p.SenderName, p.Text).ShouldBe((7ul, 9u, "Alice", "Hello world!")));
    Check(new MapPingPacket { GameId = 7, SenderId = 2, Tile = P(6, 3), PingKind = 1 },
      p => (p.GameId, p.SenderId, p.Tile, p.PingKind).ShouldBe((7ul, 2u, P(6, 3), 1u)));
  }

  [Fact]
  public async Task TestFramingStreamReadingAndErrors() {
    PacketRegistrar.RegisterAllPackets();
    List<byte> framed = [];
    PacketProtocol.FramePacket(new HandshakePacket { Version = "0.1.0" }, framed);
    var (index, buffer) = (0u, framed.ToArray());
    UIntSerialization.Read(buffer, ref index).ShouldBe((uint)framed.Count - 4);
    UIntSerialization.Read(buffer, ref index).ShouldBe(1u);
    (await ReadBackAsync(PacketProtocol.FramePacket(new SetNamePacket { Name = "Tester" })))
      .ShouldBeOfType<SetNamePacket>().Name.ShouldBe("Tester");

    List<byte> many = [];
    PacketProtocol.FramePacket(new HandshakePacket { Version = "0.1.0" }, many);
    PacketProtocol.FramePacket(new SetReadyPacket { LobbyId = 7, Ready = true }, many);
    using var stream = new MemoryStream([.. many]);
    (await PacketProtocol.ReadPacketAsync(stream)).ShouldBeOfType<HandshakePacket>().Version.ShouldBe("0.1.0");
    var setReady = (await PacketProtocol.ReadPacketAsync(stream)).ShouldBeOfType<SetReadyPacket>();
    (setReady.LobbyId, setReady.Ready).ShouldBe((7u, true));

    List<byte> withUnknown = [];
    8u.Serialize(withUnknown);
    0xDEADBEEFu.Serialize(withUnknown);
    0u.Serialize(withUnknown);
    PacketProtocol.FramePacket(new KeepAlivePacket(), withUnknown);
    using var unknownStream = new MemoryStream([.. withUnknown]);
    (await PacketProtocol.ReadPacketAsync(unknownStream)).ShouldBeNull();
    (await PacketProtocol.ReadPacketAsync(unknownStream)).ShouldBeOfType<KeepAlivePacket>();

    foreach (var badLen in new[] { 3u, NetworkConstants.MAX_PACKET_SIZE + 1 }) {
      List<byte> bad = [];
      badLen.Serialize(bad);
      await Should.ThrowAsync<ProtocolViolationException>(() => ReadBackAsync([.. bad]));
    }

    List<byte> content = [];
    PacketRegistrar.GetPacketId(new SetNamePacket()).Serialize(content);
    100u.Serialize(content);
    List<byte> malformed = [];
    ((uint)content.Count).Serialize(malformed);
    malformed.AddRange(content);
    await Should.ThrowAsync<ProtocolViolationException>(() => ReadBackAsync([.. malformed]));
  }

  [Fact]
  public void TestSerializersAndRegistration() {
    List<byte> bytes = [];
    (-12345).Serialize(bytes);
    ((sbyte)-42).Serialize(bytes);
    ((short)-12345).Serialize(bytes);
    ((ushort)54321).Serialize(bytes);
    (-1234567890123456789L).Serialize(bytes);
    P(-3, -7).Serialize(bytes);
    Array.Empty<uint>().Serialize(bytes);
    Array.Empty<ulong>().Serialize(bytes);
    new List<string>().Serialize(bytes);

    var (buf, idx) = (bytes.ToArray(), 0u);
    IntSerialization.Read(buf, ref idx).ShouldBe(-12345);
    SByteSerialization.Read(buf, ref idx).ShouldBe((sbyte)-42);
    ShortSerialization.Read(buf, ref idx).ShouldBe((short)-12345);
    UShortSerialization.Read(buf, ref idx).ShouldBe((ushort)54321);
    LongSerialization.Read(buf, ref idx).ShouldBe(-1234567890123456789L);
    Vector2ISerialization.Read(buf, ref idx).ShouldBe(P(-3, -7));
    UIntArraySerialization.Read(buf, ref idx).ShouldBeEmpty();
    ULongArraySerialization.Read(buf, ref idx).ShouldBeEmpty();
    List<string> strings = [];
    strings.Deserialize(buf, ref idx);
    (strings.Count, idx).ShouldBe((0, (uint)bytes.Count));

    List<byte> oversized = [];
    uint.MaxValue.Serialize(oversized);
    var (ovBuf, i1, i2) = (oversized.ToArray(), 0u, 0u);
    Should.Throw<ArgumentOutOfRangeException>(() => UIntArraySerialization.Read(ovBuf, ref i1));
    Should.Throw<ArgumentOutOfRangeException>(() => ULongArraySerialization.Read(ovBuf, ref i2));

    List<byte> badFogBytes = [];
    new GameStatePacket { Result = GameActionResult.Ok, GameId = 1, WorldSize = 2 }.Serialize(badFogBytes);
    // Replace the trailing zero FogMask length (last 4 bytes) with an oversized length.
    badFogBytes.RemoveRange(badFogBytes.Count - 4, 4);
    uint.MaxValue.Serialize(badFogBytes);
    var badFogIdx = 0u;
    Should.Throw<ArgumentOutOfRangeException>(() => new GameStatePacket().Deserialize(badFogBytes.ToArray(), ref badFogIdx));

    PacketRegistrar.RegisterAllPackets();
    Type[] expected = [
      typeof(GetGameStatePacket), typeof(GameStatePacket), typeof(MoveTroopPacket), typeof(MoveTroopResponsePacket),
      typeof(TroopMovedPacket), typeof(AttackPacket), typeof(AttackResponsePacket), typeof(CombatPacket),
      typeof(TrainTroopPacket), typeof(TrainTroopResponsePacket), typeof(TroopTrainedPacket),
      typeof(ResearchTechPacket), typeof(ResearchTechResponsePacket), typeof(TechResearchedPacket),
      typeof(BuildPacket), typeof(BuildResponsePacket), typeof(BuildingBuiltPacket), typeof(CapturePacket),
      typeof(CaptureResponsePacket), typeof(CityCapturedPacket), typeof(EndTurnPacket), typeof(EndTurnResponsePacket),
      typeof(TurnStartedPacket), typeof(PlayerEliminatedPacket), typeof(GameOverPacket)
    ];
    for (var i = 0; i < expected.Length; i++) {
      PacketRegistrar.CreatePacket(18u + (uint)i).ShouldBeOfType(expected[i]);
    }
    Type[] waveTwoFiveExpected = [
      typeof(ChooseCityRewardPacket), typeof(ChooseCityRewardResponsePacket), typeof(CityRewardChosenPacket),
      typeof(TileActionPacket), typeof(TileActionResponsePacket), typeof(TileActionAppliedPacket),
      typeof(ChatMessagePacket), typeof(MapPingPacket)
    ];
    for (var i = 0; i < waveTwoFiveExpected.Length; i++) {
      PacketRegistrar.CreatePacket(56u + (uint)i).ShouldBeOfType(waveTwoFiveExpected[i]);
    }
  }
}
