namespace OpenPolytopia;

using System.Net;
using System.Net.Sockets;
using Common.Gameplay;
using Common.Network;
using Common.Network.Packets;
using Server;
using Shouldly;
using ProtocolViolationException = OpenPolytopia.Common.Network.ProtocolViolationException;

public class SecurityAuditTest {
  private static readonly TimeSpan TIMEOUT = TimeSpan.FromSeconds(10);

  private static byte[] FrameRaw(uint packetId, Action<List<byte>> writePayload) {
    List<byte> content = [];
    packetId.Serialize(content);
    writePayload(content);
    List<byte> frame = [];
    ((uint)content.Count).Serialize(frame);
    frame.AddRange(content);
    return [.. frame];
  }

  private static async Task<IPacket?> ReadPacketAsync(byte[] frame) {
    using var stream = new MemoryStream(frame);
    return await PacketProtocol.ReadPacketAsync(stream);
  }

  /// <summary>
  /// Starts a server, which is already listening when this returns. Knocking on the door to find out, like the other
  /// tests do, would take one of the few places that are counted here until the server notices that nobody came in.
  /// </summary>
  private static (ServerConnection Server, int Port) StartRawServer(
    int maxConnections = ServerConnection.DEFAULT_MAX_CONNECTIONS,
    int maxConnectionsPerIp = ServerConnection.DEFAULT_MAX_CONNECTIONS_PER_IP,
    int maxPendingHandshakes = ServerConnection.DEFAULT_MAX_PENDING_HANDSHAKES) {
    var port = TestServer.FreePort();
    var server = new ServerConnection(port, "127.0.0.1", maxConnections: maxConnections,
      maxConnectionsPerIp: maxConnectionsPerIp, maxPendingHandshakes: maxPendingHandshakes);
    _ = server.RunAsync();
    return (server, port);
  }

  [Fact]
  public async Task TestMalformedFramesThrowProtocolViolationAndKeepServerHealthy() {
    PacketRegistrar.RegisterAllPackets();

    var trailingBytes = FrameRaw(PacketRegistrar.GetPacketId(new KeepAlivePacket()), b => b.Add(0x42));
    await Should.ThrowAsync<ProtocolViolationException>(() => ReadPacketAsync(trailingBytes));

    var truncatedString = FrameRaw(PacketRegistrar.GetPacketId(new SetNamePacket()), b => 100u.Serialize(b));
    await Should.ThrowAsync<ProtocolViolationException>(() => ReadPacketAsync(truncatedString));

    var negativeStringLength = FrameRaw(PacketRegistrar.GetPacketId(new SetNamePacket()), b => 0x80000000u.Serialize(b));
    await Should.ThrowAsync<ProtocolViolationException>(() => ReadPacketAsync(negativeStringLength));

    var hugeStringLength = FrameRaw(PacketRegistrar.GetPacketId(new SetNamePacket()), b => uint.MaxValue.Serialize(b));
    await Should.ThrowAsync<ProtocolViolationException>(() => ReadPacketAsync(hugeStringLength));

    List<byte> oversized = [];
    (NetworkConstants.MAX_PACKET_SIZE + 1).Serialize(oversized);
    await Should.ThrowAsync<ProtocolViolationException>(() => ReadPacketAsync([.. oversized]));

    await using var server = await TestServer.StartTempAsync();
    using var healthy = await server.RegisterAsync("healthy");

    foreach (var bad in new[] { trailingBytes, truncatedString, negativeStringLength, hugeStringLength, [.. oversized] }) {
      using var raw = new TcpClient();
      await raw.ConnectAsync(IPAddress.Loopback, server.Port);
      await raw.GetStream().WriteAsync(bad);
      await raw.GetStream().FlushAsync();
    }

    (await healthy.GetLobbiesAsync()).Lobbies.ShouldBeEmpty();
  }

  [Fact]
  public async Task TestUnknownPacketIdDoesNotRefreshLastReceived() {
    PacketRegistrar.RegisterAllPackets();
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    var acceptTask = listener.AcceptTcpClientAsync();

    using var sender = new TcpClient();
    await sender.ConnectAsync(IPAddress.Loopback, port);
    using var receiver = await acceptTask.WaitAsync(TIMEOUT);
    using var connection = new NetworkConnection(1, receiver);
    var runTask = connection.RunAsync();

    var beforeUnknown = connection.LastReceived;
    await Task.Delay(30);
    var unknownFrame = FrameRaw(0xDEADBEEFu, b => 0u.Serialize(b));
    await sender.GetStream().WriteAsync(unknownFrame);
    await sender.GetStream().FlushAsync();

    var keepAliveSeen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    connection.OnPacketReceived += (_, p) => {
      if (p is KeepAlivePacket) keepAliveSeen.TrySetResult();
      return Task.CompletedTask;
    };
    await Task.Delay(40);
    connection.LastReceived.ShouldBe(beforeUnknown);

    await sender.GetStream().WriteAsync(PacketProtocol.FramePacket(new KeepAlivePacket()));
    await sender.GetStream().FlushAsync();
    await keepAliveSeen.Task.WaitAsync(TIMEOUT);
    connection.LastReceived.ShouldBeGreaterThan(beforeUnknown);

    connection.Close();
    await runTask.WaitAsync(TIMEOUT);
  }

