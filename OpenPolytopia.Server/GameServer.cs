namespace OpenPolytopia.Server;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Network;
using OpenPolytopia.Common.Network.Packets;

/// <summary>
/// Everything behind the door of a <see cref="ServerConnection"/>: who is there, the tables where they agree on a match, and the matches.
/// This part is about what comes in and what goes out.
/// </summary>
public sealed partial class GameServer : IDisposable {
  public static readonly TimeSpan UnauthenticatedTimeout = TimeSpan.FromSeconds(30);
  /// <summary>What costs more than an order at a table: whatever everybody has to wait for, and what all the others get to hear.</summary>
  private const int PRICE_OF_THE_ROOM = 5, PRICE_OF_POINTING = 10, PRICE_OF_TALKING = 20;

  private readonly int _port;
  private readonly string? _bindAddress;
  private readonly TimeProvider _timeProvider;
  private readonly TimeSpan _unauthenticatedTimeout;
  private readonly X509Certificate2? _certificate;
  private volatile ServerConnection _server = null!;
  private readonly PacketDispatcher<NetworkConnection> _dispatcher = new();
  /// <summary>Which match a packet is about, for those that aren't about anything else.</summary>
  private readonly Dictionary<Type, Func<IPacket, ulong?>> _tableOf = [];

  private readonly GameData _gameData = GameData.Current;
  private readonly LobbyManager _lobbyManager;
  private readonly GameManager _gameManager = new();
  private readonly Guests _guests = new();
  private readonly ConcurrentDictionary<uint, Manners> _manners = new();
  private readonly BotRunner _bots;

  private readonly CancellationTokenSource _cts = new();
  private readonly TaskCompletionSource<int> _listening = new(TaskCreationOptions.RunContinuationsAsynchronously);
  /// <summary>How many things are going on that have to come to an end before the server can.</summary>
  private int _busy;
  private int _stopped;

  /// <summary>Time between two moves of a bot that somebody can see.</summary>
  public TimeSpan BotPause { get; init; } = TimeSpan.FromMilliseconds(650);
  /// <summary>How often somebody goes around and looks after the tables, see <see cref="LookAroundAsync"/>.</summary>
  public TimeSpan RoundInterval { get; init; } = TimeSpan.FromSeconds(1);
  /// <inheritdoc cref="Accounts.PasswordRounds"/>
  internal int PasswordRounds { init => _store.Accounts.PasswordRounds = value; }
  /// <summary>Who thinks for the bots. Tests put somebody else in here.</summary>
  internal Brain Brain { get; init; } = BotBrain.ExecuteNextStep;

  public GameServer(int port, string? bindAddress = null, string? databasePath = null, TimeProvider? timeProvider = null,
    TimeSpan? unauthenticatedTimeout = null) {
    if (unauthenticatedTimeout is { } timeout && timeout <= TimeSpan.Zero)
      throw new ArgumentOutOfRangeException(nameof(unauthenticatedTimeout), "Timeout must be positive");
    _port = port;
    _bindAddress = bindAddress;
    _timeProvider = timeProvider ?? TimeProvider.System;
    _unauthenticatedTimeout = unauthenticatedTimeout ?? UnauthenticatedTimeout;
    _certificate = ServerTls.LoadAndValidate(bindAddress);
    _store = new(databasePath ?? Environment.GetEnvironmentVariable("OPENPOLYTOPIA_DATABASE") ?? "openpolytopia.db");
    _lobbyManager = new() {
      IsOnline = account => IsAtHome || _guests.IsHere(account),
      IsAtHome = () => IsAtHome,
      IsNameTaken = name => _gameManager.Sessions.Any(match => match.Name == name)
    };
    _bots = new BotRunner(this);
  }

  /// <summary>The port, as soon as there is somebody at the door.</summary>
  public Task<int> Listening => _listening.Task;
  internal bool IsStopping => _cts.IsCancellationRequested;
  internal DateTimeOffset Now => _timeProvider.GetUtcNow();

  public async Task RunAsync() {
    try { await ServeAsync(); }
    catch (Exception e) when (_listening.TrySetException(e)) { throw; }
    finally { _listening.TrySetCanceled(); }
  }

  private async Task ServeAsync() {
    if (IsStopping) return;
    _server = new ServerConnection(_port, _bindAddress, _certificate);
    RestoreState();
    await WriteBackAsync();
    if (IsStopping) return;
    RegisterHandlers();
    _server.OnPacketReceived += ManagePacketAsync;
    _server.OnClientDisconnected += c => _ = SeeOffAsync(c);
    foreach (var match in _gameManager.Sessions) _bots.Wake(match);
    var rounds = GoAroundAsync(_cts.Token);
    try {
      var serving = _server.RunAsync();
      Console.WriteLine($"Server listening on {_bindAddress ?? "*"}:{_server.Port}");
      _listening.TrySetResult(_server.Port);
      await serving;
    }
    finally {
      _cts.Cancel();
      await rounds;
      while (Volatile.Read(ref _busy) != 0) await Task.Delay(10);
      await _room.EnterAloneAsync();
      _room.LeaveAlone();
    }
  }

  public void Stop() {
    if (Interlocked.Exchange(ref _stopped, 1) == 1) return;
    _cts.Cancel();
    _server?.Stop();
  }

