namespace OpenPolytopia;

using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Common.Network.Packets;
using Godot;

/// <summary>
/// The game as somebody finds it who has never played: nobody is logged in, and whatever is saved goes into a folder that nobody will look into.
/// Afterwards everything is as it was before.
/// </summary>
internal sealed class FreshStart : IDisposable {
  public const string PASSWORD = "wooden-meeple-42";

  private readonly Session _before = Session.Current;
  private readonly (string Profiles, string Home, string Sets) _files = (Profiles.FilePath, HomeServer.FilePath, MySet.FilePath);

  public Session Session { get; } = Session.Current = new Session();

  public FreshStart() {
    var folder = Directory.CreateTempSubdirectory("openpolytopia-test-").FullName;
    (Profiles.FilePath, HomeServer.FilePath, MySet.FilePath) = (Path.Combine(folder, "profiles.cfg"), Path.Combine(folder, "home.db"), Path.Combine(folder, "sets.cfg"));
  }

  /// <summary>Somebody is playing, and nobody had to ask a server for it.</summary>
  /// <param name="account">Their number.</param>
  /// <param name="news">What a server would have said since then: how a match is, for example.</param>
  public void SitDown(uint account, params IPacket[] news) {
    foreach (var packet in (IPacket[])[new AuthenticationPacket { Ok = true, PlayerId = account, Name = "Clara", Token = "a token" }, .. news]) Session.Take(packet);
  }

  /// <summary>Clara goes to a server where she has an account already.</summary>
  /// <param name="room">Where the test is. Somebody has to listen there.</param>
  /// <param name="server">Where to go.</param>
  public async Task LoginAsync(Node room, ServerAddress server) {
    Session.ConnectTo(server);
    Session.Login("Clara", PASSWORD);
    await FakeServer.UntilAsync(room, () => Session.Authenticated, "The server lets everybody in");
  }

  /// <summary>Clara plays on this computer.</summary>
  /// <param name="room">Where the test is.</param>
  public async Task StayHomeAsync(Node room) {
    Session.Open(new Profile(ServerAddress.Here, "Clara"));
    await FakeServer.UntilAsync(room, () => Session.Authenticated, "Nobody asks for a password at home");
  }

  /// <summary>Somebody trips over the cable.</summary>
  public void BreakTheLine() {
    static object? Of(object from, string field) => from.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(from);
    ((IDisposable)Of(Of(Session, "_line")!, "_connection")!).Dispose();
  }

  public void Dispose() {
    Session.Leave();
    Session.Current = _before;
    (Profiles.FilePath, HomeServer.FilePath, MySet.FilePath) = _files;
    MySet.Leave();
  }
}