  [Fact]
  public async Task TestServerConnectionEnforcesConnectionAndPerIpLimits() {
    Should.Throw<ArgumentOutOfRangeException>(() => new ServerConnection(0, "127.0.0.1", maxConnections: 0));
    Should.Throw<ArgumentOutOfRangeException>(() => new ServerConnection(0, "127.0.0.1", maxConnectionsPerIp: 0));
    Should.Throw<ArgumentOutOfRangeException>(() => new ServerConnection(0, "127.0.0.1", maxPendingHandshakes: 0));

    var (server, port) = StartRawServer(maxConnections: 2, maxConnectionsPerIp: 10);
    using (server) {
      using var c1 = new ClientConnection("127.0.0.1", port);
      using var c2 = new ClientConnection("127.0.0.1", port);
      await c1.ConnectAsync();
      await c2.ConnectAsync();
      await TestPolling.UntilAsync(() => Task.FromResult(server.ConnectedCount == 2), TIMEOUT, "two clients should connect");

      using (var c3 = new ClientConnection("127.0.0.1", port)) {
        await c3.ConnectAsync();
        await TestPolling.UntilAsync(() => Task.FromResult(!c3.Connected), TIMEOUT, "third connection should be rejected");
      }
      server.ConnectedCount.ShouldBe(2);

      c1.Dispose();
      await TestPolling.UntilAsync(() => Task.FromResult(server.ConnectedCount == 1), TIMEOUT, "slot should free on disconnect");

      using var replacement = new ClientConnection("127.0.0.1", port);
      await replacement.ConnectAsync();
      await TestPolling.UntilAsync(() => Task.FromResult(server.ConnectedCount == 2), TIMEOUT, "freed slot should be reusable");
    }

    var (perIpServer, perIpPort) = StartRawServer(maxConnections: 10, maxConnectionsPerIp: 1);
    using (perIpServer) {
      using var first = new ClientConnection("127.0.0.1", perIpPort);
      await first.ConnectAsync();
      await TestPolling.UntilAsync(() => Task.FromResult(perIpServer.ConnectedCount == 1), TIMEOUT, "first client should connect");

      using (var second = new ClientConnection("127.0.0.1", perIpPort)) {
        await second.ConnectAsync();
        await TestPolling.UntilAsync(() => Task.FromResult(!second.Connected), TIMEOUT, "second connection from same IP should be rejected");
      }
      perIpServer.ConnectedCount.ShouldBe(1);

      first.Dispose();
      await TestPolling.UntilAsync(() => Task.FromResult(perIpServer.ConnectedCount == 0), TIMEOUT, "per-IP slot should free on disconnect");

      using var after = new ClientConnection("127.0.0.1", perIpPort);
      await after.ConnectAsync();
      await TestPolling.UntilAsync(() => Task.FromResult(perIpServer.ConnectedCount == 1), TIMEOUT, "per-IP slot should be reusable");
    }
  }

  [Fact]
  public async Task TestUnauthenticatedTimeoutDisconnectsIdleClient() {
    var time = new ManualTimeProvider(DateTimeOffset.UtcNow);
    await using var server = await TestServer.StartTempAsync(time);
    using var authenticated = await server.RegisterAsync("auth");
    using var unauthenticated = await server.ConnectAsync();

    time.Advance(GameServer.UnauthenticatedTimeout + TimeSpan.FromSeconds(1));

    await unauthenticated.ShouldBeDisconnectedAsync(TimeSpan.FromSeconds(5));
    authenticated.Connected.ShouldBeTrue();
    (await authenticated.GetLobbiesAsync()).Lobbies.ShouldBeEmpty();
  }

