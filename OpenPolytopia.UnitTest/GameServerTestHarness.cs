namespace OpenPolytopia;

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using Common;
using Common.Gameplay;
using Common.Network;
using Common.Network.Packets;
using Godot;
using Microsoft.Data.Sqlite;
using Server;
using Shouldly;

internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider {
  private long _utcTicks = start.UtcTicks;
  public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _utcTicks), TimeSpan.Zero);
  public void Advance(TimeSpan delta) => Interlocked.Add(ref _utcTicks, delta.Ticks);
  public long UnixMilliseconds => GetUtcNow().ToUnixTimeMilliseconds();
}

internal sealed record TestMatch(TestClient A, TestClient B, ulong Id) : IDisposable {
  public void Dispose() { A.Dispose(); B.Dispose(); }
}

internal sealed class TestServer : IAsyncDisposable {
  private readonly GameServer _server;
  private readonly Task _run;
  private readonly TempDatabase? _ownedDb;
  private readonly ConcurrentQueue<string> _forgotten = [];
  private bool _stopped;
  public int Port { get; }
  public string DatabasePath { get; }

  private TestServer(string databasePath, int port, TimeProvider? time, TempDatabase? ownedDb, string? house, Brain? brain) {
    (DatabasePath, Port, _ownedDb) = (databasePath, port, ownedDb);
    // Nobody is here to watch the bots play.
    _server = new GameServer(port, "127.0.0.1", databasePath, time) {
      BotPause = TimeSpan.Zero, OnForgotten = _forgotten.Enqueue, HousePassword = house, Brain = brain ?? BotBrain.ExecuteNextStep
    };
    _run = _server.RunAsync();
  }

  public static async Task<TestServer> StartAsync(string databasePath, TimeProvider? time = null, TempDatabase? ownedDb = null,
    string? house = null, Brain? brain = null) {
    PacketRegistrar.RegisterAllPackets();
    var server = new TestServer(databasePath, FreePort(), time, ownedDb, house, brain);
    await TestPolling.WaitForPortAsync(server.Port, TimeSpan.FromSeconds(10), "the server never started listening");
    return server;
  }

  /// <param name="time">The clock, for tests that can't wait.</param>
  /// <param name="house">The password of everybody, for a server where all are in the same room.</param>
  /// <param name="brain">Who thinks for the bots, if not they themselves.</param>
  public static Task<TestServer> StartTempAsync(TimeProvider? time = null, string? house = null, Brain? brain = null) {
    var db = new TempDatabase();
    return StartAsync(db.Path, time, db, house, brain);
  }
  public Task<TestClient> ConnectAsync() => TestClient.ConnectAsync(this);
  public async Task<TestClient> RegisterAsync(string prefix, bool unique = true) {
    var client = await ConnectAsync();
    (await client.RegisterAsync(unique ? TestGames.UniqueName(prefix) : prefix)).Ok.ShouldBeTrue();
    return client;
  }
  public async Task<TestClient> ResumeAsync(string token) {
    var client = await ConnectAsync();
    (await client.ResumeAsync(token)).Ok.ShouldBeTrue();
    return client;
  }
  public async Task<TestMatch> StartMatchAsync(string p1 = "alice", string p2 = "bob", uint timerMode = 1) {
    var a = await RegisterAsync(p1);
    var b = await RegisterAsync(p2);
    return new(a, b, await TestGames.StartGameAsync(timerMode, a, b));
  }
  public async Task StopAsync() {
    if (_stopped) return;
    _stopped = true;
    _server.Stop();
    await _run.WaitAsync(TimeSpan.FromSeconds(15));
    _forgotten.Distinct().ShouldBeEmpty("these have changed without being taken from their rows, and were not saved");
  }
  public async ValueTask DisposeAsync() {
    await StopAsync();
    _server.Dispose();
    _ownedDb?.Dispose();
  }
  internal static int FreePort() {
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    return ((IPEndPoint)listener.LocalEndpoint).Port;
  }
}

internal sealed class TestClient : IDisposable {
  private static readonly TimeSpan DEFAULT_TIMEOUT = TimeSpan.FromSeconds(20);
  private readonly ClientConnection _connection;
  private readonly List<IPacket> _buffered = [];
  public uint AccountId { get; private set; }
  public string Token { get; private set; } = "";
  public string Name { get; private set; } = "";
  public bool Connected => _connection.Connected;

  private TestClient(ClientConnection connection) => _connection = connection;

  public static async Task<TestClient> ConnectAsync(TestServer server) {
    PacketRegistrar.RegisterAllPackets();
    var connection = new ClientConnection("127.0.0.1", server.Port);
    await connection.ConnectAsync();
    var client = new TestClient(connection);
    (await client.RequestAsync<HandshakeResponsePacket>(new HandshakePacket { Version = NetworkConstants.VERSION })).Ok.ShouldBeTrue();
    return client;
  }

