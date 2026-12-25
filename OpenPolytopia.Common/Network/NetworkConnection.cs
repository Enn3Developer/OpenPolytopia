namespace OpenPolytopia.Common.Network;

using System.Buffers;
using System.IO;
using System.Net.Sockets;
using System.Threading.Channels;
using Packets;

/// <summary>Wraps a connected <see cref="TcpClient"/> (and optional TLS stream) to send and receive packets.</summary>
public class NetworkConnection(uint id, TcpClient client, Stream? stream = null) : IDisposable {
  /// <summary>Frames that are waiting together leave together, as long as they aren't more than this.</summary>
  private const int MAX_PILE = 16 * 1024;

  private readonly Stream _stream = stream ?? client.GetStream();
  private readonly SemaphoreSlim _writeLock = new(1, 1);
  private int _closed;

  public string RemoteAddress { get; } =
    (client.Client.RemoteEndPoint as System.Net.IPEndPoint)?.Address.ToString() ?? "unknown";
  public uint Id { get; } = id;
  public DateTime LastReceived { get; private set; } = DateTime.UtcNow;
  public bool Connected => _closed == 0 && client.Connected;
  /// <summary>Whether a small packet leaves right away, and not only when the one before it has been acknowledged.</summary>
  public bool NoDelay => client.NoDelay;

  public event Func<NetworkConnection, IPacket, Task>? OnPacketReceived;
  public event Action<NetworkConnection>? OnDisconnected;

  public async Task SendPacketAsync(IPacket packet, CancellationToken ct = default) =>
    await SendFrameAsync(PacketProtocol.FramePacket(packet), ct);

  public async Task SendFrameAsync(ReadOnlyMemory<byte> frame, CancellationToken ct = default) {
    await _writeLock.WaitAsync(ct);
    try {
      await _stream.WriteAsync(frame, ct);
    }
    finally {
      _writeLock.Release();
    }
  }

  /// <summary>
  /// Sends whatever comes out of a queue until it ends. An action is an answer and some news, one right after the other: they
  /// go out in one write, and get there at the same time.
  /// </summary>
  public async Task SendAllAsync(ChannelReader<byte[]> frames, TimeSpan patience, CancellationToken ct = default) {
    var pile = new ArrayBufferWriter<byte>();
    while (await frames.WaitToReadAsync(ct)) {
      ReadOnlyMemory<byte> load = default;
      pile.ResetWrittenCount();
      while (frames.TryPeek(out var next) && (load.IsEmpty || load.Length + next.Length <= MAX_PILE) && frames.TryRead(out var frame)) {
        // One that goes alone doesn't have to be copied.
        if (load.IsEmpty) { load = frame; continue; }
        if (pile.WrittenCount == 0) pile.Write(load.Span);
        pile.Write(frame);
        load = pile.WrittenMemory;
      }
      using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
      cts.CancelAfter(patience);
      await SendFrameAsync(load, cts.Token);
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
