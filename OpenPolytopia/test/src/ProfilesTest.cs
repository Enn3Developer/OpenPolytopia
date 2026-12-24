namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading.Tasks;
using Chickensoft.GoDotTest;
using Common.Network;
using Common.Network.Packets;
using Godot;
using Shouldly;

/// <summary>Who plays on this computer, and on which servers.</summary>
public class ProfilesTest(Node testScene) : TestClass(testScene) {
  private const string FILE = "user://profiles_test.cfg";
  private const string PASSWORD = "wooden-meeple-42";
  private const BindingFlags ANY = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

  private static readonly ServerAddress _friend = new("play.example.com", 7000);

  /// <summary>The profiles of whoever runs the tests are none of their business.</summary>
  [Setup]
  public void Setup() {
    Profiles.FilePath = FILE;
    DirAccess.RemoveAbsolute(FILE);
  }

  [Cleanup]
  public void Cleanup() {
    DirAccess.RemoveAbsolute(FILE);
    Profiles.FilePath = "user://sessions.cfg";
  }

  [Test]
  public void TestServersAreUnderstoodHoweverTheyAreWritten() {
    static string? Read(string text) => ServerAddress.TryParse(text, out var server) ? $"{server.Host} {server.Port}" : null;
    Read("enn3.ovh").ShouldBe("enn3.ovh ", "Without a port, the domain can say which one it is");
    Read("  Enn3.OVH:6969 ").ShouldBe("enn3.ovh 6969");
    Read("https://play.example.com/").ShouldBe("play.example.com ");
    Read("play.example.com.").ShouldBe("play.example.com ");
    Read("localhost").ShouldBe("localhost ");
    Read("127.0.0.1:7777").ShouldBe("127.0.0.1 7777");
    Read("::1").ShouldBe("::1 ");
    Read("[::1]").ShouldBe("::1 ");
    Read("[::1]:7777").ShouldBe("::1 7777");
    foreach (var nonsense in (string[])["", "   ", "my server", "enn3,ovh", "enn3.ovh:", "enn3.ovh:0", "enn3.ovh:70000", "enn3.ovh:door", ":6969", "[::1", "https://"]) Read(nonsense).ShouldBeNull(nonsense);
    // Whatever is shown can be read again.
    foreach (var server in (ServerAddress[])[ServerAddress.Official, _friend, new("::1"), new("::1", 7777)]) {
      ServerAddress.TryParse(server.ToString(), out var again).ShouldBeTrue();
      again.ShouldBe(server);
    }
  }

