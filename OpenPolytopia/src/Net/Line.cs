namespace OpenPolytopia;

using System;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Common.Network;
using Common.Network.Packets;
using Godot;

/// <summary>
/// The line to a server: finds it, greets it, notices when nobody is there any more, and tries again. It doesn't care who is talking, or
/// about what.
/// </summary>
/// <param name="introduction">
/// Who is calling. Where the greeting has been understood before, that goes along with it, and nobody has to wait for the answer in between.
/// </param>
internal sealed class Line(Func<IPacket?> introduction) {
  /// <summary>
  /// How many seconds it waits before it tries again: not at all when a line that was good has just gone, and longer every time that nobody
  /// is there.
  /// </summary>
  private static readonly double[] _patience = [0.0, 0.5, 1.0, 2.0, 3.0];
  /// <summary>A line that has held for this long was good.</summary>
  private static readonly TimeSpan GOOD_LINE = TimeSpan.FromSeconds(8);

  private ClientConnection? _connection;
  private bool _isDialing;
  private int _call;
  /// <summary>Other threads notice first that nobody is there any more.</summary>
  private int _hasGone;
  private int _failures;
  private DateTime _nextCall = DateTime.MaxValue, _openSince = DateTime.MaxValue;
  /// <summary>The server that has understood the last greeting.</summary>
  private ServerAddress? _friend;

  public ServerAddress Server { get; private set; } = ServerAddress.Official;
  /// <summary>The number of the call: with another one, everything that was said before is over.</summary>
  public int Number => Volatile.Read(ref _call);
  public bool IsConnected => _connection != null;
  /// <summary>What goes through it, as long as somebody is at the other end.</summary>
  internal ClientConnection? Connection => _connection;
  /// <summary>Whether there is a connection, or somebody is trying to get one right now.</summary>
  public bool IsReaching => _isDialing || _connection != null;
  /// <summary>Whether the two have greeted each other.</summary>
  public bool IsOpen { get; private set; }
  /// <summary>Whether the server has hung up because it speaks another version of the game.</summary>
  public bool IsRefused { get; private set; }
  /// <summary>How long it takes to the server and back, as far as anybody knows.</summary>
  public TimeSpan? RoundTrip => _connection?.RoundTrip;

  /// <summary>From now on it's about another server. Whatever was wrong with the last one has nothing to do with this one.</summary>
  public void Aim(ServerAddress server) {
    HangUp();
    (Server, IsRefused, _failures) = (server, false, 0);
  }

  public void Call() {
    if (_connection != null) return;
    _nextCall = NextCall();
    _isDialing = true;
    var call = Interlocked.Increment(ref _call);
    if (Server.IsHere) _ = CallHomeAsync(call);
    else _ = CallAsync(Server.Host, Server.Port ?? NetworkConstants.DEFAULT_PORT, Server.Port == null && !IsDirect(Server.Host), call);
  }

  /// <summary>Tries again, if nobody is on the line and it has waited for long enough.</summary>
  public void CallAgain() {
    if (!IsReaching && DateTime.UtcNow >= _nextCall) Call();
  }

  /// <summary>Nobody tries again after this.</summary>
  public void HangUp() {
    Drop(DateTime.MaxValue);
    Interlocked.Exchange(ref _hasGone, 0);
  }

  /// <summary>Whether the server has gone, or hasn't answered, since the last time that somebody asked.</summary>
  public bool HasGone() {
    if (Interlocked.Exchange(ref _hasGone, 0) == 0) return false;
    // A line that was good is worth another one right away.
    if (DateTime.UtcNow - _openSince > GOOD_LINE) _failures = 0;
    Drop(_connection == null ? _nextCall : NextCall());
    return true;
  }

  /// <summary>The server has answered the greeting.</summary>
  /// <returns>Whether the two understand each other. Otherwise there is nothing left to say.</returns>
  public bool Greet(HandshakeResponsePacket answer) {
    if (!answer.Ok) {
      HangUp();
      (_friend, IsRefused) = (null, true);
      return false;
    }
    (_friend, _openSince, IsOpen, IsRefused) = (Server, DateTime.UtcNow, true, false);
    if (_connection is { } connection) connection.Pulses = true;
    return true;
  }