  public Task SendAsync(IPacket packet) => _connection.SendPacketAsync(packet);
  public async Task<T> RequestAsync<T>(IPacket packet, Func<T, bool>? predicate = null, TimeSpan? timeout = null) where T : IPacket {
    await SendAsync(packet);
    return await ExpectAsync(predicate, timeout);
  }
  public Task<AuthenticationPacket> RegisterAsync(string username, string password = TestGames.PASSWORD) =>
    AuthAsync(new RegisterAccountPacket { Username = username, Password = password });
  public Task<AuthenticationPacket> LoginAsync(string username, string password = TestGames.PASSWORD) =>
    AuthAsync(new LoginPacket { Username = username, Password = password });
  public Task<AuthenticationPacket> ResumeAsync(string token) => AuthAsync(new ResumeSessionPacket { Token = token });
  private async Task<AuthenticationPacket> AuthAsync(IPacket request) {
    var response = await RequestAsync<AuthenticationPacket>(request, timeout: TimeSpan.FromSeconds(30));
    if (response.Ok) (AccountId, Token, Name) = (response.PlayerId, response.Token, response.Name);
    return response;
  }
  public async Task<T> ExpectAsync<T>(Func<T, bool>? predicate = null, TimeSpan? timeout = null) where T : IPacket =>
    await TryReceiveAsync(predicate, timeout ?? DEFAULT_TIMEOUT)
    ?? throw new Xunit.Sdk.XunitException($"no matching {typeof(T).Name} arrived within {timeout ?? DEFAULT_TIMEOUT}");
  public Task<T?> TryReceiveAsync<T>(Func<T, bool>? predicate, TimeSpan timeout) where T : IPacket =>
    TestPolling.PollAsync(() => {
      while (_connection.IncomingPackets.TryDequeue(out var packet)) _buffered.Add(packet);
      var i = _buffered.FindIndex(p => p is T m && (predicate == null || predicate(m)));
      if (i < 0) return default;
      var match = (T)_buffered[i];
      _buffered.RemoveAt(i);
      return match;
    }, timeout);
  public Task ShouldBeDisconnectedAsync(TimeSpan? timeout = null) =>
    TestPolling.UntilAsync(() => Task.FromResult(!Connected), timeout ?? DEFAULT_TIMEOUT, "the server never closed the connection");
  public void Dispose() => _connection.Dispose();
}

internal static class TestPolling {
  private static readonly TimeSpan INTERVAL = TimeSpan.FromMilliseconds(10);

  public static async Task<T?> PollAsync<T>(Func<T?> probe, TimeSpan timeout) {
    for (var deadline = DateTime.UtcNow + timeout; ; await Task.Delay(INTERVAL)) {
      var result = probe();
      if (!EqualityComparer<T?>.Default.Equals(result, default)) return result;
      if (DateTime.UtcNow >= deadline) return default;
    }
  }

  public static async Task UntilAsync(Func<Task<bool>> condition, TimeSpan timeout, string message) {
    for (var deadline = DateTime.UtcNow + timeout; !await condition(); await Task.Delay(INTERVAL))
      if (DateTime.UtcNow >= deadline) throw new Xunit.Sdk.XunitException($"{message} (waited {timeout})");
  }

  public static Task WaitForPortAsync(int port, TimeSpan timeout, string message) =>
    UntilAsync(async () => {
      try { using var probe = new TcpClient(); await probe.ConnectAsync(IPAddress.Loopback, port); return true; }
      catch (SocketException) { return false; }
    }, timeout, message);
}

internal sealed class TempDatabase : IDisposable {
  private readonly string _dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"openpolytopia-it-{Guid.NewGuid():N}");
  public string Path { get; }

  public TempDatabase() {
    Directory.CreateDirectory(_dir);
    Path = System.IO.Path.Combine(_dir, "server.db");
  }

  public void ExecSql(string sql) {
    using var conn = new SqliteConnection($"Data Source={Path};Pooling=False");
    conn.Open();
    using var cmd = conn.CreateCommand();
    cmd.CommandText = sql;
    cmd.ExecuteNonQuery();
  }

  public long Count(string table) {
    using var conn = new SqliteConnection($"Data Source={Path};Pooling=False");
    conn.Open();
    using var cmd = conn.CreateCommand();
    cmd.CommandText = $"SELECT COUNT(*) FROM {table}";
    return (long)cmd.ExecuteScalar()!;
  }

  /// <summary>Lobbies and matches as they were before schema 5: all in one row.</summary>
  public void PutEverythingInOneRow() => ExecSql("""
    UPDATE server_state SET state = json_set(state,
      '$.Lobbies', json((SELECT json_group_array(json(state)) FROM lobbies)),
      '$.Games', json((SELECT json_group_array(json(state)) FROM games)));
    DROP TABLE lobbies;
    DROP TABLE games;
    DROP TABLE daily_results;
    DROP TABLE medals;
    PRAGMA user_version = 4;
    """);

  /// <summary>Puts another board under a match that was saved.</summary>
  public void ReplaceGame(ulong gameId, GameSnapshot snapshot) {
    var json = new JsonSerializerOptions { IncludeFields = true };
    using var store = new ServerStore(Path);
    var match = JsonNode.Parse(store.LoadState().Games[gameId])!;
    match["Game"] = JsonSerializer.SerializeToNode(snapshot, json);
    store.SaveState(new() { Games = { [gameId] = match.ToJsonString(json) } });
  }

  public void Dispose() {
    try { Directory.Delete(_dir, true); }
    catch (IOException) { }
  }
}

