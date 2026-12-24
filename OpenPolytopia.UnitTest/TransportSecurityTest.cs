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
    Should.NotThrow(() => ServerTls.Validate(null, source));
    Should.NotThrow(() => ServerTls.Validate("0.0.0.0", source));
    File.WriteAllBytes(path, source.Export(X509ContentType.Pfx, CERT_PASS));
    var (oldPath, oldPass) = (Environment.GetEnvironmentVariable(ServerTls.CERTIFICATE_PATH_ENV), Environment.GetEnvironmentVariable(ServerTls.CERTIFICATE_PASSWORD_ENV));
    try {
      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PATH_ENV, null);
      ServerTls.LoadCertificate().ShouldBeNull();
      Should.Throw<InvalidOperationException>(() => new GameServer(0, "0.0.0.0"));
      using (var local = new GameServer(0, "127.0.0.1", ":memory:")) { }

      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PATH_ENV, path);
      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PASSWORD_ENV, CERT_PASS);
      using var loaded = ServerTls.LoadCertificate().ShouldNotBeNull();
      (loaded.Subject, loaded.HasPrivateKey).ShouldBe((source.Subject, true));

      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PASSWORD_ENV, "wrong");
      Should.Throw<InvalidOperationException>(() => ServerTls.LoadCertificate());
      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PATH_ENV, $"{path}.missing");
      Should.Throw<FileNotFoundException>(() => ServerTls.LoadCertificate());
    }
    finally {
      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PATH_ENV, oldPath);
      Environment.SetEnvironmentVariable(ServerTls.CERTIFICATE_PASSWORD_ENV, oldPass);
      File.Delete(path);
    }
  }

  [Fact]
  public async Task TestPlaintextAndTlsServerConnectionBehavior() {
    var (plainServer, plainPort) = await StartServerAsync();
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
    var (tlsServer, tlsPort) = await StartServerAsync(cert);
    using (tlsServer) {
      tlsServer.TlsEnabled.ShouldBeTrue();
      using var untrusted = new ClientConnection("localhost", tlsPort, true);
      await Should.ThrowAsync<AuthenticationException>(untrusted.ConnectAsync().WaitAsync(_timeout));
      untrusted.Connected.ShouldBeFalse();
    }

    // Another server: the first one may count the client that has turned it down a moment later.
    (tlsServer, tlsPort) = await StartServerAsync(cert);
    using (tlsServer) {
      var connected = 0;
      tlsServer.OnClientConnected += _ => Interlocked.Increment(ref connected);
      using var plaintext = new ClientConnection("127.0.0.1", tlsPort, false);
      await plaintext.ConnectAsync();
      await plaintext.SendPacketAsync(new SetNamePacket { Name = "clear" });
      await TestPolling.WaitForPortAsync(tlsPort, _timeout, $"Nothing listening on {tlsPort}");
      connected.ShouldBe(0);
    }
  }

  [Fact]
  public async Task TestTlsHandshakeTimeoutAndEncryptedRoundTrip() {
    using (var silent = new TcpListener(IPAddress.Loopback, 0)) {
      silent.Start();
      using var client = new ClientConnection("127.0.0.1", ((IPEndPoint)silent.LocalEndpoint).Port, true);
      var connecting = client.ConnectAsync();
      using var peer = await silent.AcceptTcpClientAsync().WaitAsync(_timeout);
      await Should.ThrowAsync<OperationCanceledException>(connecting.WaitAsync(TimeSpan.FromSeconds(20)));
      client.Connected.ShouldBeFalse();
    }

    PacketRegistrar.RegisterAllPackets();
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

  private static async Task<(ServerConnection Server, int Port)> StartServerAsync(X509Certificate2? cert = null) {
    var port = TestServer.FreePort();
    var server = new ServerConnection(port, "127.0.0.1", cert);
    _ = server.RunAsync();
    await TestPolling.WaitForPortAsync(port, _timeout, $"Nothing started listening on port {port}");
    return (server, port);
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
