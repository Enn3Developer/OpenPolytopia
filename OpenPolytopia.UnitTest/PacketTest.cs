namespace OpenPolytopia;

using System.Buffers.Binary;
using System.Reflection;
using Common;
using Common.Network;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>How packets go over the wire. That every single one of them does is in <see cref="GoldenWireTest"/>.</summary>
public class PacketTest {
  private static async Task<IPacket?> ReadAsync(params byte[] bytes) => await PacketProtocol.ReadPacketAsync(new MemoryStream(bytes));

  /// <summary>Something with a length in front of it, and whatever somebody wants to say in there.</summary>
  private static byte[] Frame(params byte[] content) {
    var frame = new byte[content.Length + sizeof(uint)];
    BinaryPrimitives.WriteUInt32BigEndian(frame, (uint)content.Length);
    content.CopyTo(frame, sizeof(uint));
    return frame;
  }

  private static uint NumberOf<T>() where T : IPacket, new() => new T().Id;

  // Frames ---------------------------------------------------------------------------------------------------------------

  [Fact]
  public async Task TestPacketsComeOneAfterTheOther() {
    List<byte> bytes = [];
    PacketProtocol.FramePacket(new HandshakePacket { Version = "0.1.0" }, bytes);
    var first = bytes.ToArray();
    // How long the rest is, the number, and then what's in it.
    first.ShouldBe([0, 0, 0, 13, 0, 0, 0, 1, 0, 0, 0, 5, .. "0.1.0"u8]);
    PacketProtocol.FramePacket(new SetReadyPacket { LobbyId = 7, Ready = true }, bytes);
    using var stream = new MemoryStream([.. bytes]);
    (await PacketProtocol.ReadPacketAsync(stream)).ShouldBeOfType<HandshakePacket>().Version.ShouldBe("0.1.0");
    var ready = (await PacketProtocol.ReadPacketAsync(stream)).ShouldBeOfType<SetReadyPacket>();
    (ready.LobbyId, ready.Ready).ShouldBe((7ul, true));
  }

  [Fact]
  public async Task TestWhatNobodyKnowsIsSkipped() {
    byte[] news = [.. Frame(0xDE, 0xAD, 0xBE, 0xEF, 0, 0, 0, 0), .. PacketProtocol.FramePacket(new KeepAlivePacket())];
    using var stream = new MemoryStream(news);
    (await PacketProtocol.ReadPacketAsync(stream)).ShouldBeNull();
    (await PacketProtocol.ReadPacketAsync(stream)).ShouldBeOfType<KeepAlivePacket>();
  }

  [Fact]
  public async Task TestNobodyBelievesALengthThatCannotBe() {
    await Should.ThrowAsync<ProtocolViolationException>(() => ReadAsync(0, 0, 0, 3, 1, 1, 1));
    var tooLong = new byte[4];
    BinaryPrimitives.WriteUInt32BigEndian(tooLong, NetworkConstants.MAX_PACKET_SIZE + 1);
    await Should.ThrowAsync<ProtocolViolationException>(() => ReadAsync(tooLong));
    // A name with a hundred letters, and then there aren't any.
    await Should.ThrowAsync<ProtocolViolationException>(() => ReadAsync(Frame(0, 0, 0, (byte)NumberOf<SetNamePacket>(), 0, 0, 0, 100)));
    // Something is left over.
    await Should.ThrowAsync<ProtocolViolationException>(() => ReadAsync(Frame(0, 0, 0, (byte)NumberOf<KeepAlivePacket>(), 1)));
  }

  [Fact]
  public void TestWhatIsTooLongLeavesNoTraces() {
    List<byte> bytes = [];
    PacketProtocol.FramePacket(new KeepAlivePacket(), bytes);
    var before = bytes.ToArray();
    var endless = new ChatMessagePacket { Text = new string('x', (int)NetworkConstants.MAX_PACKET_SIZE) };
    Should.Throw<ProtocolViolationException>(() => PacketProtocol.FramePacket(endless, bytes));
    bytes.ToArray().ShouldBe(before);
  }

  // What is in them -------------------------------------------------------------------------------------------------------

  [Fact]
  public void TestTheLargestByteGoesFirst() {
    List<byte> bytes = [];
    (-2).Serialize(bytes);
    ((sbyte)-42).Serialize(bytes);
    ((short)-12345).Serialize(bytes);
    ((ushort)0x1234).Serialize(bytes);
    (-1234567890123456789L).Serialize(bytes);
    0x0102030405060708ul.Serialize(bytes);
    new Vector2I(-3, 7).Serialize(bytes);
    "è".Serialize(bytes);
    new List<uint> { 5 }.Serialize(bytes);
    new List<string>().Serialize(bytes);
    var (all, index) = (bytes.ToArray(), 0u);
    all[..4].ShouldBe([0xFF, 0xFF, 0xFF, 0xFE]);
    all[7..9].ShouldBe([0x12, 0x34]);
    all[17..25].ShouldBe([1, 2, 3, 4, 5, 6, 7, 8]);

    IntSerialization.Read(all, ref index).ShouldBe(-2);
    SByteSerialization.Read(all, ref index).ShouldBe((sbyte)-42);
    ShortSerialization.Read(all, ref index).ShouldBe((short)-12345);
    UShortSerialization.Read(all, ref index).ShouldBe((ushort)0x1234);
    LongSerialization.Read(all, ref index).ShouldBe(-1234567890123456789L);
    ULongSerialization.Read(all, ref index).ShouldBe(0x0102030405060708ul);
    Vector2ISerialization.Read(all, ref index).ShouldBe(new Vector2I(-3, 7));
    StringSerialization.Read(all, ref index).ShouldBe("è");
    UIntListSerialization.Read(all, ref index).ShouldBe([5u]);
    StringListSerialization.Read(all, ref index).ShouldBeEmpty();
    index.ShouldBe((uint)all.Length);
  }

