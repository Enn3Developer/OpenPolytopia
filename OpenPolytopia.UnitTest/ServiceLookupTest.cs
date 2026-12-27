namespace OpenPolytopia;

using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Common.Network;
using Shouldly;

/// <summary>Where the server of a domain is. It's asked every time that somebody wants to play, so nobody should notice.</summary>
public class ServiceLookupTest {
  private const string DOMAIN = "play.example.com";
  private const byte SURE = 0, NO_SUCH_NAME = 3, REFUSED = 5;

  /// <summary>A name server that says the same to everybody, or nothing at all.</summary>
  private sealed class NameServer : IDisposable {
    private readonly UdpClient _udp = new(new IPEndPoint(IPAddress.Loopback, 0));
    public int Asked;
    public IPEndPoint Address => (IPEndPoint)_udp.Client.LocalEndPoint!;
    public NameServer(Func<byte[], byte[]?> answer) => _ = Task.Run(async () => {
      try {
        while (true) {
          var question = await _udp.ReceiveAsync();
          Interlocked.Increment(ref Asked);
          if (answer(question.Buffer) is { } said) await _udp.SendAsync(said, question.RemoteEndPoint);
        }
      }
      catch (Exception e) when (e is SocketException or ObjectDisposedException) { }
    });
    public void Dispose() => _udp.Dispose();
  }

  private static byte[] Name(string name) => [.. name.Split('.').SelectMany(label => (byte[])[(byte)label.Length, .. Encoding.ASCII.GetBytes(label)]), 0];
  private static byte[] Numbers(params int[] numbers) => [.. numbers.SelectMany(number => (byte[])[(byte)(number >> 8), (byte)number])];
  private static byte[] Record(int type, byte[] data) => [0xC0, 12, .. Numbers(type, 1, 0, 60, data.Length), .. data];

  /// <param name="question">What was asked.</param>
  /// <param name="code">How it went.</param>
  /// <param name="hasLooked">Whether it says who told it that there is nothing.</param>
  /// <param name="services">Priority, weight, port and place.</param>
  private static byte[] Answer(byte[] question, byte code, bool hasLooked, params (int Priority, int Weight, int Port, string Target)[] services) {
    byte[] answer = [question[0], question[1], 0x81, (byte)(0x80 | code), .. Numbers(1, services.Length, hasLooked ? 1 : 0, 0), .. question[12..],
      .. services.SelectMany(service => Record(33, [.. Numbers(service.Priority, service.Weight, service.Port), .. Name(service.Target)])),
      .. hasLooked ? Record(6, [.. Name("ns.example.com"), .. Name("root.example.com"), .. new byte[20]]) : []];
    BinaryPrimitives.ReadUInt16BigEndian(answer).ShouldBe(BinaryPrimitives.ReadUInt16BigEndian(question));
    return answer;
  }

  private static ServiceLookup Lookup(NameServer[] near, NameServer[] far, Func<string, CancellationToken, Task<string>>? web = null, int patience = 400) =>
    new(() => near.Select(server => server.Address), [.. far.Select(server => server.Address)], web) { Patience = TimeSpan.FromMilliseconds(patience) };
  /// <summary>Whoever waits for all of them, or only for a while, waits until the time is over.</summary>
  private static async Task<ServiceLookup.Place?> QuicklyAsync(ServiceLookup lookup) {
    lookup.Patience.ShouldBeGreaterThan(ServiceLookup.TIMEOUT);
    var clock = Stopwatch.StartNew();
    var place = await lookup.FindAsync(DOMAIN);
    clock.Elapsed.ShouldBeLessThan(ServiceLookup.TIMEOUT, "The first one who knows is enough");
    return place;
  }

  [Fact]
  public async Task TestMostDomainsHaveNothingWrittenDown() {
    using var near = new NameServer(question => Answer(question, NO_SUCH_NAME, hasLooked: true));
    using var other = new NameServer(_ => null);
    using var far = new NameServer(question => Answer(question, SURE, false, (0, 0, 1, "wrong.example.com")));
    var lookup = Lookup([near, other], [far], (_, _) => throw new InvalidOperationException("Nobody has to ask the web"), patience: 9000);
    (await QuicklyAsync(lookup)).ShouldBeNull();
    // Once is enough.
    (await lookup.FindAsync(DOMAIN.ToUpperInvariant() + ".")).ShouldBeNull();
    (near.Asked, far.Asked).ShouldBe((1, 0));
    lookup.Forget(DOMAIN);
    (await lookup.FindAsync(DOMAIN)).ShouldBeNull();
    near.Asked.ShouldBe(2);
  }

