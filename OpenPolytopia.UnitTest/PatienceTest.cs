namespace OpenPolytopia;

using System.Net;
using System.Net.Sockets;
using Common.Network;
using Server;
using Shouldly;

/// <summary>What the server does about people who want too much of it, and that nobody else notices.</summary>
public class PatienceTest {
  private static readonly TimeSpan _start = TimeSpan.FromHours(5);

  [Fact]
  public void TestPatienceComesBackWithTime() {
    var patience = new Patience(most: 10, perSecond: 2);
    for (var i = 0; i < 5; i++) patience.Pay(2, _start).ShouldBe(TimeSpan.Zero, "There was enough for all of this");
    patience.Pay(3, _start).ShouldBe(TimeSpan.FromSeconds(1.5), "Whoever has nothing left waits until it's paid for");
    // They have waited, and pay again.
    patience.Pay(1, _start.Add(TimeSpan.FromSeconds(1.5))).ShouldBe(TimeSpan.FromSeconds(0.5));
    patience.Pay(4, _start.Add(TimeSpan.FromSeconds(4))).ShouldBe(TimeSpan.Zero);
    // However long somebody has been quiet, there is never more than that.
    patience.Pay(10, _start.Add(TimeSpan.FromDays(1))).ShouldBe(TimeSpan.Zero);
    patience.Pay(2, _start.Add(TimeSpan.FromDays(1))).ShouldBe(TimeSpan.FromSeconds(1));
  }

  // What waits to be sent ------------------------------------------------------------------------------------------------

  [Fact]
  public async Task TestThereIsOnlySoMuchRoom() {
    var queue = new Backlog();
    var (small, large) = (new byte[100], new byte[1024 * 1024]);
    for (var i = 0; i < 256; i++) queue.TryAdd(small).ShouldBeTrue($"{i}");
    queue.TryAdd(small).ShouldBeFalse("Whoever hasn't read any of this isn't listening");
    for (var i = 0; i < 256; i++) queue.TryTake(int.MaxValue, out _).ShouldBeTrue();
    queue.TryTake(int.MaxValue, out _).ShouldBeFalse();

    for (var i = 0; i < 4; i++) queue.TryAdd(large).ShouldBeTrue($"{i}");
    queue.TryAdd(small).ShouldBeFalse("It isn't only how many there are");
    queue.TryTake(longest: large.Length - 1, out _).ShouldBeFalse();
    queue.TryTake(large.Length, out var first).ShouldBeTrue();
    first.ShouldBe(large);
    queue.TryAdd(small).ShouldBeTrue();

    queue.Close();
    queue.TryAdd(small).ShouldBeFalse();
    for (var i = 0; i < 4; i++) (await queue.WaitAsync()).ShouldBeTrue("What was there still goes out");
    while (queue.TryTake(int.MaxValue, out _)) { }
    (await queue.WaitAsync()).ShouldBeFalse();
  }

  [Fact]
  public void TestWhoeverAsksReadsTheLastAnswerFirst() {
    var queue = new Backlog();
    queue.TryAdd(new byte[1000]);
    queue.CalmAsync().IsCompleted.ShouldBeTrue("That's nothing");
    for (var i = 0; i < 2; i++) queue.TryAdd(new byte[300_000]);
    var calm = queue.CalmAsync();
    calm.IsCompleted.ShouldBeFalse();
    queue.CalmAsync().ShouldBeSameAs(calm);
    for (var i = 0; i < 2; i++) queue.TryTake(int.MaxValue, out _);
    calm.IsCompleted.ShouldBeFalse("One of the large ones is still there");
    queue.TryTake(int.MaxValue, out _);
    calm.IsCompleted.ShouldBeTrue();

    // Nobody waits for somebody who has gone.
    queue.TryAdd(new byte[300_000]);
    calm = queue.CalmAsync();
    queue.Close();
    calm.IsCompleted.ShouldBeTrue();
  }

  /// <summary>With IPv6 one computer has more addresses than there are people.</summary>
  [Theory]
  [InlineData("127.0.0.1", "127.0.0.1")]
  [InlineData("::ffff:127.0.0.1", "127.0.0.1")]
  [InlineData("::1", "::/64")]
  public async Task TestWhereSomebodyComesFrom(string address, string expected) {
    using var listener = new TcpListener(IPAddress.IPv6Any, 0);
    listener.Server.DualMode = true;
    listener.Start();
    using var client = new TcpClient(AddressFamily.InterNetworkV6);
    client.Client.DualMode = true;
    await client.ConnectAsync(IPAddress.Parse(address), ((IPEndPoint)listener.LocalEndpoint).Port);
    using var accepted = await listener.AcceptTcpClientAsync();
    NetworkConnection.AddressOf(accepted).ShouldBe(expected);
  }
}
