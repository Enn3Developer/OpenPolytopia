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
  private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
  private readonly List<IPacket> _received = [];
  private NetworkConnection? _guest;

  public ServerAddress Address { get; }
  /// <summary>How everybody has tried to get in.</summary>
  public List<string> Asked { get; } = [];
  /// <summary>Whether no token is good any more.</summary>
  public bool Forgets { get; set; }

  public FakeServer() {
    PacketRegistrar.RegisterAllPackets();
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

  /// <summary>The first packet of a kind that has not been taken yet.</summary>
  public T? Take<T>() where T : class, IPacket {
    lock (_received) {
      var packet = _received.OfType<T>().FirstOrDefault();
      if (packet != null) _received.Remove(packet);
      return packet;
    }
  }

  /// <summary>
  /// Waits for something, while the game goes on. Nobody looks at it in the meantime: where there is no graphics card, every
  /// picture would take half a second.
  /// </summary>
  public static async Task UntilAsync(Node scene, Func<bool> done, string what) {
    var draws = RenderingServer.RenderLoopEnabled;
    RenderingServer.RenderLoopEnabled = false;
    try {
      for (var end = DateTime.UtcNow.AddSeconds(10); !done(); await scene.ToSignal(scene.GetTree(), SceneTree.SignalName.ProcessFrame)) {
        if (DateTime.UtcNow > end) throw new ShouldAssertException(what);
      }
    }
    finally { RenderingServer.RenderLoopEnabled = draws; }
  }

  private async Task AnswerAsync(NetworkConnection guest, IPacket packet) {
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
