namespace OpenPolytopia.Common.Network;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using Packets;

/// <summary>Client-side connection to the game server (TLS by default for non-loopback addresses).</summary>
public class ClientConnection(string address, int port, bool? useTls = null) : IDisposable {
  /// <summary>Left alone, the system waits more than a minute for a computer that is off.</summary>
  private static readonly TimeSpan CONNECT_TIMEOUT = TimeSpan.FromSeconds(10);
  /// <summary>The option of macOS that says whether a connection asks for ECN, and the value for "no".</summary>
  private const int TCP_ECN_MODE = 0x210, ECN_MODE_DISABLE = 2;

  private readonly CancellationTokenSource _cts = new();
  private TcpClient? _client;
  private NetworkConnection? _connection;
  private int _disposed;
  private int _roundTrip = -1;
  private ulong _watching;

  public bool UsesTls { get; } = useTls ?? !IsLoopback(address);
  public ConcurrentQueue<IPacket> IncomingPackets { get; } = new();
  public event Action? OnDisconnected;
  public bool Connected => _connection?.Connected ?? false;
  /// <summary>How long the other end may take to show who it is.</summary>
  public TimeSpan HandshakeTimeout { get; init; } = TimeSpan.FromSeconds(10);
  /// <summary>How often it looks whether the server is still there. Tests are in more of a hurry than people.</summary>
  public TimeSpan CheckInterval { get; init; } = TimeSpan.FromSeconds(1);
  /// <summary>Whether it asks the server from time to time if it's still there, once the two have greeted each other.</summary>
  public bool Pulses { get; set; }
  /// <summary>The match on screen, or 0: the server says how it's going with every pulse.</summary>
  public ulong Watching { get => Volatile.Read(ref _watching); set => Volatile.Write(ref _watching, value); }
  /// <summary>How long it takes to the server and back; null as long as nobody has answered a pulse.</summary>
  public TimeSpan? RoundTrip => Volatile.Read(ref _roundTrip) is >= 0 and var ms ? TimeSpan.FromMilliseconds(ms) : null;

  public async Task ConnectAsync() {
    PacketRegistrar.RegisterAllPackets();
    using (var attempt = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token)) {
      attempt.CancelAfter(CONNECT_TIMEOUT);
      _client = await DialAsync(await Dns.GetHostAddressesAsync(address, attempt.Token), port, attempt.Token);
    }
    // Whoever has left in the meantime didn't have anything to hang up yet.
    if (Interlocked.CompareExchange(ref _disposed, 0, 0) != 0) {
      _client.Dispose();
      throw new ObjectDisposedException(nameof(ClientConnection));
    }

    var stream = UsesTls ? await AuthenticateAsync(_client) : null;
    var connection = _connection = new NetworkConnection(0, _client, stream);
    connection.OnPacketReceived += PacketReceivedAsync;
    connection.OnDisconnected += _ => OnDisconnected?.Invoke();

    // Not on the thread of whoever connects: in the game that one draws. As long as it's busy, with a new scene for example, nobody would
    // read or answer anything.
    var life = _cts.Token;
    _ = Task.Run(() => connection.RunAsync(life), CancellationToken.None);
    _ = Task.Run(() => WatchAsync(connection, life), CancellationToken.None);
  }

  public async Task SendPacketAsync(IPacket packet) {
    if (_connection != null) await _connection.SendPacketAsync(packet, _cts.Token);
  }

  public void Disconnect() {
    _cts.Cancel();
    _connection?.Close();
  }

  private static bool IsLoopback(string address) =>
    string.Equals(address, "localhost", StringComparison.OrdinalIgnoreCase) ||
    (IPAddress.TryParse(address, out var ip) && IPAddress.IsLoopback(ip));

  /// <summary>
  /// Connects to the first address of a server that answers. macOS asks for ECN on every connection, and there are lines that
  /// throw away whatever is marked with it: there everything that the server says gets lost the first time, and only comes when
  /// it is repeated, a third of a second later. Nobody needs it for a few small packets.
  /// </summary>
  /// <param name="addresses">Where it may be, in the order to try them.</param>
  /// <param name="port">Its port.</param>
  /// <param name="ct">When to give up.</param>
  public static async Task<TcpClient> DialAsync(IReadOnlyList<IPAddress> addresses, int port, CancellationToken ct = default) {
    for (var i = 0; ; i++) {
      TcpClient? client = null;
      try {
        // Each address gets a socket of its own: one with an option that .NET doesn't know can't be used for a second try.
        client = new TcpClient(addresses[i].AddressFamily) { NoDelay = true };
        if (OperatingSystem.IsMacOS()) DeclineEcn(client.Client);
        await client.ConnectAsync(addresses[i], port, ct);
        return client;
      }
      catch (Exception e) {
        client?.Dispose();
        if (e is not SocketException || i == addresses.Count - 1) throw;
      }
    }
  }

  private static void DeclineEcn(Socket socket) {
    try { socket.SetRawSocketOption((int)SocketOptionLevel.Tcp, TCP_ECN_MODE, BitConverter.GetBytes(ECN_MODE_DISABLE)); }
    // It works without, only not as well everywhere.
    catch (SocketException) { }
  }

  private async Task<Stream> AuthenticateAsync(TcpClient client) {
    var ssl = new SslStream(client.GetStream(), false);
    try {
      using var handshake = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
      handshake.CancelAfter(HandshakeTimeout);
      await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions {
        TargetHost = address,
        EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
      }, handshake.Token);
    }
    catch {
      await ssl.DisposeAsync();
      throw;
    }
    return ssl;
  }

  private static uint Now => (uint)(Stopwatch.GetTimestamp() / (Stopwatch.Frequency / 1000));

  /// <summary>Asks whether the server is still there, and hangs up when it isn't.</summary>
  private async Task WatchAsync(NetworkConnection connection, CancellationToken ct) {
    using var timer = new PeriodicTimer(CheckInterval);
    var vigil = new Vigil(connection.LastReceived);
    try {
      while (await timer.WaitForNextTickAsync(ct)) {
        var (isOver, asks) = vigil.Look(connection.LastReceived, DateTime.UtcNow, RoundTrip != null);
        if (isOver) {
          connection.Close();
          return;
        }
        if (asks && Pulses) await connection.SendPacketAsync(new PulsePacket { Stamp = Now, GameId = Watching }, ct);
      }
    }
    catch (Exception e) when (e is OperationCanceledException or IOException or ObjectDisposedException or SocketException) { }
  }

  private async Task PacketReceivedAsync(NetworkConnection connection, IPacket packet) {
    if (packet is KeepAlivePacket keepAlive) {
      await connection.SendPacketAsync(keepAlive, _cts.Token);
      return;
    }
    // One that was slow doesn't mean that the line is.
    if (packet is PulseResponsePacket pulse && unchecked((int)(Now - pulse.Stamp)) is >= 0 and var took)
      Volatile.Write(ref _roundTrip, _roundTrip < 0 ? took : ((_roundTrip * 3) + took) / 4);
    IncomingPackets.Enqueue(packet);
  }

  public void Dispose() {
    if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
    Disconnect();
    _cts.Dispose();
    _connection?.Dispose();
    _client?.Dispose();
    GC.SuppressFinalize(this);
  }
}
