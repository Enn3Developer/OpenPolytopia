namespace OpenPolytopia;

using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using Common.Gameplay;
using Common.Network;
using Common.Network.Packets;
using Shouldly;

/// <summary>An order takes a round trip and a bit of thinking. Everything else that could make it longer is watched here.</summary>
public class LatencyTest {
  private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

  /// <summary>A stream that remembers in how many pieces it was written.</summary>
  private sealed class PieceCounter : MemoryStream {
    public List<int> Pieces { get; } = [];
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) {
      Pieces.Add(buffer.Length);
      return base.WriteAsync(buffer, cancellationToken);
    }
  }

  [Fact]
  public async Task TestAnAnswerAndItsNewsLeaveInOneWrite() {
    PacketRegistrar.RegisterAllPackets();
    IPacket[] action = [new MoveTroopResponsePacket { Result = GameActionResult.Ok }, new TroopMovedPacket { GameId = 7, PlayerId = 2 }, new GameClockPacket { GameId = 7 }];
    var queue = Channel.CreateUnbounded<byte[]>();
    foreach (var packet in action) queue.Writer.TryWrite(PacketProtocol.FramePacket(packet));
    // Something as big as this goes alone.
    queue.Writer.TryWrite(PacketProtocol.FramePacket(new ChatMessagePacket { Text = new string('x', 40_000) }));
    queue.Writer.TryWrite(PacketProtocol.FramePacket(new KeepAlivePacket()));
    queue.Writer.Complete();

    using var stream = new PieceCounter();
    using var nobody = new TcpClient();
    using var connection = new NetworkConnection(1, nobody, stream);
    await connection.SendAllAsync(queue.Reader, _timeout);
    stream.Pieces.Count.ShouldBe(3, "the second of two small writes would wait for a whole round trip");
    stream.Pieces[0].ShouldBe(action.Sum(packet => PacketProtocol.FramePacket(packet).Length));

    // Whoever reads them doesn't notice, in any version of the game.
    using var received = new MemoryStream(stream.ToArray());
    (await PacketProtocol.ReadPacketAsync(received)).ShouldBeOfType<MoveTroopResponsePacket>().Result.ShouldBe(GameActionResult.Ok);
    (await PacketProtocol.ReadPacketAsync(received)).ShouldBeOfType<TroopMovedPacket>().PlayerId.ShouldBe(2u);
    (await PacketProtocol.ReadPacketAsync(received)).ShouldBeOfType<GameClockPacket>();
    (await PacketProtocol.ReadPacketAsync(received)).ShouldBeOfType<ChatMessagePacket>().Text.Length.ShouldBe(40_000);
    (await PacketProtocol.ReadPacketAsync(received)).ShouldBeOfType<KeepAlivePacket>();
    received.Position.ShouldBe(received.Length);
  }

  [Fact]
  public async Task TestSmallPacketsDoNotWaitForAcknowledgements() {
    using var server = new ServerConnection(0, "127.0.0.1");
    var accepted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    server.OnClientConnected += client => accepted.TrySetResult(client.NoDelay);
    _ = server.RunAsync();
    using var dialed = await ClientConnection.DialAsync([IPAddress.Loopback], server.Port).WaitAsync(_timeout);
    dialed.NoDelay.ShouldBeTrue();
    (await accepted.Task.WaitAsync(_timeout)).ShouldBeTrue();
  }

  [Fact]
  public async Task TestEveryAddressIsTriedAndMacsDeclineEcn() {
    // There is nobody at the first address: the next one has to do.
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    using var dialed = await ClientConnection.DialAsync([IPAddress.IPv6Loopback, IPAddress.Loopback], ((IPEndPoint)listener.LocalEndpoint).Port).WaitAsync(_timeout);
    dialed.Connected.ShouldBeTrue();
    if (!OperatingSystem.IsMacOS()) return;
    var mode = new byte[sizeof(int)];
    dialed.Client.GetRawSocketOption((int)SocketOptionLevel.Tcp, 0x210, mode);
    BitConverter.ToInt32(mode).ShouldBe(2, "there are lines that lose everything that is marked with ECN");
  }
}
