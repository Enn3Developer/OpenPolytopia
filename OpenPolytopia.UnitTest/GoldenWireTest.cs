namespace OpenPolytopia;

using Common.Network;
using Common.Network.Packets;
using Shouldly;

/// <summary>
/// Every packet with something in every field, byte for byte. Clients and servers of the same version only understand each other as long as
/// nobody touches the numbers of the packets, the order of their fields or how a field is written.
/// </summary>
public class GoldenWireTest {
  private const string FILE = "golden_wire.txt";
  /// <summary>Far more than there will ever be.</summary>
  private const uint MANY = 1000;

  public GoldenWireTest() => PacketRegistrar.RegisterAllPackets();

  private static Dictionary<uint, IPacket> AllPackets() {
    var packets = new Dictionary<uint, IPacket>();
    for (var id = 0u; id < MANY; id++) if (PacketRegistrar.CreatePacket(id) is { } packet) packets[id] = Filler.Fill(packet);
    return packets;
  }

  [Fact]
  public void TestEveryPacketIsStillWrittenTheSameWay() {
    foreach (var (id, packet) in AllPackets()) {
      var frame = PacketProtocol.FramePacket(packet);
      Golden.ShouldBeAsBefore(FILE, packet.GetType().Name, $"{id} {frame.Length} {Golden.HashOf(frame)}",
        $"whoever plays version {NetworkConstants.VERSION} doesn't understand it any more");
    }
  }

  [Fact]
  public async Task TestEveryPacketComesBackAsItWas() {
    foreach (var packet in AllPackets().Values) {
      var frame = PacketProtocol.FramePacket(packet);
      var back = (await PacketProtocol.ReadPacketAsync(new MemoryStream(frame))).ShouldNotBeNull();
      back.ShouldBeOfType(packet.GetType());
      PacketProtocol.FramePacket(back).ShouldBe(frame, packet.GetType().Name);
    }
  }

  [Fact]
  public void TestNoPacketHasGoneMissing() =>
    Golden.ShouldNameEverything(FILE, [.. AllPackets().Values.Select(packet => packet.GetType().Name)]);
}
