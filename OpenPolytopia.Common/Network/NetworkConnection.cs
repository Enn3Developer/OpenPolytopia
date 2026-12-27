namespace OpenPolytopia.Common.Network;

using System.Buffers;
using System.IO;
using System.Net;
using System.Net.Sockets;
using Packets;

/// <summary>Wraps a connected <see cref="TcpClient"/> (and optional TLS stream) to send and receive packets.</summary>
/// <param name="id">Its number.</param>
/// <param name="client">The line.</param>
/// <param name="stream">What goes over it, if it isn't the plain line.</param>
/// <param name="longest">The longest packet that may come from the other end.</param>
public class NetworkConnection(uint id, TcpClient client, Stream? stream = null, uint longest = NetworkConstants.MAX_PACKET_SIZE)
  : IDisposable {
  /// <summary>Frames that are waiting together leave together, as long as they aren't more than this.</summary>
  private const int MAX_PILE = 16 * 1024;
  /// <summary>What goes out at once of a frame that is longer. A slow line gets some patience for each of the pieces.</summary>
  private const int MAX_PIECE = 64 * 1024;

  private readonly Stream _stream = stream ?? client.GetStream();
  private readonly SemaphoreSlim _writeLock = new(1, 1);
  private int _closed;

  /// <summary>Where they are, see <see cref="AddressOf"/>.</summary>
  public string RemoteAddress { get; } = AddressOf(client);
  public uint Id { get; } = id;
  public DateTime LastReceived { get; private set; } = DateTime.UtcNow;
  public bool Connected => _closed == 0 && client.Connected;
  /// <summary>Whether a small packet leaves right away, and not only when the one before it has been acknowledged.</summary>
  public bool NoDelay => client.NoDelay;

  public event Func<NetworkConnection, IPacket, Task>? OnPacketReceived;
  public event Action<NetworkConnection>? OnDisconnected;

  /// <summary>
  /// The address of the other end, to count how often somebody comes. With IPv6 everybody has a whole street of houses to themselves: there
  /// it's the street that counts.
  /// </summary>
  public static string AddressOf(TcpClient client) {
    if (client.Client.RemoteEndPoint is not IPEndPoint { Address: var address }) return "unknown";
    if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
    if (address.AddressFamily == AddressFamily.InterNetwork) return address.ToString();
    return $"{new IPAddress([.. address.GetAddressBytes()[..8], .. new byte[8]])}/64";
  }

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
  /// <param name="frames">What to send.</param>
  /// <param name="patience">How long the other end may take for each piece before nobody waits for them any more.</param>
  /// <param name="ct">Stops everything.</param>
  public async Task SendAllAsync(Backlog frames, TimeSpan patience, CancellationToken ct = default) {
    var pile = new ArrayBufferWriter<byte>();
    while (await frames.WaitAsync(ct)) {
      ReadOnlyMemory<byte> load = default;
      pile.ResetWrittenCount();
      while (frames.TryTake(load.IsEmpty ? int.MaxValue : MAX_PILE - load.Length, out var frame)) {
        // One that goes alone doesn't have to be copied.
        if (load.IsEmpty) { load = frame; continue; }
        if (pile.WrittenCount == 0) pile.Write(load.Span);
        pile.Write(frame);
        load = pile.WrittenMemory;
      }
      for (; !load.IsEmpty; load = load[Math.Min(load.Length, MAX_PIECE)..]) {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(patience);
        await SendFrameAsync(load[..Math.Min(load.Length, MAX_PIECE)], cts.Token);
      }
    }
  }

  public async Task RunAsync(CancellationToken ct = default) {
    try {
      while (!ct.IsCancellationRequested) {
        var packet = await PacketProtocol.ReadPacketAsync(_stream, longest, ct);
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
