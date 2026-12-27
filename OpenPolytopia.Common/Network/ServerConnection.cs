namespace OpenPolytopia.Common.Network;

using System.Collections.Concurrent;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using Packets;

/// <summary>Accepts TCP connections (optionally TLS) and manages one <see cref="NetworkConnection"/> per client.</summary>
public class ServerConnection : IDisposable {
  public const int DEFAULT_MAX_CONNECTIONS = 1024;
  public const int DEFAULT_MAX_CONNECTIONS_PER_IP = 64;
  public const int DEFAULT_MAX_PENDING_HANDSHAKES = 512;
  /// <summary>
  /// How many of those can come from the same address: a few computers that knock and never say a word must not keep everybody else out.
  /// </summary>
  public const int DEFAULT_MAX_PENDING_HANDSHAKES_PER_IP = 16;

  private static readonly TimeSpan KEEP_ALIVE_INTERVAL = TimeSpan.FromSeconds(10);
  private static readonly TimeSpan TIMEOUT = TimeSpan.FromSeconds(30);
  private static readonly TimeSpan HANDSHAKE_TIMEOUT = TimeSpan.FromSeconds(10);
  private static readonly TimeSpan SEND_TIMEOUT = TimeSpan.FromSeconds(10);
  private static readonly TimeSpan ACCEPT_RETRY_DELAY = TimeSpan.FromSeconds(1);
  private static readonly TimeSpan TLS_HANDSHAKE_TIMEOUT = TimeSpan.FromSeconds(10);

  /// <summary>
  /// Who the server is, ready to be shown to everybody who comes in. Whoever works that out anew for each of them, and doesn't have all of the
  /// chain at hand, may even have to look for the rest of it on the internet while they are waiting.
  /// </summary>
  private readonly SslStreamCertificateContext? _identity;
  /// <summary>Those who are in, and those who are still showing who they are.</summary>
  private readonly Places _connections, _handshakes;
  private readonly TcpListener _listener;
  private readonly ConcurrentDictionary<uint, Client> _clients = new();
  private readonly CancellationTokenSource _cts = new();
  private uint _nextId;
  private int _stopped;

  public ServerConnection(int port, string? bindAddress = null, X509Certificate2? certificate = null,
    int maxConnections = DEFAULT_MAX_CONNECTIONS, int maxConnectionsPerIp = DEFAULT_MAX_CONNECTIONS_PER_IP,
    int maxPendingHandshakes = DEFAULT_MAX_PENDING_HANDSHAKES, int maxPendingHandshakesPerIp = DEFAULT_MAX_PENDING_HANDSHAKES_PER_IP,
    X509Certificate2Collection? chain = null) {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConnections);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConnectionsPerIp);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPendingHandshakes);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPendingHandshakesPerIp);
    _identity = certificate == null ? null : SslStreamCertificateContext.Create(certificate, chain, offline: true);
    (_connections, _handshakes) = (new Places(maxConnections, maxConnectionsPerIp), new Places(maxPendingHandshakes, maxPendingHandshakesPerIp));
    _listener = bindAddress == null
      ? TcpListener.Create(port)
      : new TcpListener(System.Net.IPAddress.Parse(bindAddress), port);
  }

  public bool TlsEnabled => _identity != null;
  /// <summary>Where it listens. Whoever asks for port 0 gets a free one, and finds out here which.</summary>
  public int Port => ((System.Net.IPEndPoint)_listener.LocalEndpoint).Port;
  public int ConnectedCount => _clients.Count;
  public event Action<NetworkConnection>? OnClientConnected;
  public event Action<NetworkConnection>? OnClientDisconnected;
  public event Func<NetworkConnection, IPacket, Task>? OnPacketReceived;

  public async Task RunAsync() {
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
          // Otherwise the second of two small packets waits until the first one has been acknowledged: a round trip for nothing.
          tcpClient.NoDelay = true;
          remoteIp = NetworkConnection.AddressOf(tcpClient);
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) {
          tcpClient.Dispose();
          continue;
        }

        if (!_connections.TryTake(remoteIp)) {
          tcpClient.Dispose();
          continue;
        }
        if (!_handshakes.TryTake(remoteIp)) {
          _connections.Free(remoteIp);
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

  private async Task SetupClientAsync(TcpClient tcpClient, string remoteIp) {
    var handshakeReleased = false;
    var slotTransferred = false;
    Stream? stream = null;
    NetworkConnection? connection = null;
    try {
      stream = await AuthenticateAsync(tcpClient);
      _handshakes.Free(remoteIp);
      handshakeReleased = true;
      if (TlsEnabled && stream == null) return;

      if (_cts.IsCancellationRequested) {
        stream?.Dispose();
        tcpClient.Dispose();
        return;
      }

      var id = Interlocked.Increment(ref _nextId);
      connection = new NetworkConnection(id, tcpClient, stream, NetworkConstants.MAX_REQUEST_SIZE);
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
      if (!handshakeReleased) _handshakes.Free(remoteIp);
      if (!slotTransferred) _connections.Free(remoteIp);
    }
  }

  private async Task<Stream?> AuthenticateAsync(TcpClient tcpClient) {
    if (_identity == null) return null;
    SslStream? ssl = null;
    try {
      ssl = new SslStream(tcpClient.GetStream(), false);
      using var cts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
      cts.CancelAfter(TLS_HANDSHAKE_TIMEOUT);
      await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions {
        ServerCertificateContext = _identity,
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
      client.Outgoing.Close();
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
    if (!client.Outgoing.TryAdd(frame) && !client.Kicked) client.Connection.Close();
  }

  private static async Task SenderLoopAsync(Client client, CancellationToken ct) {
    try { await client.Connection.SendAllAsync(client.Outgoing, SEND_TIMEOUT, ct); }
    catch (Exception) { }
    client.Connection.Close();
  }

  private async Task ClientPacketReceivedAsync(NetworkConnection connection, IPacket packet) {
    if (packet is KeepAlivePacket || !_clients.TryGetValue(connection.Id, out var client)) return;
    await client.Outgoing.CalmAsync();
    if (OnPacketReceived is { } handler) await handler(connection, packet);
  }

  private void ClientDisconnected(NetworkConnection connection) {
    if (_clients.TryRemove(connection.Id, out var client)) {
      client.Outgoing.Close();
      _connections.Free(client.RemoteIp);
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
    GC.SuppressFinalize(this);
  }

  /// <summary>Room for so many, and for so many of them from the same address.</summary>
  private sealed class Places(int most, int mostPerAddress) {
    private readonly Dictionary<string, int> _byAddress = [];
    private readonly Lock _lock = new();
    private int _taken;

    public bool TryTake(string address) {
      lock (_lock) {
        var theirs = _byAddress.GetValueOrDefault(address);
        if (_taken >= most || theirs >= mostPerAddress) return false;
        _taken++;
        _byAddress[address] = theirs + 1;
        return true;
      }
    }

    public void Free(string address) {
      lock (_lock) {
        if (!_byAddress.TryGetValue(address, out var theirs)) return;
        _taken--;
        if (theirs == 1) _byAddress.Remove(address);
        else _byAddress[address] = theirs - 1;
      }
    }
  }

  private sealed class Client(NetworkConnection connection, string remoteIp) {
    public NetworkConnection Connection { get; } = connection;
    public string RemoteIp { get; } = remoteIp;
    public DateTime ConnectedAt { get; } = DateTime.UtcNow;
    public volatile bool HandshakeDone;
    public volatile bool Kicked;
    public Backlog Outgoing { get; } = new();
  }
}
