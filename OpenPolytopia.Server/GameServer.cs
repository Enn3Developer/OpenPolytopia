namespace OpenPolytopia.Server;

using System.Collections.Concurrent;
using System.Diagnostics;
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
  private const int PRICE_OF_THE_ROOM = 5, PRICE_OF_WAKING = 10, PRICE_OF_POINTING = 10, PRICE_OF_TALKING = 20;
  /// <summary>How many people there is room for, unless somebody says something else.</summary>
  public const int MOST_PEOPLE = 2000;
  /// <summary>How many can stand at the door while the house is full, to hear that it is.</summary>
  private const int AT_THE_DOOR = 256;

  private readonly int _port;
  private readonly string? _bindAddress;
  private readonly TimeProvider _timeProvider;
  private readonly TimeSpan _unauthenticatedTimeout;
  private readonly ServerIdentity? _identity;
  private volatile ServerConnection _server = null!;
  private readonly PacketDispatcher<NetworkConnection> _dispatcher = new();
  /// <summary>Where the packets are dealt with that don't need the whole room.</summary>
  private readonly Dictionary<Type, Func<IPacket, Place>> _placeOf = [];

  private readonly GameData _gameData = GameData.Current;
  private readonly LobbyManager _lobbyManager;
  private readonly GameManager _gameManager;
  private readonly Guests _guests = new();
  private readonly ConcurrentDictionary<uint, Manners> _manners = new();
  private readonly BotRunner _bots;

  private readonly CancellationTokenSource _cts = new();
  private readonly TaskCompletionSource<int> _listening = new(TaskCreationOptions.RunContinuationsAsynchronously);
  /// <summary>How many things are going on that have to come to an end before the server can.</summary>
  private int _busy;
  private int _stopped;
  /// <summary>Why nobody can go on, if that's how it is.</summary>
  private Exception? _disaster;

  /// <summary>How many people can be here at the same time. Whoever comes after them hears that the server is busy, and can wait at the door.</summary>
  public int MostPeople { get; init; } = MOST_PEOPLE;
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
    _identity = ServerTls.LoadAndValidate(bindAddress);
    _store = new(databasePath ?? Environment.GetEnvironmentVariable("OPENPOLYTOPIA_DATABASE") ?? "openpolytopia.db");
    _gameManager = new() { Fetch = Fetch };
    _lobbyManager = new() {
      IsOnline = account => IsAtHome || _guests.IsHere(account), IsAtHome = () => IsAtHome, IsNameTaken = _gameManager.IsNameTaken,
      MatchesOf = _gameManager.CountOf, OnCleared = table => TellAboutTable(table, new LobbyDeletedPacket { LobbyId = table.Id })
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
    _server = new ServerConnection(_port, _bindAddress, _identity?.Certificate, MostPeople + AT_THE_DOOR, chain: _identity?.Chain);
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
    if (_disaster is { } reason) throw new InvalidOperationException("The server has given up, because it didn't know any more what is true", reason);
  }

  public void Stop() {
    if (Interlocked.Exchange(ref _stopped, 1) == 1) return;
    _cts.Cancel();
    _server?.Stop();
  }

  /// <summary>
  /// Something has gone wrong, and so has taking it back: nobody knows any more what is true. It's better to begin again with what is written
  /// down, and whoever looks after the server has to hear that it didn't want to stop.
  /// </summary>
  internal void GiveUp(Exception reason) {
    Interlocked.CompareExchange(ref _disaster, reason, null);
    Stop();
  }

  public void Dispose() {
    Stop();
    _cts.Dispose();
    _server?.Dispose();
    _identity?.Dispose();
    _store.Dispose();
    _room.Dispose();
    _hall.Dispose();
    _corner.Dispose();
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

  /// <summary>Somebody wants something that only concerns some of the others. Everybody else can go on in the meantime.</summary>
  /// <param name="place">Where that is.</param>
  /// <param name="handler">What to do.</param>
  private void In<T>(Func<T, Place> place, Action<NetworkConnection, T> handler) where T : IPacket {
    _placeOf[typeof(T)] = packet => place((T)packet);
    _dispatcher.Register(handler);
  }

  /// <summary>Somebody wants something in a match.</summary>
  private void AtTable<T>(Func<T, ulong> match, Action<NetworkConnection, T> handler) where T : IPacket =>
    In(packet => Place.At(match(packet)), handler);
  /// <summary>Somebody only wants to look something up in the books.</summary>
  private void InTheCorner<T>(Action<NetworkConnection, T> handler) where T : IPacket => In(_ => Place.Corner, handler);
  /// <summary>Somebody is looking for a match, or getting one ready.</summary>
  private void InTheHall<T>(Action<NetworkConnection, T> handler) where T : IPacket => In(_ => Place.Hall, handler);

  private Task ManagePacketAsync(NetworkConnection connection, IPacket packet) => IsStopping ? Task.CompletedTask : BusyAsync(async () => {
    var what = packet.GetType().Name;
    try {
      var place = _placeOf.GetValueOrDefault(packet.GetType())?.Invoke(packet) ?? Place.Room;
      var wait = MannersOf(connection).Pay(PriceOf(packet, place), Stopwatch.GetElapsedTime(0));
      if (wait > TimeSpan.Zero) await WaitAsync(wait);
      if (IsIntroduction(packet) && _server.IsHandshakeDone(connection.Id)) {
        // Working out a password takes a while, and nobody has to wait for that.
        var (result, isRetryable) = await CheckCredentialsAsync(connection, packet);
        await WithStateAsync(what, () => LetIn(connection, result, isRetryable));
      }
      else if (place == Place.Room) await WithStateAsync(what, () => DispatchPacketAsync(connection, packet));
      else if (place == Place.Hall) await InTheHallAsync(what, () => DispatchPacketAsync(connection, packet));
      else if (place == Place.Corner) await InTheCornerAsync(what, () => DispatchPacketAsync(connection, packet));
      else await AtTableAsync(place.Table, what, () => DispatchPacketAsync(connection, packet), () => MayWake(connection, packet));
    }
    catch (OperationCanceledException) when (IsStopping) { }
    catch (Exception e) {
      Console.Error.WriteLine($"Error while managing {what} from client {connection.Id}: {e}");
      connection.Close();
    }
  });

  /// <summary>Whether somebody is saying who they are. Without that nobody gets any further.</summary>
  private static bool IsIntroduction(IPacket packet) => packet is RegisterAccountPacket or LoginPacket or ResumeSessionPacket;

  /// <summary>
  /// Whether a match that is asleep has to wake up for this. Not because somebody wants to know whether the line is still good, or for whoever
  /// hasn't said who they are. It's more work than any order, and costs more, too.
  /// </summary>
  private bool MayWake(NetworkConnection connection, IPacket packet) {
    if (packet is PulsePacket || !_guests[connection.Id].IsKnown) return false;
    MannersOf(connection).Pay(PRICE_OF_WAKING, Stopwatch.GetElapsedTime(0));
    return true;
  }

  private static int PriceOf(IPacket packet, Place place) => packet switch {
    ChatMessagePacket => PRICE_OF_TALKING,
    MapPingPacket => PRICE_OF_POINTING,
    _ => place == Place.Room || place == Place.Hall ? PRICE_OF_THE_ROOM : 1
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
  private void Broadcast(IPacket packet) => BroadcastTo(_guests.Connections, packet);
  private void SendTo(uint connection, IPacket packet) => BroadcastTo([connection], packet);
  private void SendFrame(uint connection, byte[] frame) => Deed.Outbox.Add(() => _server.SendTo(connection, frame));
  private void BroadcastTo(IEnumerable<uint> connections, IPacket packet) {
    var recipients = connections.ToArray();
    var frame = PacketProtocol.FramePacket(packet);
    Deed.Outbox.Add(() => { foreach (var recipient in recipients) _server.SendTo(recipient, frame); });
  }
}
