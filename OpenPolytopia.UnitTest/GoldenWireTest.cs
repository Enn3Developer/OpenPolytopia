namespace OpenPolytopia;

using System.Text.Json;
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

  private static readonly JsonSerializerOptions _json = new() { IncludeFields = true };

  /// <summary>One of every packet there is, with something in every field.</summary>
  internal static Dictionary<uint, IPacket> AllPackets() {
    var packets = new Dictionary<uint, IPacket>();
    for (var id = 0u; id < MANY; id++) if (PacketCatalog.Create(id) is { } packet) packets[id] = Filler.Fill(packet);
    return packets;
  }

  /// <summary>Everything that somebody can see of it, apart from what the server only writes down for itself.</summary>
  private static string Describe(IPacket packet) {
    var tables = packet switch { LobbyUpdatedPacket updated => [updated.Lobby], GetLobbiesResponsePacket all => all.Lobbies, _ => [] };
    foreach (var table in tables) table.EmptySince = null;
    return JsonSerializer.Serialize(packet, packet.GetType(), _json);
  }

  [Fact]
  public void TestEveryPacketIsStillWrittenTheSameWay() {
    foreach (var (id, packet) in AllPackets()) {
      packet.Id.ShouldBe(id);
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
      Describe(back).ShouldBe(Describe(packet), $"{packet.GetType().Name} has lost something on the way");
    }
  }

  [Fact]
  public void TestNoPacketHasGoneMissing() =>
    Golden.ShouldNameEverything(FILE, [.. AllPackets().Values.Select(packet => packet.GetType().Name)]);
}
