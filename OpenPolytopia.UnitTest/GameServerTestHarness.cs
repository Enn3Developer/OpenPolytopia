namespace OpenPolytopia;

using System.Collections.Concurrent;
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

/// <summary>A server with a database of its own, on a port that nobody else has.</summary>
internal sealed class TestServer : IAsyncDisposable {
  /// <summary>What passwords are worth in tests.</summary>
  public const int PASSWORD_ROUNDS = 100;
  /// <summary>Nobody has a second to wait until somebody goes around the tables.</summary>
  private static readonly TimeSpan _round = TimeSpan.FromMilliseconds(20);
  private readonly Func<GameServer> _build;
  private readonly TempDatabase? _ownedDb;
  private readonly ConcurrentQueue<string> _forgotten = [];
  private Task _run = Task.CompletedTask;
  private bool _stopped;
  /// <summary>The server itself, for whoever has to look inside.</summary>
  public GameServer Inside { get; private set; }
  public int Port { get; private set; }
  public string DatabasePath { get; }

  private TestServer(string databasePath, TimeProvider? time, TempDatabase? ownedDb, string? house, Brain? brain, TimeSpan? round) {
    (DatabasePath, _ownedDb) = (databasePath, ownedDb);
    // Nobody is here to watch the bots play.
    _build = () => new GameServer(0, "127.0.0.1", databasePath, time) {
      BotPause = TimeSpan.Zero, RoundInterval = round ?? _round, PasswordRounds = PASSWORD_ROUNDS, OnForgotten = _forgotten.Enqueue,
      HousePassword = house, Brain = brain ?? BotBrain.ExecuteNextStep
    };
    Inside = _build();
  }

  /// <param name="databasePath">Where it writes down everything.</param>
  /// <param name="time">The clock, for tests that can't wait.</param>
  /// <param name="ownedDb">The database, if it goes away together with the server.</param>
  /// <param name="house">The password of everybody, for a server where all are in the same room.</param>
  /// <param name="brain">Who thinks for the bots, if not they themselves.</param>
  /// <param name="round">How often somebody goes around the tables by themselves, for tests where that would be in the way.</param>
  public static async Task<TestServer> StartAsync(string databasePath, TimeProvider? time = null, TempDatabase? ownedDb = null,
    string? house = null, Brain? brain = null, TimeSpan? round = null) {
    var server = new TestServer(databasePath, time, ownedDb, house, brain, round);
    await server.OpenAsync();
    return server;
  }

  /// <inheritdoc cref="StartAsync"/>
  public static Task<TestServer> StartTempAsync(TimeProvider? time = null, string? house = null, Brain? brain = null,
    TimeSpan? round = null) {
    var db = new TempDatabase();
    return StartAsync(db.Path, time, db, house, brain, round);
  }

  private async Task OpenAsync() {
    _run = Inside.RunAsync();
    Port = await Inside.Listening.WaitAsync(TimeSpan.FromSeconds(30));
  }

  /// <summary>
  /// The server goes away and comes back somewhere else, and only knows what it has written down. Everybody has to come back by themselves,
  /// see <see cref="TestClient.ComeBackAsync"/>.
  /// </summary>
  /// <param name="meanwhile">What somebody does to its papers in the meantime.</param>
  public async Task RestartAsync(Action? meanwhile = null) {
    await StopAsync();
    Inside.Dispose();
    meanwhile?.Invoke();
    (Inside, _stopped) = (_build(), false);
    await OpenAsync();
  }

  /// <summary>
  /// Puts a board that a test has laid out by hand under the match of two people. The server has to go away for that, and both of them are
  /// back when this is done.
  /// </summary>
  public async Task PutBoardAsync(TestMatch match, Game board) {
    await RestartAsync(() => TempDatabase.ReplaceGame(DatabasePath, match.Id, board.ToSnapshot()));
    await match.A.ComeBackAsync();
    await match.B.ComeBackAsync();
  }