  [Fact]
  public async Task TestTheServerIsWhereItsOwnerSays() {
    using var near = new NameServer(question => Answer(question, SURE, false, (20, 9, 7000, "second.example.com"), (10, 1, 7001, "light.example.com"), (10, 5, 7002, "first.example.com"), (0, 0, 0, "closed.example.com")));
    (await QuicklyAsync(Lookup([near], [], patience: 9000))).ShouldBe(new ServiceLookup.Place("first.example.com", 7002));
  }

  /// <summary>
  /// A name that has been written before isn't written again: there it only says where. And whoever says that it's farther on has made it
  /// up.
  /// </summary>
  [Fact]
  public async Task TestNamesPointToWhereTheyWereWrittenBefore() {
    static byte[] Point(byte[] question) {
      var domain = (byte)(12 + "_openpolytopia._tcp.play.".Length);
      return [question[0], question[1], 0x81, 0x80, .. Numbers(1, 2, 0, 0), .. question[12..],
        .. Record(33, [.. Numbers(0, 1, 7005), 0xFF, 0xFF]),
        .. Record(33, [.. Numbers(10, 1, 7006), 5, .. "first"u8, 0xC0, domain])];
    }
    using var near = new NameServer(Point);
    (await QuicklyAsync(Lookup([near], [], patience: 9000))).ShouldBe(new ServiceLookup.Place("first.example.com", 7006));
  }

  /// <summary>Some boxes at home say that there is nothing about everything that they have never heard of.</summary>
  [Fact]
  public async Task TestWhoeverHasNotLookedDoesNotCount() {
    using var box = new NameServer(question => Answer(question, SURE, hasLooked: false));
    using var grumpy = new NameServer(question => Answer(question, REFUSED, hasLooked: false));
    using var broken = new NameServer(question => [.. question[..12], 1, 2, 3]);
    using var confused = new NameServer(question => [1, 2, .. Answer(question, SURE, true)[2..]]);
    using var far = new NameServer(question => Answer(question, SURE, false, (0, 0, 7003, "there.example.com")));
    (await Lookup([box, grumpy, broken, confused], [far]).FindAsync(DOMAIN)).ShouldBe(new ServiceLookup.Place("there.example.com", 7003));
  }

  [Fact]
  public async Task TestWhereNobodyAnswersThereIsTheWeb() {
    using var silent = new NameServer(_ => null);
    const string SAID = """{"Status":0,"Answer":[{"name":"x","type":5,"data":"alias"},{"name":"x","type":33,"TTL":60,"data":"0 5 7004 web.example.com."}]}""";
    (await Lookup([silent], [silent], (_, _) => Task.FromResult(SAID)).FindAsync(DOMAIN)).ShouldBe(new ServiceLookup.Place("web.example.com", 7004));
    (await Lookup([], [], (_, _) => Task.FromResult("""{"Status":3}""")).FindAsync(DOMAIN)).ShouldBeNull();
  }

  /// <summary>Then the game goes where the name itself leads, and looks again the next time.</summary>
  [Fact]
  public async Task TestNobodyWaitsForever() {
    using var silent = new NameServer(_ => null);
    var asked = 0;
    var lookup = Lookup([silent], [], async (_, ct) => {
      asked++;
      await Task.Delay(Timeout.Infinite, ct);
      return "";
    });
    var clock = Stopwatch.StartNew();
    (await lookup.FindAsync(DOMAIN)).ShouldBeNull();
    clock.Elapsed.ShouldBeInRange(ServiceLookup.TIMEOUT - TimeSpan.FromMilliseconds(200), ServiceLookup.TIMEOUT + TimeSpan.FromSeconds(15));
    asked.ShouldBe(1);
    silent.Asked.ShouldBe(1);
    (await Lookup([], [], (_, _) => throw new HttpRequestException("There is no web")).FindAsync(DOMAIN)).ShouldBeNull();
    (await Lookup([], []).FindAsync($"{new string('x', 70)}.com")).ShouldBeNull("That isn't a name");
  }
}
