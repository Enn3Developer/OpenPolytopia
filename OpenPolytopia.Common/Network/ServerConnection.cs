namespace OpenPolytopia.Common.Network;

using System.Collections.Concurrent;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Channels;
using Packets;

/// <summary>Accepts TCP connections (optionally TLS) and manages one <see cref="NetworkConnection"/> per client.</summary>
public class ServerConnection : IDisposable {
  public const int DEFAULT_MAX_CONNECTIONS = 1024;
  public const int DEFAULT_MAX_CONNECTIONS_PER_IP = 64;
  public const int DEFAULT_MAX_PENDING_HANDSHAKES = 128;

  private static readonly TimeSpan KEEP_ALIVE_INTERVAL = TimeSpan.FromSeconds(10);
  private static readonly TimeSpan TIMEOUT = TimeSpan.FromSeconds(30);
  private static readonly TimeSpan HANDSHAKE_TIMEOUT = TimeSpan.FromSeconds(10);
  private static readonly TimeSpan SEND_TIMEOUT = TimeSpan.FromSeconds(10);
  private static readonly TimeSpan ACCEPT_RETRY_DELAY = TimeSpan.FromSeconds(1);
  private static readonly TimeSpan TLS_HANDSHAKE_TIMEOUT = TimeSpan.FromSeconds(10);
  private const int MAX_QUEUED_FRAMES = 256;

  private readonly X509Certificate2? _certificate;
  private readonly int _maxConnections;
  private readonly int _maxConnectionsPerIp;
  private readonly TcpListener _listener;
  private readonly ConcurrentDictionary<uint, Client> _clients = new();
  private readonly object _slotLock = new();
  private readonly Dictionary<string, int> _connectionsByIp = new();
  private int _totalConnections;
  private readonly SemaphoreSlim _pendingHandshakes;
  private readonly CancellationTokenSource _cts = new();
  private uint _nextId;
  private int _stopped;