  /// <summary>Somebody goes around the tables once more, and has seen all of them when this is done.</summary>
  public Task LookAroundAsync() => Inside.LookAroundAsync();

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
    Inside.Stop();
    await _run.WaitAsync(TimeSpan.FromSeconds(30));
    _forgotten.Distinct().ShouldBeEmpty("these have changed without being taken from their rows, and were not saved");
  }
  public async ValueTask DisposeAsync() {
    await StopAsync();
    Inside.Dispose();
    _ownedDb?.Dispose();
  }
}

internal sealed class TestClient : IDisposable {
  private static readonly TimeSpan DEFAULT_TIMEOUT = TimeSpan.FromSeconds(20);
  private readonly List<IPacket> _buffered = [];
  private ClientConnection _connection;
  private uint _stamp;
  public TestServer Server { get; }
  public uint AccountId { get; private set; }
  public string Token { get; private set; } = "";
  public string Name { get; private set; } = "";
  public bool Connected => _connection.Connected;

  private TestClient(TestServer server, int port) => (Server, _connection) = (server, new ClientConnection("127.0.0.1", port));

  public static async Task<TestClient> ConnectAsync(TestServer server) {
    var client = new TestClient(server, server.Port);
    await client.GreetAsync();
    return client;
  }

  /// <summary>Somebody at a server that a test has set up in its own way.</summary>
  public static async Task<TestClient> ConnectAsync(int port) {
    var client = new TestClient(null!, port);
    await client.GreetAsync();
    return client;
  }

  private async Task GreetAsync() {
    await _connection.ConnectAsync();
    (await RequestAsync<HandshakeResponsePacket>(new HandshakePacket { Version = NetworkConstants.VERSION })).Ok.ShouldBeTrue();
  }

  /// <summary>The same person on another line, wherever the server is now. What nobody has listened to before is forgotten.</summary>
  public async Task ComeBackAsync() {
    _connection.Dispose();
    _buffered.Clear();
    _connection = new ClientConnection("127.0.0.1", Server.Port);
    await GreetAsync();
    (await ResumeAsync(Token)).Ok.ShouldBeTrue();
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
    TestPolling.PollAsync(() => Take(predicate), timeout);

  /// <summary>Takes the first packet of a kind out of the ones that have arrived.</summary>
  public T? Take<T>(Func<T, bool>? predicate = null) where T : IPacket {
    while (_connection.IncomingPackets.TryDequeue(out var packet)) _buffered.Add(packet);
    var i = _buffered.FindIndex(p => p is T m && (predicate == null || predicate(m)));
    if (i < 0) return default;
    var match = (T)_buffered[i];
    _buffered.RemoveAt(i);
    return match;
  }

  /// <summary>
  /// Comes back when everything that has happened until now has arrived here: the server answers a pulse after all the rest. What
  /// they have sent themselves has been dealt with, too.
  /// </summary>
  /// <param name="gameId">The match where it happened; 0 if it wasn't at a table.</param>
  public async Task CatchUpAsync(ulong gameId = 0) {
    var stamp = ++_stamp;
    await RequestAsync<PulseResponsePacket>(new PulsePacket { Stamp = stamp, GameId = gameId }, p => p.Stamp == stamp);
  }

  /// <summary>
  /// Makes sure that nobody has told them something, without waiting for it. If somebody else has only sent something, they have to
  /// <see cref="CatchUpAsync"/> first.
  /// </summary>
  /// <param name="gameId">The match where it would have happened; 0 if it wasn't at a table.</param>
  /// <param name="predicate">What it would look like.</param>
  /// <param name="because">Why not.</param>
  public async Task ShouldNotHearAsync<T>(ulong gameId = 0, Func<T, bool>? predicate = null, string? because = null)
    where T : class, IPacket {
    await CatchUpAsync(gameId);
    Take(predicate).ShouldBeNull(because);
  }
  public Task ShouldBeDisconnectedAsync(TimeSpan? timeout = null) =>
    TestPolling.UntilAsync(() => Task.FromResult(!Connected), timeout ?? DEFAULT_TIMEOUT, "the server never closed the connection");
  public void Dispose() => _connection.Dispose();
}

internal static class TestPolling {
  private static readonly TimeSpan INTERVAL = TimeSpan.FromMilliseconds(2);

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

