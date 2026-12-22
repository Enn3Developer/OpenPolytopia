namespace OpenPolytopia.Common.Network;

using System.IO;
using System.Net.Sockets;
using Packets;

/// <summary>Wraps a connected <see cref="TcpClient"/> (and optional TLS stream) to send and receive packets.</summary>
public class NetworkConnection(uint id, TcpClient client, Stream? stream = null) : IDisposable {
  private readonly Stream _stream = stream ?? client.GetStream();
  private readonly SemaphoreSlim _writeLock = new(1, 1);
  private int _closed;

  public string RemoteAddress { get; } =
    (client.Client.RemoteEndPoint as System.Net.IPEndPoint)?.Address.ToString() ?? "unknown";
  public uint Id { get; } = id;
  public DateTime LastReceived { get; private set; } = DateTime.UtcNow;
  public bool Connected => _closed == 0 && client.Connected;

  public event Func<NetworkConnection, IPacket, Task>? OnPacketReceived;
  public event Action<NetworkConnection>? OnDisconnected;

  public async Task SendPacketAsync(IPacket packet, CancellationToken ct = default) =>
    await SendFrameAsync(PacketProtocol.FramePacket(packet), ct);

  public async Task SendFrameAsync(byte[] frame, CancellationToken ct = default) {
    await _writeLock.WaitAsync(ct);
    try {
      await _stream.WriteAsync(frame, ct);
    }
    finally {
      _writeLock.Release();
    }
  }

  public async Task RunAsync(CancellationToken ct = default) {
    try {
      while (!ct.IsCancellationRequested) {
        var packet = await PacketProtocol.ReadPacketAsync(_stream, ct);
        if (packet != null) {
          LastReceived = DateTime.UtcNow;
          if (OnPacketReceived is { } handler) await handler(this, packet);
        }
      }
    }
    catch (Exception e) when (e is OperationCanceledException or EndOfStreamException or IOException
                                or ProtocolViolationException or ObjectDisposedException or SocketException) { }
    catch (Exception e) {
      Console.Error.WriteLine($"Connection {Id} failed unexpectedly: {e.Message}");
    }
    finally {
      Close();
    }
  }

  public void Close() {
    if (Interlocked.Exchange(ref _closed, 1) == 1) return;
    try {
      _stream.Dispose();
    }
    catch (Exception e) when (e is IOException or ObjectDisposedException or SocketException) { }
    client.Close();
    OnDisconnected?.Invoke(this);
  }

  public void Dispose() {
    Close();
    _writeLock.Dispose();
    GC.SuppressFinalize(this);
  }
}
