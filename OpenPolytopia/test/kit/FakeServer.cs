namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Common.Network;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>As much of a server as it takes to get in. It writes down whatever it is asked, and says what it is told to.</summary>
internal sealed class FakeServer : IDisposable {
  /// <summary>Seconds after which a wait is worth a line, and after which nobody waits any more.</summary>
  private const double LONG_WAIT = 3.0, LONGEST_WAIT = 30.0;

  private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
  private readonly List<IPacket> _received = [];
  private NetworkConnection? _guest;

  public ServerAddress Address { get; }
  /// <summary>How everybody has tried to get in.</summary>
  public List<string> Asked { get; } = [];
  /// <summary>Whether no token is good any more.</summary>
  public bool Forgets { get; set; }
  /// <summary>Whether it opens the door and doesn't say a word.</summary>
  public bool IsDeaf { get; set; }

  public FakeServer() {
    _listener.Start();
    Address = new ServerAddress("127.0.0.1", ((IPEndPoint)_listener.LocalEndpoint).Port);
    _ = Task.Run(async () => {
      try {
        while (true) {
          var guest = _guest = new NetworkConnection(1, await _listener.AcceptTcpClientAsync());
          guest.OnPacketReceived += AnswerAsync;
          _ = guest.RunAsync();
        }
      }
      catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
    });
  }

  public Task SendAsync(IPacket packet) => _guest!.SendPacketAsync(packet);
  /// <summary>Everything at once, as it came out of the wire.</summary>
  public Task SendFrameAsync(byte[] frame) => _guest!.SendFrameAsync(frame);
  /// <summary>Hangs up on whoever is on the line.</summary>
  public void HangUp() => _guest!.Close();

  /// <summary>The first packet of a kind that has not been taken yet.</summary>
  public T? Take<T>() where T : class, IPacket {
    lock (_received) {
      var packet = _received.OfType<T>().FirstOrDefault();
      if (packet != null) _received.Remove(packet);
      return packet;
    }
  }

  /// <summary>Waits for something, while the game goes on and nobody looks at it. The computers of the CI can take a lot longer than ours.</summary>
  public static async Task UntilAsync(Node scene, Func<bool> done, string what) {
    using var eyes = new EyesClosed();
    var (begin, frames) = (DateTime.UtcNow, 0);
    for (; !done(); frames++) {
      if (DateTime.UtcNow > begin.AddSeconds(LONGEST_WAIT)) throw new ShouldAssertException(what);
      await scene.ToSignal(scene.GetTree(), SceneTree.SignalName.ProcessFrame);
    }
    // Who looks for what makes the tests slow finds it here.
    if (DateTime.UtcNow > begin.AddSeconds(LONG_WAIT)) GD.Print($"{(DateTime.UtcNow - begin).TotalSeconds:0.0} s and {frames} frames until this: {what}");
  }

  private async Task AnswerAsync(NetworkConnection guest, IPacket packet) {
    if (IsDeaf) return;
    var (asked, name) = packet switch {
      RegisterAccountPacket register => ($"register {register.Username}", register.Username),
      LoginPacket login => ($"login {login.Username}", login.Username),
      ResumeSessionPacket resume => ($"resume {resume.Token}", resume.Token.Split(' ')[^1]),
      _ => ("", ""),
    };
    if (asked.Length > 0) Asked.Add(asked);
    else lock (_received) _received.Add(packet);
    if (packet is HandshakePacket) await guest.SendPacketAsync(new HandshakeResponsePacket { Ok = true, PlayerId = 1 });
    else if (packet is LogoutPacket || (Forgets && packet is ResumeSessionPacket)) await guest.SendPacketAsync(new AuthenticationPacket());
    else if (name.Length > 0) await guest.SendPacketAsync(new AuthenticationPacket { Ok = true, PlayerId = 1, Name = name, Token = $"token of {name}" });
  }

  public void Dispose() => _listener.Stop();
}