  /// <summary>Matches as they were before schema 9: written out in full, and everything that has happened in them, too.</summary>
  public void UnfoldMatches() {
    using var conn = new SqliteConnection($"Data Source={Path};Pooling=False");
    void Do(string sql, params (string Name, object Value)[] args) {
      using var command = conn.CreateCommand();
      command.CommandText = sql;
      foreach (var (name, value) in args) command.Parameters.AddWithValue(name, value);
      command.ExecuteNonQuery();
    }
    var games = new Dictionary<ulong, string>();
    using (var store = Open()) {
      foreach (var (id, row) in store.LoadState().Games) {
        var match = JsonNode.Parse(row)!;
        match["Recording"] = JsonValue.Create(ReplayRecorder.Resume(store.State.LoadRecording(id)).ToArray());
        games[id] = match.ToJsonString();
      }
    }
    conn.Open();
    Do("""
      DROP INDEX player_stats_1v1;
      DROP INDEX player_stats_ffa;
      DROP INDEX player_stats_team;
      DROP TABLE recordings;
      DROP TABLE games;
      CREATE TABLE games (id INTEGER PRIMARY KEY, state TEXT NOT NULL) STRICT;
      CREATE TABLE completed_games (id TEXT PRIMARY KEY, state TEXT NOT NULL) STRICT;
      CREATE TABLE completed_game_members (
        game_id TEXT NOT NULL REFERENCES completed_games(id), account_id INTEGER NOT NULL, PRIMARY KEY(account_id, game_id)
      ) STRICT;
      """);
    foreach (var (id, row) in games) Do("INSERT INTO games VALUES ($id, $s);", ("$id", id), ("$s", row));
    foreach (var (id, folded) in Finished(conn)) Do("INSERT INTO completed_games VALUES ($id, $s);", ("$id", id), ("$s", StateRows.Unfold(folded)));
    Do("""
      INSERT INTO completed_game_members (game_id, account_id) SELECT game_id, account_id FROM finished_game_members;
      DROP TABLE finished_game_members;
      DROP TABLE finished_games;
      PRAGMA user_version = 8;
      """);
  }

  /// <summary>Lobbies and matches as they were before schema 5: all in one row.</summary>
  public void PutEverythingInOneRow() {
    UnfoldMatches();
    ExecSql("""
      UPDATE server_state SET state = json_set(state,
        '$.Lobbies', json((SELECT json_group_array(json(state)) FROM lobbies)),
        '$.Games', json((SELECT json_group_array(json(state)) FROM games)));
      DROP TABLE lobbies;
      DROP TABLE games;
      DROP TABLE daily_results;
      DROP TABLE medals;
      PRAGMA user_version = 4;
      """);
  }

  private static List<(string Id, byte[] Folded)> Finished(SqliteConnection conn) {
    using var command = conn.CreateCommand();
    command.CommandText = "SELECT id, state FROM finished_games;";
    using var reader = command.ExecuteReader();
    var all = new List<(string, byte[])>();
    while (reader.Read()) all.Add((reader.GetString(0), reader.GetFieldValue<byte[]>(1)));
    return all;
  }

  /// <summary>Opens it like a server does.</summary>
  public ServerStore Open(TimeProvider? time = null) => new(Path, time) { Accounts = { PasswordRounds = TestServer.PASSWORD_ROUNDS } };

  /// <summary>Somebody has written something else into the row of a match.</summary>
  public void ChangeMatch(ulong id, Action<JsonNode> change) => ChangeMatch(Path, id, change);

  private static void ChangeMatch(string path, ulong id, Action<JsonNode> change) {
    using var store = new ServerStore(path);
    var match = JsonNode.Parse(store.State.LoadMatch(id).ShouldNotBeNull())!;
    change(match);
    store.SaveState(new() { Games = { [id] = match.ToJsonString(_json) } });
  }

  private static readonly JsonSerializerOptions _json = new() { IncludeFields = true };

  /// <summary>Puts another board under a match that was saved.</summary>
  public void ReplaceGame(ulong gameId, GameSnapshot snapshot) => ReplaceGame(Path, gameId, snapshot);