  public ServerConnection(int port, string? bindAddress = null, X509Certificate2? certificate = null,
    int maxConnections = DEFAULT_MAX_CONNECTIONS, int maxConnectionsPerIp = DEFAULT_MAX_CONNECTIONS_PER_IP,
    int maxPendingHandshakes = DEFAULT_MAX_PENDING_HANDSHAKES) {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConnections);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConnectionsPerIp);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPendingHandshakes);
    _certificate = certificate;
    _maxConnections = maxConnections;
    _maxConnectionsPerIp = maxConnectionsPerIp;
    _listener = bindAddress == null
      ? TcpListener.Create(port)
      : new TcpListener(System.Net.IPAddress.Parse(bindAddress), port);
    _pendingHandshakes = new SemaphoreSlim(maxPendingHandshakes, maxPendingHandshakes);
  }

  public bool TlsEnabled => _certificate != null;
  /// <summary>Where it listens. Whoever asks for port 0 gets a free one, and finds out here which.</summary>
  public int Port => ((System.Net.IPEndPoint)_listener.LocalEndpoint).Port;
  public int ConnectedCount => _clients.Count;
  public event Action<NetworkConnection>? OnClientConnected;
  public event Action<NetworkConnection>? OnClientDisconnected;
  public event Func<NetworkConnection, IPacket, Task>? OnPacketReceived;

  public async Task RunAsync() {
    PacketRegistrar.RegisterAllPackets();
    _listener.Start();
    _ = KeepAliveLoopAsync(_cts.Token);

    try {
      while (!_cts.IsCancellationRequested) {
        TcpClient tcpClient;
        try {
          tcpClient = await _listener.AcceptTcpClientAsync(_cts.Token);
        }
        catch (SocketException e) {
          Console.Error.WriteLine($"Failed to accept a connection: {e.Message}");
          await Task.Delay(ACCEPT_RETRY_DELAY, _cts.Token);
          continue;
        }

        string remoteIp;
        try {
          remoteIp = GetRemoteIp(tcpClient);
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) {
          tcpClient.Dispose();
          continue;
        }

        if (!TryAcquireConnectionSlot(remoteIp)) {
          tcpClient.Dispose();
          continue;
        }
        if (!_pendingHandshakes.Wait(0)) {
          ReleaseConnectionSlot(remoteIp);
          tcpClient.Dispose();
          continue;
        }

        _ = SetupClientAsync(tcpClient, remoteIp);
      }
    }
    catch (OperationCanceledException) { }
    finally {
      _listener.Stop();
      foreach (var client in _clients.Values) client.Connection.Close();
    }
  }

  public void Stop() {
    if (Interlocked.Exchange(ref _stopped, 1) == 1) return;
    _cts.Cancel();
  }

  private static string GetRemoteIp(TcpClient tcpClient) {
    if (tcpClient.Client.RemoteEndPoint is not System.Net.IPEndPoint ep) return "unknown";
    var address = ep.Address.IsIPv4MappedToIPv6 ? ep.Address.MapToIPv4() : ep.Address;
    return address.ToString();
  }

  private bool TryAcquireConnectionSlot(string remoteIp) {
    lock (_slotLock) {
      if (_totalConnections >= _maxConnections) return false;
      var ipCount = _connectionsByIp.GetValueOrDefault(remoteIp);
      if (ipCount >= _maxConnectionsPerIp) return false;
      _totalConnections++;
      _connectionsByIp[remoteIp] = ipCount + 1;
      return true;
    }
  }

  private void ReleaseConnectionSlot(string remoteIp) {
    lock (_slotLock) {
      if (_totalConnections > 0) _totalConnections--;
      if (_connectionsByIp.TryGetValue(remoteIp, out var ipCount)) {
        if (ipCount <= 1) _connectionsByIp.Remove(remoteIp);
        else _connectionsByIp[remoteIp] = ipCount - 1;
      }
    }
  }

  private async Task SetupClientAsync(TcpClient tcpClient, string remoteIp) {
    var handshakeReleased = false;
    var slotTransferred = false;
    Stream? stream = null;
    NetworkConnection? connection = null;
    try {
      stream = await AuthenticateAsync(tcpClient);
      ReleasePendingHandshake();
      handshakeReleased = true;
      if (_certificate != null && stream == null) return;

      if (_cts.IsCancellationRequested) {
        stream?.Dispose();
        tcpClient.Dispose();
        return;
      }

      var id = Interlocked.Increment(ref _nextId);
      connection = new NetworkConnection(id, tcpClient, stream);
      connection.OnPacketReceived += ClientPacketReceivedAsync;
      connection.OnDisconnected += ClientDisconnected;

      var client = new Client(connection, remoteIp);
      _clients[id] = client;
      slotTransferred = true;
      if (_cts.IsCancellationRequested) {
        connection.Close();
        return;
      }
      OnClientConnected?.Invoke(connection);

      _ = connection.RunAsync(_cts.Token);
      _ = SenderLoopAsync(client, _cts.Token);
    }
    catch (Exception e) {
      Console.Error.WriteLine($"Failed to set up client from {remoteIp}: {e.Message}");
      if (slotTransferred) connection?.Close();
      else {
        stream?.Dispose();
        tcpClient.Dispose();
      }
    }
    finally {
      if (!handshakeReleased) ReleasePendingHandshake();
      if (!slotTransferred) ReleaseConnectionSlot(remoteIp);
    }
  }

  private void ReleasePendingHandshake() {
    try { _pendingHandshakes.Release(); }
    catch (ObjectDisposedException) { }
  }

  private async Task<Stream?> AuthenticateAsync(TcpClient tcpClient) {
    if (_certificate == null) return null;
    SslStream? ssl = null;
    try {
      ssl = new SslStream(tcpClient.GetStream(), false);
      using var cts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
      cts.CancelAfter(TLS_HANDSHAKE_TIMEOUT);
      await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions {
        ServerCertificate = _certificate,
        ClientCertificateRequired = false,
        EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
      }, cts.Token);
      return ssl;
    }
    catch (Exception e) when (e is AuthenticationException or IOException or OperationCanceledException
                                or ObjectDisposedException or SocketException) {
      Console.Error.WriteLine($"TLS handshake failed: {e.Message}");
      ssl?.Dispose();
      tcpClient.Dispose();
      return null;
    }
  }

  public void CompleteHandshake(uint id) {
    if (_clients.TryGetValue(id, out var client)) client.HandshakeDone = true;
  }

  public bool IsHandshakeDone(uint id) => _clients.TryGetValue(id, out var client) && client.HandshakeDone;

  public void CloseConnection(uint id) {
    if (_clients.TryGetValue(id, out var client)) client.Connection.Close();
  }

  public void Kick(uint id) {
    if (_clients.TryGetValue(id, out var client)) {
      client.Kicked = true;
      client.Outgoing.Writer.TryComplete();
    }
  }

  public void SendTo(uint id, IPacket packet) => SendTo(id, PacketProtocol.FramePacket(packet));

  public void SendTo(uint id, byte[] frame) {
    if (_clients.TryGetValue(id, out var client)) Enqueue(client, frame);
  }

  public void Broadcast(IPacket packet) => Broadcast(PacketProtocol.FramePacket(packet));

  public void Broadcast(byte[] frame) {
    foreach (var client in _clients.Values) {
      if (client.HandshakeDone) Enqueue(client, frame);
    }
  }

  public void BroadcastTo(IEnumerable<uint> ids, IPacket packet) {
    var frame = PacketProtocol.FramePacket(packet);
    foreach (var id in ids) SendTo(id, frame);
  }

  private static void Enqueue(Client client, byte[] frame) {
    if (!client.Outgoing.Writer.TryWrite(frame) && !client.Kicked) client.Connection.Close();
  }

  private static async Task SenderLoopAsync(Client client, CancellationToken ct) {
    try {
      await foreach (var frame in client.Outgoing.Reader.ReadAllAsync(ct)) {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(SEND_TIMEOUT);
        await client.Connection.SendFrameAsync(frame, cts.Token);
      }
    }
    catch (Exception) { }
    client.Connection.Close();
  }

  private async Task ClientPacketReceivedAsync(NetworkConnection connection, IPacket packet) {
    if (packet is KeepAlivePacket) return;
    if (OnPacketReceived is { } handler) await handler(connection, packet);
  }

  private void ClientDisconnected(NetworkConnection connection) {
    if (_clients.TryRemove(connection.Id, out var client)) {
      client.Outgoing.Writer.TryComplete();
      ReleaseConnectionSlot(client.RemoteIp);
    }
    OnClientDisconnected?.Invoke(connection);
  }

  private async Task KeepAliveLoopAsync(CancellationToken ct) {
    using var timer = new PeriodicTimer(KEEP_ALIVE_INTERVAL);
    try {
      var keepAlive = PacketProtocol.FramePacket(new KeepAlivePacket());
      while (await timer.WaitForNextTickAsync(ct)) {
        var now = DateTime.UtcNow;
        foreach (var client in _clients.Values) {
          if (now - client.Connection.LastReceived > TIMEOUT) {
            client.Connection.Close();
            continue;
          }
          if (!client.HandshakeDone) {
            if (now - client.ConnectedAt > HANDSHAKE_TIMEOUT) client.Connection.Close();
            continue;
          }
          SendTo(client.Connection.Id, keepAlive);
        }
      }
    }
    catch (OperationCanceledException) { }
  }

  public void Dispose() {
    Stop();
    _cts.Dispose();
    _listener.Dispose();
    _pendingHandshakes.Dispose();
    GC.SuppressFinalize(this);
  }

  private sealed class Client(NetworkConnection connection, string remoteIp) {
    public NetworkConnection Connection { get; } = connection;
    public string RemoteIp { get; } = remoteIp;
    public DateTime ConnectedAt { get; } = DateTime.UtcNow;
    public volatile bool HandshakeDone;
    public volatile bool Kicked;
    public Channel<byte[]> Outgoing { get; } =
      Channel.CreateBounded<byte[]>(new BoundedChannelOptions(MAX_QUEUED_FRAMES) { SingleReader = true });
  }
}
