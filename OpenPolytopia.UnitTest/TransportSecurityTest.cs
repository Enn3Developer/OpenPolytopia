namespace OpenPolytopia;

using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Common.Network;
using Common.Network.Packets;
using Server;
using Shouldly;

[Collection(nameof(TransportSecurityTest))]
public class TransportSecurityTest {
  private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
  private const string CERT_PASS = "test-password";

  [Fact]
  public void TestDisposalDefaultsBindRulesAndEnvironmentCertificate() {
    using (var client = new ClientConnection("localhost", 1)) { client.Dispose(); client.Dispose(); }

    (string Host, bool? Explicit, bool Expected)[] clientCases = [
      ("127.0.0.1", null, false), ("localhost", null, false), ("LOCALHOST", null, false), ("::1", null, false),
      ("example.com", null, true), ("203.0.113.7", null, true), ("127.0.0.1", true, true), ("example.com", false, false)
    ];
    foreach (var c in clientCases)
      (c.Explicit is bool tls ? new ClientConnection(c.Host, 1, tls) : new ClientConnection(c.Host, 1)).UsesTls.ShouldBe(c.Expected);
    foreach (var bad in new string?[] { null, "0.0.0.0", "203.0.113.7", "example.com" })
      Should.Throw<InvalidOperationException>(() => ServerTls.Validate(bad, null));
    foreach (var ok in new[] { "127.0.0.1", "::1" }) Should.NotThrow(() => ServerTls.Validate(ok, null));

    var path = Path.Combine(Path.GetTempPath(), $"openpolytopia-tls-{Guid.NewGuid():N}.pfx");
    using var source = CreateSelfSignedCertificate();
    Should.NotThrow(() => ServerTls.Validate(null, new ServerIdentity(source, [])));
    Should.NotThrow(() => ServerTls.Validate("0.0.0.0", new ServerIdentity(source, [])));
    File.WriteAllBytes(path, source.Export(X509ContentType.Pfx, CERT_PASS));
    var (oldPath, oldPass) = (Environment.GetEnvironmentVariable(ServerTls.CERTIFICATE_PATH_ENV), Environment.GetEnvironmentVariable(ServerTls.CERTIFICATE_PASSWORD_ENV));
    try {
      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PATH_ENV, null);
      ServerTls.LoadIdentity().ShouldBeNull();
      Should.Throw<InvalidOperationException>(() => new GameServer(0, "0.0.0.0"));
      using (var local = new GameServer(0, "127.0.0.1", ":memory:")) { }

      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PATH_ENV, path);
      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PASSWORD_ENV, CERT_PASS);
      using var loaded = ServerTls.LoadIdentity().ShouldNotBeNull();
      (loaded.Certificate.Subject, loaded.Certificate.HasPrivateKey, loaded.Chain.Count).ShouldBe((source.Subject, true, 0));

      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PASSWORD_ENV, "wrong");
      Should.Throw<InvalidOperationException>(() => ServerTls.LoadIdentity());
      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PATH_ENV, $"{path}.missing");
      Should.Throw<FileNotFoundException>(() => ServerTls.LoadIdentity());
    }
    finally {
      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PATH_ENV, oldPath);
      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PASSWORD_ENV, oldPass);
      File.Delete(path);
    }
  }

  [Fact]
  public async Task TestPlaintextAndTlsServerConnectionBehavior() {
    var (plainServer, plainPort) = StartServer();
    using (plainServer) {
      plainServer.TlsEnabled.ShouldBeFalse();
      var received = new TaskCompletionSource<IPacket>(TaskCreationOptions.RunContinuationsAsynchronously);
      plainServer.OnPacketReceived += (_, p) => { received.TrySetResult(p); return Task.CompletedTask; };
      using var client = new ClientConnection("127.0.0.1", plainPort);
      await client.ConnectAsync();
      await client.SendPacketAsync(new SetNamePacket { Name = "plaintext" });
      (await received.Task.WaitAsync(_timeout)).ShouldBeOfType<SetNamePacket>().Name.ShouldBe("plaintext");
    }

    using var cert = CreateSelfSignedCertificate();
    var (tlsServer, tlsPort) = StartServer(cert);
    using (tlsServer) {
      tlsServer.TlsEnabled.ShouldBeTrue();
      using var untrusted = new ClientConnection("localhost", tlsPort, true);
      await Should.ThrowAsync<AuthenticationException>(untrusted.ConnectAsync().WaitAsync(_timeout));
      untrusted.Connected.ShouldBeFalse();
    }

    // Another server: the first one may count the client that has turned it down a moment later.
    (tlsServer, tlsPort) = StartServer(cert);
    using (tlsServer) {
      var connected = 0;
      tlsServer.OnClientConnected += _ => Interlocked.Increment(ref connected);
      using var plaintext = new ClientConnection("127.0.0.1", tlsPort, false);
      await plaintext.ConnectAsync();
      await plaintext.SendPacketAsync(new SetNamePacket { Name = "clear" });
      await TestPolling.UntilAsync(() => Task.FromResult(!plaintext.Connected), _timeout, "It listens to people who shout");
      connected.ShouldBe(0);
    }
  }

  [Fact]
  public async Task TestTlsHandshakeTimeoutAndEncryptedRoundTrip() {
    using (var silent = new TcpListener(IPAddress.Loopback, 0)) {
      silent.Start();
      using var client = new ClientConnection("127.0.0.1", ((IPEndPoint)silent.LocalEndpoint).Port, true) {
        HandshakeTimeout = TimeSpan.FromMilliseconds(100)
      };
      var connecting = client.ConnectAsync();
      using var peer = await silent.AcceptTcpClientAsync().WaitAsync(_timeout);
      await Should.ThrowAsync<OperationCanceledException>(connecting.WaitAsync(TimeSpan.FromSeconds(20)));
      client.Connected.ShouldBeFalse();
    }

    using var cert = CreateSelfSignedCertificate();
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var acceptTask = listener.AcceptTcpClientAsync();
    using var clientTcp = new TcpClient();
    await clientTcp.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
    using var serverTcp = await acceptTask.WaitAsync(_timeout);
    await using var serverSsl = new SslStream(serverTcp.GetStream(), false);
    await using var clientSsl = new SslStream(clientTcp.GetStream(), false,
      (_, remote, _, _) => remote != null && remote.GetCertHashString() == cert.GetCertHashString());
    await Task.WhenAll(serverSsl.AuthenticateAsServerAsync(cert), clientSsl.AuthenticateAsClientAsync("localhost")).WaitAsync(_timeout);
    clientSsl.IsEncrypted.ShouldBeTrue();

    var received = new TaskCompletionSource<IPacket>(TaskCreationOptions.RunContinuationsAsynchronously);
    using var serverConn = new NetworkConnection(1, serverTcp, serverSsl);
    serverConn.OnPacketReceived += (_, p) => { received.TrySetResult(p); return Task.CompletedTask; };
    _ = serverConn.RunAsync();
    using var clientConn = new NetworkConnection(0, clientTcp, clientSsl);
    await clientConn.SendPacketAsync(new SetNamePacket { Name = "encrypted" });
    (await received.Task.WaitAsync(_timeout)).ShouldBeOfType<SetNamePacket>().Name.ShouldBe("encrypted");
  }

  /// <summary>
  /// The certificate of a real server isn't signed by an authority that everybody knows, but by somebody in between. Whoever comes in has to see
  /// all of the chain, and it's in the same file: nobody should have to look for it somewhere else.
  /// </summary>
  [Fact]
  public async Task TestWhoeverComesInSeesTheWholeChain() {
    var now = DateTimeOffset.UtcNow;
    X509Certificate2 Sign(string name, ECDsa key, X509Certificate2? issuer, bool isAuthority) {
      var request = new CertificateRequest(name, key, HashAlgorithmName.SHA256);
      request.CertificateExtensions.Add(new X509BasicConstraintsExtension(isAuthority, false, 0, true));
      using var signed = issuer == null ? request.CreateSelfSigned(now.AddDays(-1), now.AddDays(2)) : request.Create(issuer, now.AddDays(-1), now.AddDays(1), [1, 2, 3, (byte)name.Length]);
      return signed.HasPrivateKey ? new X509Certificate2(signed) : signed.CopyWithPrivateKey(key);
    }
    using var oneKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    using var anotherKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    using var myKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    using var authority = Sign("CN=Somebody everybody knows", oneKey, null, isAuthority: true);
    using var between = Sign("CN=Somebody in between", anotherKey, authority, isAuthority: true);
    using var mine = Sign("CN=localhost", myKey, between, isAuthority: false);
    var path = Path.Combine(Path.GetTempPath(), $"openpolytopia-chain-{Guid.NewGuid():N}.pfx");
    using var publicPart = X509CertificateLoader.LoadCertificate(between.RawData);
    await File.WriteAllBytesAsync(path, new X509Certificate2Collection { mine, publicPart }.Export(X509ContentType.Pfx, CERT_PASS)!);
    var (oldPath, oldPass) = (Environment.GetEnvironmentVariable(ServerTls.CERTIFICATE_PATH_ENV), Environment.GetEnvironmentVariable(ServerTls.CERTIFICATE_PASSWORD_ENV));
    try {
      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PATH_ENV, path);
      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PASSWORD_ENV, CERT_PASS);
      using var identity = ServerTls.LoadIdentity().ShouldNotBeNull();
      identity.Certificate.Subject.ShouldBe("CN=localhost");
      identity.Chain.ShouldHaveSingleItem().Subject.ShouldBe("CN=Somebody in between");

      using var server = new ServerConnection(0, "127.0.0.1", identity.Certificate, chain: identity.Chain);
      _ = server.RunAsync();
      using var client = new TcpClient();
      await client.ConnectAsync(IPAddress.Loopback, server.Port);
      List<string> seen = [];
      await using var line = new SslStream(client.GetStream(), false, (_, _, chain, _) => {
        seen.AddRange(chain!.ChainPolicy.ExtraStore.Select(one => one.Subject));
        return true;
      });
      await line.AuthenticateAsClientAsync("localhost").WaitAsync(_timeout);
      seen.ShouldContain("CN=Somebody in between");
    }
    finally {
      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PATH_ENV, oldPath);
      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PASSWORD_ENV, oldPass);
      File.Delete(path);
    }
  }

  /// <summary>
  /// Whoever knocks and never says a word has a place at the door until the server gives up. From one address there are only a few of them, or
  /// two computers would be enough to keep everybody else outside.
  /// </summary>
  [Theory]
  [InlineData(100, 2, 2)]
  [InlineData(3, 16, 3)]
  public async Task TestSilentCallersDoNotTakeTheWholeDoor(int most, int mostPerAddress, int places) {
    using var cert = CreateSelfSignedCertificate();
    using var server = new ServerConnection(0, "127.0.0.1", cert, maxPendingHandshakes: most, maxPendingHandshakesPerIp: mostPerAddress);
    _ = server.RunAsync();
    var callers = new List<TcpClient>();
    async Task<Task> KnockAsync() {
      var caller = new TcpClient();
      callers.Add(caller);
      await caller.ConnectAsync(IPAddress.Loopback, server.Port);
      // It only ends when the server hangs up.
      return caller.GetStream().ReadAsync(new byte[1]).AsTask().ContinueWith(_ => { }, TaskScheduler.Default);
    }
    var waiting = new List<Task>();
    for (var i = 0; i < places; i++) waiting.Add(await KnockAsync());
    await (await KnockAsync()).WaitAsync(_timeout);
    waiting.ShouldAllBe(caller => !caller.IsCompleted, "The others are still at the door");

    callers[0].Dispose();
    var isIn = false;
    await TestPolling.UntilAsync(async () => {
      var next = await KnockAsync();
      return isIn = await Task.WhenAny(next, Task.Delay(100)) != next;
    }, _timeout, "Nobody takes the place that is free now");
    isIn.ShouldBeTrue();
    foreach (var caller in callers) caller.Dispose();
  }

  private static (ServerConnection Server, int Port) StartServer(X509Certificate2? cert = null) {
    var server = new ServerConnection(0, "127.0.0.1", cert);
    _ = server.RunAsync();
    return (server, server.Port);
  }

  private static X509Certificate2 CreateSelfSignedCertificate() {
    using var rsa = RSA.Create(2048);
    var req = new CertificateRequest("CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    var san = new SubjectAlternativeNameBuilder();
    san.AddDnsName("localhost");
    san.AddIpAddress(IPAddress.Loopback);
    req.CertificateExtensions.Add(san.Build());
    req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
    req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
    using var cert = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    return X509CertificateLoader.LoadPkcs12(cert.Export(X509ContentType.Pfx, CERT_PASS), CERT_PASS, X509KeyStorageFlags.Exportable);
  }
}

[CollectionDefinition(nameof(TransportSecurityTest), DisableParallelization = true)]
public class TransportEnvironmentCollection { }