  /// <inheritdoc cref="ReplaceGame(ulong, GameSnapshot)"/>
  public static void ReplaceGame(string path, ulong gameId, GameSnapshot snapshot) =>
    ChangeMatch(path, gameId, match => match["Game"] = JsonSerializer.SerializeToNode(snapshot, _json));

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

  public static Task<ulong> StartGameAsync(uint timerMode, params TestClient[] players) =>
    StartMatchAsync(players, new CreateLobbyPacket { TimerMode = timerMode });

  /// <summary>Some people agree on a match, sit down and begin.</summary>
  /// <param name="players">Who they are; the first one sets the table.</param>
  /// <param name="rules">
  /// What the first one wants. How many they are is filled in, and how large the world is if nobody says anything.
  /// </param>
  /// <param name="tribes">What everybody plays, if it isn't Imperius.</param>
  /// <param name="teams">Whose side everybody is on, if there are any.</param>
  public static async Task<ulong> StartMatchAsync(TestClient[] players, CreateLobbyPacket rules, TribeType[]? tribes = null,
    byte[]? teams = null) {
    var id = await SitAndStartAsync(players, rules, tribes, teams);
    foreach (var p in players) await p.ExpectAsync<GameStatePacket>(pkt => pkt.GameId == id, START_TIMEOUT);
    return id;
  }

  /// <summary>For people who are in the middle of another match: they stay there until they open this one themselves.</summary>
  public static async Task<ulong> StartAnotherGameAsync(uint timerMode, params TestClient[] players) {
    var id = await SitAndStartAsync(players, new CreateLobbyPacket { TimerMode = timerMode });
    foreach (var p in players) (await p.GetStateAsync(id)).Result.ShouldBe(GameActionResult.NotInGame, "Nobody is taken away from a match");
    foreach (var p in players) await p.JoinGameAsync(id);
    return id;
  }

  private static async Task<ulong> SitAndStartAsync(TestClient[] players, CreateLobbyPacket rules, TribeType[]? tribes = null,
    byte[]? teams = null) {
    (rules.MaxPlayers, rules.Tribe, rules.TeamId) = ((uint)players.Length, (uint)(tribes?[0] ?? 0), teams?[0] ?? 0);
    if (rules.WorldSize == 0) rules.WorldSize = WORLD_SIZE;
    var created = await players[0].RequestAsync<CreateLobbyResponsePacket>(rules);
    created.Result.ShouldBe(LobbyActionResult.Ok);
    var id = created.LobbyId;
    for (var i = 1; i < players.Length; i++) {
      var seat = new JoinLobbyPacket { LobbyId = id, Tribe = (uint)(tribes?[i] ?? 0), TeamId = teams?[i] ?? 0 };
      (await players[i].RequestAsync<JoinLobbyResponsePacket>(seat)).Result.ShouldBe(LobbyActionResult.Ok);
    }
    var ready = new SetReadyPacket { LobbyId = id, Ready = true };
    foreach (var p in players) (await p.RequestAsync<SetReadyResponsePacket>(ready)).Result.ShouldBe(LobbyActionResult.Ok);
    await players[0].Server.LookAroundAsync();
    foreach (var p in players) await p.ExpectAsync<GameStartedPacket>(pkt => pkt.LobbyId == id, START_TIMEOUT);
    return id;
  }

  /// <summary>Everybody ends their turn once, and hears about all the others. Returns the turn that has begun then.</summary>
  public static async Task<uint> NextRoundAsync(ulong gameId, uint turn, params TestClient[] players) {
    for (var i = 1; i <= players.Length; i++) {
      (await players[i - 1].EndTurnAsync(gameId, turn)).Result.ShouldBe(GameActionResult.Ok);
      var next = i < players.Length ? (turn, (uint)i + 1) : (turn + 1, 1u);
      foreach (var listener in players)
        await listener.ExpectAsync<TurnStartedPacket>(p => p.GameId == gameId && (p.Turn, p.PlayerId) == next);
    }
    return turn + 1;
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