  [Fact]
  public async Task TestAuthorizationTurnChecksEliminationGameOverAndUnexpectedPacket() {
    await using var server = await TestServer.StartTempAsync();
    using var alice = await server.RegisterAsync("alice");
    using var bob = await server.RegisterAsync("bob");
    using var charlie = await server.RegisterAsync("charlie");
    using var outsider = await server.RegisterAsync("outsider");

    (await alice.RequestAsync<SetNameResponsePacket>(new SetNamePacket { Name = new string('a', 257) })).Ok.ShouldBeFalse();

    // Daily mode (timerMode = 1)
    var dailyId = await TestGames.StartGameAsync((uint)TurnTimerMode.Daily, alice, bob, charlie);
    (await outsider.EndTurnAsync(dailyId)).Result.ShouldBe(GameActionResult.NotInGame);
    (await alice.EndTurnAsync(dailyId + 9999)).Result.ShouldBe(GameActionResult.GameNotFound);

    var dailyState = await alice.GetStateAsync(dailyId);
    var byName = new Dictionary<string, TestClient> {
      [alice.Name] = alice,
      [bob.Name] = bob,
      [charlie.Name] = charlie
    };
    var currentName = dailyState.Players.Single(p => p.PlayerId == dailyState.CurrentPlayer).Name;
    var otherNames = dailyState.Players.Where(p => p.PlayerId != dailyState.CurrentPlayer).Select(p => p.Name).ToArray();
    var first = byName[currentName];
    var second = byName[otherNames[0]];
    var third = byName[otherNames[1]];

    // Stale expected turn in Daily mode (non-zero mismatch) -> InvalidParameters; 0 is accepted as omitted
    (await first.EndTurnAsync(dailyId, dailyState.Turn + 5)).Result.ShouldBe(GameActionResult.InvalidParameters);
    // Out-of-turn action -> NotYourTurn
    (await second.EndTurnAsync(dailyId)).Result.ShouldBe(GameActionResult.NotYourTurn);
    // Oversized TechId -> TechNotFound
    (await first.RequestAsync<ResearchTechResponsePacket>(
      new ResearchTechPacket { GameId = dailyId, TechId = new string('x', 129), ExpectedTurn = dailyState.Turn }))
      .Result.ShouldBe(GameActionResult.TechNotFound);

    // Eliminate third player via resign; eliminated player gets PlayerEliminated
    (await third.RequestAsync<MembershipResultPacket>(new ResignGamePacket { GameId = dailyId })).Result.ShouldBe(GameActionResult.Ok);
    (await third.EndTurnAsync(dailyId)).Result.ShouldBe(GameActionResult.PlayerEliminated);

    // Live mode (timerMode = 0) stale ExpectedTurn == 0 -> InvalidParameters
    var liveId = await TestGames.StartAnotherGameAsync((uint)TurnTimerMode.Live, alice, bob);
    (await alice.EndTurnAsync(liveId, 0)).Result.ShouldBe(GameActionResult.InvalidParameters);

    // Sending a server-only packet disconnects the sender without corrupting the game
    await outsider.SendAsync(new GameOverPacket { GameId = liveId, Winner = 1 });
    await outsider.ShouldBeDisconnectedAsync(TimeSpan.FromSeconds(5));
    (await alice.GetStateAsync(liveId)).Over.ShouldBeFalse();

    // Resign to end live game; post-game-over action returns GameOver
    (await bob.RequestAsync<MembershipResultPacket>(new ResignGamePacket { GameId = liveId })).Result.ShouldBe(GameActionResult.Ok);
    await alice.ExpectAsync<GameOverPacket>(p => p.GameId == liveId);
    (await alice.EndTurnAsync(liveId, 1)).Result.ShouldBe(GameActionResult.GameOver);

    // Per-account lobby creation cap
    using var creator = await server.RegisterAsync("creator");
    for (var i = 0; i < 10; i++)
      (await creator.CreateLobbyAsync()).Result.ShouldBe(LobbyActionResult.Ok);
    (await creator.CreateLobbyAsync()).Result.ShouldBe(LobbyActionResult.TooManyLobbies);
  }

  [Fact]
  public async Task TestGracefulStopIsIdempotentAndPreservesStateAcrossRestart() {
    using (var preStopped = new GameServer(TestServer.FreePort(), "127.0.0.1", ":memory:")) {
      preStopped.Stop();
      preStopped.Stop();
      await preStopped.RunAsync().WaitAsync(TIMEOUT);
    }

    using var db = new TempDatabase();
    string token;
    ulong lobbyId;
    await using (var server = await TestServer.StartAsync(db.Path)) {
      using var user = await server.RegisterAsync("persist");
      token = user.Token;
      var created = await user.CreateLobbyAsync();
      created.Result.ShouldBe(LobbyActionResult.Ok);
      lobbyId = created.LobbyId;
      await server.StopAsync();
      await server.StopAsync();
    }

    await using (var restarted = await TestServer.StartAsync(db.Path)) {
      using var resumed = await restarted.ResumeAsync(token);
      var lobbies = await resumed.GetLobbiesAsync();
      lobbies.Lobbies.ShouldContain(l => l.Id == lobbyId);
    }
  }
}