  /// <summary>Takes the next thing that the server has said.</summary>
  /// <param name="packet">What it was.</param>
  public bool TryTake([NotNullWhen(true)] out IPacket? packet) {
    packet = null;
    return _connection?.IncomingPackets.TryDequeue(out packet) == true;
  }

  public void Send(IPacket packet) {
    if (_connection is { } connection) _ = SendAsync(connection, packet);
  }

  /// <summary>Asks the server from now on how a match is going whenever it asks whether anybody is there; 0 for none.</summary>
  public void Watch(ulong match) {
    if (_connection is { } connection) connection.Watching = match;
  }

  private void Drop(DateTime nextCall) {
    Interlocked.Increment(ref _call);
    _connection?.Dispose();
    (_connection, _isDialing, IsOpen, _nextCall, _openSince) = (null, false, false, nextCall, DateTime.MaxValue);
  }

  private DateTime NextCall() => DateTime.UtcNow + TimeSpan.FromSeconds(_patience[Math.Min(_failures++, _patience.Length - 1)]);

  /// <summary>Sits down at the table of this computer, opening the room first if nobody is there.</summary>
  private async Task CallHomeAsync(int call) {
    try {
      var port = await HomeServer.OpenAsync();
      await CallAsync("127.0.0.1", port, false, call);
    }
    catch (Exception e) {
      GD.PushError($"Can't play on this computer: {e}");
      if (call != Number) return;
      _isDialing = false;
      Interlocked.Exchange(ref _hasGone, 1);
    }
  }

  private async Task CallAsync(string host, int port, bool looksAround, int call) {
    Interlocked.Exchange(ref _hasGone, 0);
    var place = new ServiceLookup.Place(host, port);
    ClientConnection? connection = null;
    try {
      // All of this is many small steps, and here each of them would wait for the next frame.
      if (looksAround) place = await Task.Run(() => FindAsync(host)) ?? place;
      if (call != Number) return;
      var made = _connection = connection = new ClientConnection(place.Host, place.Port);
      _isDialing = false;
      // The end of a connection can be noticed late, when there is already another one.
      made.OnDisconnected += () => { if (Volatile.Read(ref _connection) == made) Interlocked.Exchange(ref _hasGone, 1); };
      await Task.Run(made.ConnectAsync);
      await made.SendPacketAsync(new HandshakePacket { Version = NetworkConstants.VERSION });
      if (_connection == made) Introduce();
    }
    // Nobody is waiting for this one any more.
    catch (Exception) when (call != Number) { connection?.Dispose(); }
    catch (Exception e) {
      // The server may have moved.
      ServiceLookup.Shared.Forget(host);
      var label = string.Equals(place.Host, host, StringComparison.OrdinalIgnoreCase) && place.Port == port
        ? $"{host}:{port}"
        : $"{place.Host}:{place.Port} (via {host})";
      GD.PushError($"Error while connecting to {label}: {e}");
      if (_connection == connection) {
        _connection = null;
        Interlocked.Exchange(ref _hasGone, 1);
      }
      _isDialing = false;
      connection?.Dispose();
    }
  }

  private static Task<ServiceLookup.Place?> FindAsync(string host) {
    // The system remembers the address, which will be needed right after this. If there is none, that's when it will be told.
    _ = Dns.GetHostAddressesAsync(host);
    return ServiceLookup.Shared.FindAsync(host);
  }

  /// <summary>Only once: if there is another server now, it can say in peace that it doesn't speak this language any more.</summary>
  private void Introduce() {
    if (_friend != Server || introduction() is not { } who) return;
    _friend = null;
    Send(who);
  }

  private static async Task SendAsync(ClientConnection connection, IPacket packet) {
    try { await connection.SendPacketAsync(packet); }
    catch (Exception e) { GD.PushError($"Error while sending packet: {e}"); }
  }

  /// <summary>Whether it's a number, or this computer: nobody has written down anything else about those.</summary>
  private static bool IsDirect(string host) {
    var name = host.Trim().TrimEnd('.');
    return name.Length == 0 || name.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
           name.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) || IPAddress.TryParse(name, out _);
  }
}
