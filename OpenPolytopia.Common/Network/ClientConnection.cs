namespace OpenPolytopia.Common.Network;

using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using Packets;

/// <summary>Client-side connection to the game server (TLS by default for non-loopback addresses).</summary>
public class ClientConnection(string address, int port, bool? useTls = null) : IDisposable {
  private static readonly TimeSpan TIMEOUT = TimeSpan.FromSeconds(30);
  private static readonly TimeSpan TIMEOUT_CHECK_INTERVAL = TimeSpan.FromSeconds(5);
  private static readonly TimeSpan TLS_HANDSHAKE_TIMEOUT = TimeSpan.FromSeconds(10);
  /// <summary>Left alone, the system waits more than a minute for a computer that is off.</summary>
  private static readonly TimeSpan CONNECT_TIMEOUT = TimeSpan.FromSeconds(10);

  private readonly TcpClient _client = new();
  private readonly CancellationTokenSource _cts = new();
  private NetworkConnection? _connection;
  private int _disposed;

  public bool UsesTls { get; } = useTls ?? !IsLoopback(address);
  public ConcurrentQueue<IPacket> IncomingPackets { get; } = new();
  public event Action? OnDisconnected;
  public bool Connected => _connection?.Connected ?? false;

  public async Task ConnectAsync() {
    PacketRegistrar.RegisterAllPackets();
    using (var attempt = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token)) {
      attempt.CancelAfter(CONNECT_TIMEOUT);
      await _client.ConnectAsync(address, port, attempt.Token);
    }

    var stream = UsesTls ? await AuthenticateAsync() : null;
    _connection = new NetworkConnection(0, _client, stream);
    _connection.OnPacketReceived += PacketReceivedAsync;
    _connection.OnDisconnected += _ => OnDisconnected?.Invoke();

    _ = _connection.RunAsync(_cts.Token);
    _ = TimeoutLoopAsync(_connection, _cts.Token);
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

  private async Task<Stream> AuthenticateAsync() {
    var ssl = new SslStream(_client.GetStream(), false);
    try {
      using var handshake = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
      handshake.CancelAfter(TLS_HANDSHAKE_TIMEOUT);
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

  private static async Task TimeoutLoopAsync(NetworkConnection connection, CancellationToken ct) {
    using var timer = new PeriodicTimer(TIMEOUT_CHECK_INTERVAL);
    try {
      while (await timer.WaitForNextTickAsync(ct)) {
        if (DateTime.UtcNow - connection.LastReceived > TIMEOUT) {
          connection.Close();
          return;
        }
      }
    }
    catch (OperationCanceledException) { }
  }

  private async Task PacketReceivedAsync(NetworkConnection connection, IPacket packet) {
    if (packet is KeepAlivePacket keepAlive) {
      await connection.SendPacketAsync(keepAlive, _cts.Token);
      return;
    }
    IncomingPackets.Enqueue(packet);
  }

  public void Dispose() {
    if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
    Disconnect();
    _cts.Dispose();
    _connection?.Dispose();
    _client.Dispose();
    GC.SuppressFinalize(this);
  }
}