  public void Dispose() {
    Stop();
    _cts.Dispose();
    _server?.Dispose();
    _certificate?.Dispose();
    _store.Dispose();
    _room.Dispose();
  }

  /// <summary>Does something that has to come to an end before the server can.</summary>
  internal async Task BusyAsync(Func<Task> action) {
    Interlocked.Increment(ref _busy);
    try { await action(); }
    finally { Interlocked.Decrement(ref _busy); }
  }

  /// <summary>Waits, unless the server stops in the meantime.</summary>
  internal Task WaitAsync(TimeSpan time) => Task.Delay(time, _cts.Token);

  // What comes in ----------------------------------------------------------------------------------------------------

  private void RegisterHandlers() {
    RegisterAccountHandlers();
    RegisterTableHandlers();
    RegisterMatchHandlers();
    RegisterTalkHandlers();
    RegisterCouchHandlers();
    RegisterDailyHandlers();
    RegisterRecordHandlers();
  }

  /// <summary>Somebody wants something at a table. Everybody else can go on in the meantime, as long as they sit at another one.</summary>
  /// <param name="table">Which match it's about; null if it's about something else after all.</param>
  /// <param name="handler">What to do.</param>
  private void AtTable<T>(Func<T, ulong?> table, Action<NetworkConnection, T> handler) where T : IPacket {
    _tableOf[typeof(T)] = packet => table((T)packet);
    _dispatcher.Register(handler);
  }

  /// <summary>Somebody only wants to look something up in the books.</summary>
  private void InTheCorner<T>(Action<NetworkConnection, T> handler) where T : IPacket => AtTable(_ => READING_CORNER, handler);

  private Task ManagePacketAsync(NetworkConnection connection, IPacket packet) => IsStopping ? Task.CompletedTask : BusyAsync(async () => {
    var what = packet.GetType().Name;
    try {
      var table = _tableOf.GetValueOrDefault(packet.GetType())?.Invoke(packet);
      var wait = MannersOf(connection).Pay(PriceOf(packet, table), Stopwatch.GetElapsedTime(0));
      if (wait > TimeSpan.Zero) await WaitAsync(wait);
      if (IsIntroduction(packet) && _server.IsHandshakeDone(connection.Id)) {
        // Working out a password takes a while, and nobody has to wait for that.
        var (result, isRetryable) = await CheckCredentialsAsync(connection, packet);
        await WithStateAsync(what, () => LetIn(connection, result, isRetryable));
      }
      else if (table is { } id) await AtTableAsync(id, what, () => DispatchPacketAsync(connection, packet));
      else await WithStateAsync(what, () => DispatchPacketAsync(connection, packet));
    }
    catch (OperationCanceledException) when (IsStopping) { }
    catch (Exception e) {
      Console.Error.WriteLine($"Error while managing {what} from client {connection.Id}: {e}");
      connection.Close();
    }
  });

  /// <summary>Whether somebody is saying who they are. Without that nobody gets any further.</summary>
  private static bool IsIntroduction(IPacket packet) => packet is RegisterAccountPacket or LoginPacket or ResumeSessionPacket;

  private static int PriceOf(IPacket packet, ulong? table) => packet switch {
    ChatMessagePacket => PRICE_OF_TALKING,
    MapPingPacket => PRICE_OF_POINTING,
    _ => table == null ? PRICE_OF_THE_ROOM : 1
  };

  private async Task DispatchPacketAsync(NetworkConnection connection, IPacket packet) {
    if (packet is HandshakePacket handshake) {
      var ok = handshake.Version == NetworkConstants.VERSION;
      if (ok) {
        _server.CompleteHandshake(connection.Id);
        _guests.Arrive(connection.Id, Now);
      }
      SendTo(connection.Id, new HandshakeResponsePacket { Ok = ok, PlayerId = 0 });
      if (!ok) Kick(connection.Id);
    }
    else if (!_server.IsHandshakeDone(connection.Id)) connection.Close();
    else if (packet is not PulsePacket && !_guests[connection.Id].IsKnown) Kick(connection.Id);
    else if (!await _dispatcher.DispatchAsync(connection, packet)) {
      Console.Error.WriteLine($"Unhandled {packet.GetType().Name} from client {connection.Id}; closing connection");
      ShowOut(connection.Id);
    }
  }

  private Manners MannersOf(NetworkConnection connection) => _manners.GetOrAdd(connection.Id, _ => new());
  private uint AccountOf(NetworkConnection connection) => _guests[connection.Id].Account;

  // What goes out, as soon as everything is written down -------------------------------------------------------------

  private void ShowOut(uint connection) => Deed.Outbox.Add(() => _server.CloseConnection(connection));
  private void Kick(uint connection) => Deed.Outbox.Add(() => _server.Kick(connection));
  private void Broadcast(IPacket packet) => BroadcastTo(_guests.ConnectionsOf(), packet);
  private void SendTo(uint connection, IPacket packet) => BroadcastTo([connection], packet);
  private void SendFrame(uint connection, byte[] frame) => Deed.Outbox.Add(() => _server.SendTo(connection, frame));
  private void BroadcastTo(IEnumerable<uint> connections, IPacket packet) {
    var recipients = connections.ToArray();
    var frame = PacketProtocol.FramePacket(packet);
    Deed.Outbox.Add(() => { foreach (var recipient in recipients) _server.SendTo(recipient, frame); });
  }
}