internal static class TestGames {
  public const uint WORLD_SIZE = 11;
  public const string PASSWORD = "correct horse battery";
  private static readonly TimeSpan START_TIMEOUT = TimeSpan.FromSeconds(60);
  private static int _counter;

  public static string UniqueName(string prefix) => $"{prefix}_{Interlocked.Increment(ref _counter)}";
  public static Task<ulong> StartGameAsync(TestClient host, TestClient guest, uint timerMode = 1) =>
    StartGameAsync(timerMode, host, guest);

  public static async Task<ulong> StartGameAsync(uint timerMode, params TestClient[] players) {
    var id = await SitAndStartAsync(timerMode, players);
    foreach (var p in players) await p.ExpectAsync<GameStatePacket>(pkt => pkt.GameId == id, START_TIMEOUT);
    return id;
  }

  /// <summary>For people who are in the middle of another match: they stay there until they open this one themselves.</summary>
  public static async Task<ulong> StartAnotherGameAsync(uint timerMode, params TestClient[] players) {
    var id = await SitAndStartAsync(timerMode, players);
    foreach (var p in players) (await p.GetStateAsync(id)).Result.ShouldBe(GameActionResult.NotInGame, "Nobody is taken away from a match");
    foreach (var p in players) await p.JoinGameAsync(id);
    return id;
  }

  private static async Task<ulong> SitAndStartAsync(uint timerMode, TestClient[] players) {
    var created = await players[0].CreateLobbyAsync((uint)players.Length, timerMode);
    created.Result.ShouldBe(LobbyActionResult.Ok);
    foreach (var g in players[1..])
      (await g.RequestAsync<JoinLobbyResponsePacket>(new JoinLobbyPacket { LobbyId = created.LobbyId, Tribe = 0 })).Result.ShouldBe(LobbyActionResult.Ok);
    foreach (var p in players)
      (await p.RequestAsync<SetReadyResponsePacket>(new SetReadyPacket { LobbyId = created.LobbyId, Ready = true })).Result.ShouldBe(LobbyActionResult.Ok);
    foreach (var p in players) await p.ExpectAsync<GameStartedPacket>(pkt => pkt.LobbyId == created.LobbyId, START_TIMEOUT);
    return created.LobbyId;
  }

  public static Task<CreateLobbyResponsePacket> CreateLobbyAsync(this TestClient c, uint maxPlayers = 2, uint timerMode = 1) =>
    c.RequestAsync<CreateLobbyResponsePacket>(new CreateLobbyPacket { MaxPlayers = maxPlayers, WorldSize = WORLD_SIZE, Tribe = 0, TimerMode = timerMode });
  public static Task<GameStatePacket> GetStateAsync(this TestClient c, ulong gameId) =>
    c.RequestAsync<GameStatePacket>(new GetGameStatePacket { GameId = gameId }, p => p.GameId == gameId);
  public static Task<GameStatePacket> JoinGameAsync(this TestClient c, ulong gameId, bool expectOk = true) =>
    c.RequestAsync<GameStatePacket>(new JoinGamePacket { GameId = gameId }, expectOk ? p => p.Result == GameActionResult.Ok : null);
  public static Task<EndTurnResponsePacket> EndTurnAsync(this TestClient c, ulong gameId, uint expectedTurn = 0) =>
    c.RequestAsync<EndTurnResponsePacket>(new EndTurnPacket { GameId = gameId, ExpectedTurn = expectedTurn });
  public static Task<GetLobbiesResponsePacket> GetLobbiesAsync(this TestClient c) =>
    c.RequestAsync<GetLobbiesResponsePacket>(new GetLobbiesPacket());
  public static Task<MyGamesPacket> GetMyGamesAsync(this TestClient c) =>
    c.RequestAsync<MyGamesPacket>(new GetMyGamesPacket());
  public static List<Vector2I> TroopsOf(this GameStatePacket s, uint playerId) =>
    Enumerable.Range(0, s.Troops.Length)
      .Where(i => { var t = new TroopData { Raw = s.Troops[i] }; return t.IsValid() && t.Player == playerId; })
      .Select(i => new Vector2I(i % (int)s.WorldSize, i / (int)s.WorldSize)).ToList();
  public static TroopData TroopAt(this GameStatePacket state, Vector2I pos) =>
    new() { Raw = state.Troops[(pos.Y * (int)state.WorldSize) + pos.X] };
}