  [Test]
  public void TestTheLastProfileComesFirst() {
    Profiles.All.ShouldBeEmpty();
    Profiles.Keep(new Profile(ServerAddress.Official, "Clara", "a"));
    Profiles.Keep(new Profile(_friend, "Clara", "b"));
    Profiles.Keep(new Profile(ServerAddress.Official, "Dario", "c"));
    Profiles.All.Select(profile => profile.Token).ShouldBe(["c", "b", "a"]);

    // The same account again, however its name is written: one profile, with the last token.
    Profiles.Keep(new Profile(ServerAddress.Official, "clara", "d"));
    Profiles.All.Select(profile => profile.Token).ShouldBe(["d", "c", "b"]);
    Profiles.Forget(new Profile(_friend, "Clara"));
    Profiles.All.Select(profile => $"{profile}").ShouldBe(["clara on enn3.ovh", "Dario on enn3.ovh"], "Tokens don't belong in anything that is shown or logged");
    if (!OperatingSystem.IsWindows()) File.GetUnixFileMode(ProjectSettings.GlobalizePath(FILE)).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite);
  }

  [Test]
  public void TestSessionsOfOlderVersionsAreStillGood() {
    using (var file = Godot.FileAccess.Open(FILE, Godot.FileAccess.ModeFlags.Write)) file.StoreString("[127.0.0.1:7000]\n\ntoken=\"a\"\n\n[not an address]\n\ntoken=\"b\"\n\n[enn3.ovh:6969]\n\ntoken=\"c\"\n");
    // They always started from the official server, and wrote the port even when nobody had.
    Profiles.All.ShouldBe([new Profile(ServerAddress.Official, "", "c"), new Profile(new ServerAddress("127.0.0.1", 7000), "", "a")]);
    // Once the server has said the name, there is only the profile with it.
    Profiles.Keep(new Profile(ServerAddress.Official, "Clara", "c"));
    Profiles.All.ShouldBe([new Profile(ServerAddress.Official, "Clara", "c"), new Profile(new ServerAddress("127.0.0.1", 7000), "", "a")]);
  }

  /// <summary>The whole way: registering, going back to the profiles, coming in again without a password, and being refused.</summary>
  [Test]
  public async Task TestProfilesOpenWithoutAPassword() {
    using var first = new Door();
    using var second = new Door();
    var page = GD.Load<PackedScene>("res://src/Game.tscn").Instantiate<Game>();
    page.LobbyScene = null;
    page.GetNode("Backdrop").Free();
    var network = page.GetNode<NetworkNode>("NetworkNode");
    network.AutoConnect = false;
    Forget();
    try {
      TestScene.AddChild(page);
      page.GetNode<Control>("%FormView").Visible.ShouldBeTrue("There are no profiles yet");
      page.GetNode<Control>("%BackButton").Visible.ShouldBeFalse();
      var servers = page.GetNode<OptionButton>("%ServerButton");
      servers.GetItemText(0).ShouldBe("enn3.ovh (official)");

      // Another server: written by hand, and by whoever goes straight to the button that matters.
      async Task Join(Door door, string username, string button) {
        servers.Select(servers.ItemCount - 1);
        servers.EmitSignal(OptionButton.SignalName.ItemSelected, servers.ItemCount - 1);
        page.GetNode<LineEdit>("%ServerEdit").Text = door.Address.ToString();
        page.GetNode<LineEdit>("%UsernameEdit").Text = username;
        page.GetNode<LineEdit>("%PasswordEdit").Text = PASSWORD;
        page.GetNode<Button>(button).EmitSignal(BaseButton.SignalName.Pressed);
        await Until(() => network.Authenticated, $"{username} should be in");
      }
      await Join(first, "Clara", "%RegisterButton");
      Profiles.All.ShouldBe([new Profile(first.Address, "Clara", "token of Clara")]);
      servers.GetItemText(servers.Selected).ShouldBe(first.Address.ToString());

      Call(page, "GoBack");
      Rows(page).ShouldBe(["Clara"]);
      network.Connected.ShouldBeFalse();
      page.GetNode<Button>("%NewProfileButton").EmitSignal(BaseButton.SignalName.Pressed);
      await Join(second, "Dario", "%LoginButton");
      Call(page, "GoBack");
      Rows(page).ShouldBe(["Dario", "Clara"]);

      // One click, no password, and everybody keeps their own name.
      Seat(page, "Clara").EmitSignal(BaseButton.SignalName.Pressed);
      await Until(() => network.Authenticated, "The token should be enough");
      first.Asked.ShouldBe(["register Clara", "resume token of Clara"]);
      Profiles.All.ShouldBe([new Profile(first.Address, "Clara", "token of Clara"), new Profile(second.Address, "Dario", "token of Dario")]);

      // Logging out is something else: the profile stays, but it needs the password.
      network.Logout();
      Profiles.All[0].ShouldBe(new Profile(first.Address, "Clara"));
      Call(page, "GoBack");
      Seat(page, "Clara").EmitSignal(BaseButton.SignalName.Pressed);
      page.GetNode<Control>("%FormView").Visible.ShouldBeTrue();
      page.GetNode<LineEdit>("%UsernameEdit").Text.ShouldBe("Clara");
      network.Server.ShouldBe(first.Address);

      // So does a token that the server doesn't accept any more.
      Call(page, "GoBack");
      second.Forgets = true;
      Seat(page, "Dario").EmitSignal(BaseButton.SignalName.Pressed);
      await Until(() => page.GetNode<Control>("%FormView").Visible, "Only the password can help now");
      page.GetNode<LineEdit>("%UsernameEdit").Text.ShouldBe("Dario");
      Profiles.All.Single(profile => profile.Name == "Dario").NeedsPassword.ShouldBeTrue();
    }
    finally {
      network.Leave();
      Forget();
      page.QueueFree();
    }
  }

  /// <summary>Starts from nothing, as when the game is opened.</summary>
  private static void Forget() {
    foreach (var (field, value) in ((string, object?)[])[("_server", ServerAddress.Official), ("_profile", null), ("_away", false)]) typeof(NetworkNode).GetField(field, ANY)!.SetValue(null, value);
  }

  private static void Call(Game page, string method) => typeof(Game).GetMethod(method, ANY)!.Invoke(page, []);
  private static IEnumerable<Button> Seats(Game page) => page.GetNode("%ProfileRows").GetChildren().Select(row => row.GetChild<Button>(0));
  private static Button Seat(Game page, string name) => Seats(page).Single(seat => seat.TooltipText.StartsWith($"Play as {name} on", StringComparison.Ordinal));
  private static List<string> Rows(Game page) => [.. Seats(page).Select(seat => seat.TooltipText.Split(' ')[2])];

  private async Task Until(Func<bool> done, string what) {
    for (var end = DateTime.UtcNow.AddSeconds(10); !done(); await TestScene.ToSignal(TestScene.GetTree(), SceneTree.SignalName.ProcessFrame)) {
      if (DateTime.UtcNow > end) throw new ShouldAssertException(what);
    }
  }

  /// <summary>As much of a server as it takes to get in.</summary>
  private sealed class Door : IDisposable {
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    public ServerAddress Address { get; }
    public List<string> Asked { get; } = [];
    public bool Forgets { get; set; }

    public Door() {
      PacketRegistrar.RegisterAllPackets();
      _listener.Start();
      Address = new ServerAddress("127.0.0.1", ((IPEndPoint)_listener.LocalEndpoint).Port);
      _ = Task.Run(async () => {
        try {
          while (true) {
            var guest = new NetworkConnection(1, await _listener.AcceptTcpClientAsync());
            guest.OnPacketReceived += AnswerAsync;
            _ = guest.RunAsync();
          }
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
      });
    }

    private async Task AnswerAsync(NetworkConnection guest, IPacket packet) {
      var (asked, name) = packet switch {
        RegisterAccountPacket register => ($"register {register.Username}", register.Username),
        LoginPacket login => ($"login {login.Username}", login.Username),
        ResumeSessionPacket resume => ($"resume {resume.Token}", resume.Token.Split(' ')[^1]),
        _ => ("", ""),
      };
      if (asked.Length > 0) Asked.Add(asked);
      if (packet is HandshakePacket) await guest.SendPacketAsync(new HandshakeResponsePacket { Ok = true, PlayerId = 1 });
      else if (packet is LogoutPacket || (Forgets && packet is ResumeSessionPacket)) await guest.SendPacketAsync(new AuthenticationPacket());
      else if (name.Length > 0) await guest.SendPacketAsync(new AuthenticationPacket { Ok = true, PlayerId = 1, Name = name, Token = $"token of {name}" });
    }

    public void Dispose() => _listener.Stop();
  }
}