  /// <summary>Four billion of something, in a packet of four bytes: nobody makes room for them first.</summary>
  [Fact]
  public void TestNobodyMakesRoomForWhatIsNotThere() {
    byte[] many = [0xFF, 0xFF, 0xFF, 0xFF];
    void Refuse<T>(Func<byte[], uint, T> read) => Should.Throw<ArgumentOutOfRangeException>(() => read(many, 0));
    Refuse((bytes, index) => ByteArraySerialization.Read(bytes, ref index));
    Refuse((bytes, index) => UIntArraySerialization.Read(bytes, ref index));
    Refuse((bytes, index) => ULongArraySerialization.Read(bytes, ref index));
    Refuse((bytes, index) => UIntListSerialization.Read(bytes, ref index));
    Refuse((bytes, index) => StringListSerialization.Read(bytes, ref index));
    Refuse((bytes, index) => StringSerialization.Read(bytes, ref index));
    Refuse((bytes, index) => ListSerialization.Read<TileUpdate>(bytes, ref index));
  }

  /// <summary>Whoever leaves something out gets what a table is like if nobody says anything.</summary>
  [Fact]
  public void TestWhatIsNotSaidIsAsUsual() {
    var (table, create, change, state) = (new LobbyData(), new CreateLobbyPacket(), new ChangeLobbyPacket(), new GameStatePacket());
    (table.FogEnabled, table.AllowSpectators, table.SpectatorDelay, table.TimerMode).ShouldBe((true, true, false, 1u));
    (create.FogEnabled, create.AllowSpectators, create.SpectatorDelay, create.TimerMode).ShouldBe((true, true, false, 1u));
    (change.FogEnabled, change.AllowSpectators).ShouldBe((true, true));
    (state.FogEnabled, state.IsSpectator, state.SpectatorDelayed).ShouldBe((true, false, false));
    new AddBotPacket().Tribe.ShouldBe(uint.MaxValue, "Any of them");
  }

  [Fact]
  public void TestTheFogIsAMaskOverTheTiles() {
    var state = new GameStatePacket();
    (state.IsTileExplored(0), state.IsTileExplored(1000)).ShouldBe((true, true), "Without a mask there is no fog");
    state.FogMask = [0b0000_0101, 0b0000_0010];
    Enumerable.Range(0, 24).Where(tile => state.IsTileExplored((uint)tile)).ShouldBe([0, 2, 9]);
  }

  // The numbers ------------------------------------------------------------------------------------------------------------

  /// <summary>
  /// The game drops news about matches that aren't on the screen all by itself, as long as they say that they are news. These are the ones
  /// that have to do with a match and aren't: questions, orders, and what says where a match is.
  /// </summary>
  [Fact]
  public void TestEverythingThatIsNewsSaysSo() {
    Type[] others = [
      typeof(GetGameStatePacket), typeof(JoinGamePacket), typeof(LeaveGamePacket), typeof(ResignGamePacket), typeof(SpectateGamePacket),
      typeof(StopSpectatePacket), typeof(ResolveOverdueTurnPacket), typeof(HurryPacket), typeof(AskAdvicePacket), typeof(RenameCityPacket),
      typeof(SitDownPacket), typeof(GetMatchReplayPacket), typeof(GetEndingPacket), typeof(PulsePacket), typeof(DailyPacket),
      typeof(DailyReadyPacket)
    ];
    foreach (var packet in GoldenWireTest.AllPackets().Values) {
      var type = packet.GetType();
      var isAboutAMatch = type.GetMember("GameId", BindingFlags.Public | BindingFlags.Instance).Length > 0;
      (packet is IMatchNews).ShouldBe(isAboutAMatch && packet is not IOrder && !others.Contains(type), type.Name);
    }
  }

  [Fact]
  public void TestEveryOrderHasAnAnswer() {
    var packets = GoldenWireTest.AllPackets().Values.ToList();
    var orders = packets.OfType<IOrder>().ToList();
    orders.Count.ShouldBe(10);
    foreach (var order in orders)
      packets.OfType<IAnswer>().ShouldContain(answer => answer.Id > order.Id && answer.Id <= order.Id + 2, order.GetType().Name);
  }
}
